using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ProgramX.Api.Bootstrap;
using ProgramX.Contract;
using ProgramX.Data;
using ProgramX.Model;

namespace ProgramX.Api.Tests;

[TestFixture]
public sealed class BootstrapSqlTests
{
    [Test]
    public async Task CreatesOneAdministratorAndRejectsLaterAttempts()
    {
        await WithDatabase(async connectionString =>
        {
            await using var provider = CreateProvider(connectionString);
            await using var scope = provider.CreateAsyncScope();
            var bootstrap = scope.ServiceProvider.GetRequiredService<IAdministratorBootstrapService>();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<Account>>();

            Assert.That(await bootstrap.CreateAsync("admin", "admin@example.test", "weak", CancellationToken.None), Is.EqualTo(BootstrapResult.InvalidInput));
            Assert.That(await users.Users.CountAsync(), Is.Zero);
            Assert.That(await bootstrap.CreateAsync("admin", "admin@example.test", "ValidPassword1!", CancellationToken.None), Is.EqualTo(BootstrapResult.Created));
            Assert.That(await bootstrap.CreateAsync("admin", "admin@example.test", "ValidPassword1!", CancellationToken.None), Is.EqualTo(BootstrapResult.AlreadyExists));
            var account = await users.FindByNameAsync("admin");
            Assert.That(account, Is.Not.Null);
            Assert.That(await users.IsInRoleAsync(account!, ProgramXConstants.AdminRole), Is.True);
            Assert.That(await users.CheckPasswordAsync(account!, "ValidPassword1!"), Is.True);
            Assert.That(await users.Users.CountAsync(), Is.EqualTo(1));
        });
    }

    [Test]
    public async Task ConcurrentAttemptsCreateOnlyOneAdministrator()
    {
        await WithDatabase(async connectionString =>
        {
            await using var provider = CreateProvider(connectionString);
            async Task<BootstrapResult> Attempt()
            {
                await using var scope = provider.CreateAsyncScope();
                return await scope.ServiceProvider.GetRequiredService<IAdministratorBootstrapService>()
                    .CreateAsync("admin", "admin@example.test", "ValidPassword1!", CancellationToken.None);
            }

            var results = await Task.WhenAll(Attempt(), Attempt());
            Assert.That(results, Is.EquivalentTo(new[] { BootstrapResult.Created, BootstrapResult.AlreadyExists }));
            await using var verify = provider.CreateAsyncScope();
            Assert.That(await verify.ServiceProvider.GetRequiredService<UserManager<Account>>().Users.CountAsync(), Is.EqualTo(1));
        });
    }

    [Test]
    public async Task HttpEndpointRequiresSecretAndCreatesAUsableAdministrator()
    {
        await WithDatabase(async connectionString =>
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();

            var start = new ProcessStartInfo("dotnet") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
            start.ArgumentList.Add(typeof(ProgramX.Api.Controllers.AdminBootstrapController).Assembly.Location);
            start.Environment["ASPNETCORE_URLS"] = $"http://127.0.0.1:{port}";
            start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
            start.Environment["ConnectionStrings__DefaultConnection"] = connectionString;
            start.Environment["Database__Provider"] = "SqlServer";
            start.Environment["Database__AutoMigrate"] = "false";
            start.Environment["Jwt__SigningKey"] = "test-only-signing-key-with-at-least-32-characters";
            start.Environment["Bootstrap__Secret"] = "test-only-bootstrap-secret";
            start.Environment["APPLICATIONINSIGHTS_CONNECTION_STRING"] = "";
            using var process = Process.Start(start) ?? throw new InvalidOperationException("Failed to start the API.");
            var output = process.StandardOutput.ReadToEndAsync();
            var errors = process.StandardError.ReadToEndAsync();
            try
            {
                using var client = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}"), Timeout = TimeSpan.FromSeconds(3) };
                var ready = false;
                for (var attempt = 0; attempt < 40 && !ready; attempt++)
                {
                    if (process.HasExited)
                    {
                        Assert.Fail("API exited before becoming ready.");
                    }
                    try
                    {
                        using var health = await client.GetAsync("/api/health");
                        ready = health.IsSuccessStatusCode;
                    }
                    catch (HttpRequestException)
                    {
                        await Task.Delay(250);
                    }
                }
                Assert.That(ready, Is.True, "API did not become ready.");

                var request = new BootstrapAdminRequest("admin@example.test", "ValidPassword1!");
                using var unauthorized = await client.PostAsJsonAsync("/api/admin/bootstrap/", request);
                Assert.That(unauthorized.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
                client.DefaultRequestHeaders.Add("X-Bootstrap-Secret", "test-only-bootstrap-secret");
                using var created = await client.PostAsJsonAsync("/api/admin/bootstrap", request);
                Assert.That(created.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                using var repeated = await client.PostAsJsonAsync("/api/admin/bootstrap", request);
                Assert.That(repeated.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
                using var signIn = await client.PostAsJsonAsync("/api/auth/sign-in", new SignInRequest("admin", "ValidPassword1!"));
                Assert.That(signIn.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                var signedIn = await signIn.Content.ReadFromJsonAsync<SignInResponse>();
                Assert.That(signedIn?.Role, Is.EqualTo(ProgramXConstants.AdminRole));
            }
            finally
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                }
                await process.WaitForExitAsync();
                await output;
                await errors;
            }
        });
    }

    private static ServiceProvider CreateProvider(string connectionString)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<ProgramXDbContext>(options =>
            options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure()));
        services.AddIdentityCore<Account>(options => options.User.RequireUniqueEmail = true)
            .AddRoles<IdentityRole<Guid>>().AddEntityFrameworkStores<ProgramXDbContext>();
        services.AddScoped<IAdministratorBootstrapService, AdministratorBootstrapService>();
        return services.BuildServiceProvider();
    }

    private static async Task WithDatabase(Func<string, Task> test)
    {
        var serverConnection = Environment.GetEnvironmentVariable("PROGRAMX_BOOTSTRAP_TEST_SQL");
        if (string.IsNullOrWhiteSpace(serverConnection))
        {
            Assert.Ignore("Set PROGRAMX_BOOTSTRAP_TEST_SQL to a disposable SQL Server to run bootstrap integration tests.");
        }

        var builder = new SqlConnectionStringBuilder(serverConnection)
        {
            InitialCatalog = $"ProgramXBootstrapTest_{Guid.NewGuid():N}"
        };
        var connectionString = builder.ConnectionString;
        await using var provider = CreateProvider(connectionString);
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ProgramXDbContext>();
        await db.Database.EnsureCreatedAsync();
        try
        {
            await test(connectionString);
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }
}
