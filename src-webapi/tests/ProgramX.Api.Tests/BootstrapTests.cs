using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using ProgramX.Api.Bootstrap;
using ProgramX.Api.Controllers;
using ProgramX.Contract;
using ProgramX.Data;
using ProgramX.Model;

namespace ProgramX.Api.Tests;

[TestFixture]
public sealed class BootstrapTests
{
    [Test]
    public async Task InMemoryDatabaseIsRejectedWithoutCreatingAnAccount()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<ProgramXDbContext>(options => options.UseInMemoryDatabase(Guid.NewGuid().ToString()));
        services.AddIdentityCore<Account>().AddRoles<IdentityRole<Guid>>().AddEntityFrameworkStores<ProgramXDbContext>();
        services.AddScoped<IAdministratorBootstrapService, AdministratorBootstrapService>();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var bootstrap = scope.ServiceProvider.GetRequiredService<IAdministratorBootstrapService>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<Account>>();

        Assert.That(await bootstrap.CreateAsync("admin", "admin@example.test", "TestPassword1!", CancellationToken.None),
            Is.EqualTo(BootstrapResult.DatabaseUnsupported));
        Assert.That(await users.Users.CountAsync(), Is.Zero);
    }

    [TestCase(null, "supplied", 503)]
    [TestCase("configured", "wrong", 401)]
    [TestCase("configured", "configured", 200)]
    public async Task MiddlewareRequiresConfiguredSecret(string? configured, string supplied, int expectedStatus)
    {
        var context = new DefaultHttpContext();
        context.SetEndpoint(new Endpoint(_ => Task.CompletedTask,
            new EndpointMetadataCollection(new BootstrapProtectedAttribute()), "bootstrap"));
        context.Request.Headers["X-Bootstrap-Secret"] = supplied;
        context.Request.Headers.UserAgent = "test-agent";
        context.Response.Body = new MemoryStream();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Bootstrap:Secret"] = configured }).Build();
        var logger = new RecordingLogger<BootstrapAccessMiddleware>();
        var called = false;
        var middleware = new BootstrapAccessMiddleware(_ => { called = true; return Task.CompletedTask; });

        await middleware.InvokeAsync(context, configuration, logger);

        Assert.That(context.Response.StatusCode, Is.EqualTo(expectedStatus));
        Assert.That(called, Is.EqualTo(expectedStatus == 200));
        Assert.That(logger.Messages, Has.Some.Contains("bootstrap attempt"));
        Assert.That(logger.Messages, Has.None.Contains(supplied));
    }

    [TestCase(BootstrapResult.Created, 200)]
    [TestCase(BootstrapResult.AlreadyExists, 409)]
    [TestCase(BootstrapResult.InvalidInput, 422)]
    [TestCase(BootstrapResult.DatabaseUnsupported, 503)]
    public async Task ControllerMapsBootstrapResults(BootstrapResult result, int status)
    {
        var service = Substitute.For<IAdministratorBootstrapService>();
        service.CreateAsync("admin", "admin@example.test", "TestPassword1!", Arg.Any<CancellationToken>()).Returns(result);
        var logger = new RecordingLogger<AdminBootstrapController>();
        var controller = new AdminBootstrapController(service, logger)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var response = (ObjectResult)await controller.Create(
            new BootstrapAdminRequest("admin@example.test", "TestPassword1!"), CancellationToken.None);

        Assert.That(response.StatusCode, Is.EqualTo(status));
        var outcome = result == BootstrapResult.Created ? "succeeded" : result == BootstrapResult.DatabaseUnsupported ? "unavailable" : "denied";
        Assert.That(logger.Messages, Has.Some.Contains(outcome));
        Assert.That(logger.Messages, Has.None.Contains("TestPassword1!"));
    }

    private sealed class RecordingLogger<T> : ILogger<T>
    {
        public List<string> Messages { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Messages.Add(formatter(state, exception));
    }
}
