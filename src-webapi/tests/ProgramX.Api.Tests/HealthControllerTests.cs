using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using ProgramX.Api.Controllers;
using ProgramX.Contract;
using ProgramX.Data;

namespace ProgramX.Api.Tests;

[TestFixture]
public sealed class HealthControllerTests
{
    [TestCase(true, 200, "healthy")]
    [TestCase(false, 503, "unhealthy")]
    public async Task ReportsDatabaseConnectivity(bool connected, int expectedStatus, string expectedHealth)
    {
        var options = new DbContextOptionsBuilder<ProgramXDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString());
        if (!connected)
        {
            options.ReplaceService<IDatabaseCreator, UnavailableDatabaseCreator>();
        }
        await using var db = new ProgramXDbContext(options.Options);
        var controller = new HealthController(db);

        var response = (ObjectResult)await controller.Get(CancellationToken.None);

        Assert.That(response.StatusCode, Is.EqualTo(expectedStatus));
        var health = (HealthResponse)response.Value!;
        Assert.That(health.Status, Is.EqualTo(expectedHealth));
        Assert.That(health.Services["database"], Is.EqualTo(expectedHealth));
    }

    [Test]
    public void PropagatesCancellation()
    {
        var options = new DbContextOptionsBuilder<ProgramXDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ReplaceService<IDatabaseCreator, UnavailableDatabaseCreator>()
            .Options;
        using var db = new ProgramXDbContext(options);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var controller = new HealthController(db);

        Assert.ThrowsAsync<OperationCanceledException>(async () => await controller.Get(cancellation.Token));
    }

    private sealed class UnavailableDatabaseCreator : IDatabaseCreator
    {
        public bool CanConnect() => false;
        public Task<bool> CanConnectAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(false);
        }
        public bool EnsureCreated() => throw new NotSupportedException();
        public Task<bool> EnsureCreatedAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public bool EnsureDeleted() => throw new NotSupportedException();
        public Task<bool> EnsureDeletedAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
