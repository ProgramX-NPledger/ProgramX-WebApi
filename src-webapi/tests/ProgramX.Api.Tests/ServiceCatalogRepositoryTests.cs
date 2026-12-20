using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using ProgramX.Data;
using ProgramX.Model;

namespace ProgramX.Api.Tests;

[TestFixture]
public sealed class ServiceCatalogRepositoryTests
{
    [Test]
    public async Task GetAllOrdersServicesByDisplayOrder()
    {
        var options = new DbContextOptionsBuilder<ProgramXDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var db = new ProgramXDbContext(options);
        db.ServiceCatalogEntries.AddRange(
            new ServiceCatalogEntry { Id = Guid.NewGuid(), Name = "Later", FriendlyName = "Later", DisplayOrder = 2, Audience = "All", Status = "Available" },
            new ServiceCatalogEntry { Id = Guid.NewGuid(), Name = "First", FriendlyName = "First", DisplayOrder = 1, Audience = "All", Status = "Available" });
        await db.SaveChangesAsync();

        var repository = new ServiceCatalogRepository(db);
        var result = await repository.GetAllAsync(CancellationToken.None);

        Assert.That(result.Select(x => x.Name), Is.EqualTo(new[] { "First", "Later" }));
    }
}
