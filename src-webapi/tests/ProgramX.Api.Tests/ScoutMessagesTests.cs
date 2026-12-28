using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using ProgramX.Api.ScoutMessages;
using ProgramX.Contract;
using ProgramX.Data;
using ProgramX.Model;

namespace ProgramX.Api.Tests;

[TestFixture]
public sealed class ScoutMessagesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid UserId = Guid.Parse("b13e2d88-21a1-4daf-a965-723f10fdd123");

    [Test]
    public void PublicListingIsAnonymousAndManagementRequiresScoutingRole()
    {
        var type = typeof(ScoutMessagesController);
        Assert.That(type.GetMethod(nameof(ScoutMessagesController.GetActive))!
            .GetCustomAttributes(typeof(AllowAnonymousAttribute), false), Is.Not.Empty);
        foreach (var name in new[] { nameof(ScoutMessagesController.GetPage), nameof(ScoutMessagesController.GetById),
                     nameof(ScoutMessagesController.Add), nameof(ScoutMessagesController.BulkDelete) })
        {
            var authorization = type.GetMethod(name)!.GetCustomAttributes(typeof(AuthorizeAttribute), false)
                .Cast<AuthorizeAttribute>().Single();
            Assert.That(authorization.Policy, Is.EqualTo(ProgramXConstants.ScoutingRole), name);
        }
    }

    [Test]
    public async Task PublicMessagesExcludeExpiredAtBoundaryAndDeletedWhileManagementIncludesExpired()
    {
        await using var db = CreateDb();
        db.ScoutMessages.AddRange(
            Message("Permanent", Now.AddMinutes(-5), null),
            Message("Future", Now.AddMinutes(-1), Now.AddMinutes(1)),
            Message("Boundary", Now.AddMinutes(-2), Now),
            Message("Past", Now.AddMinutes(-3), Now.AddMinutes(-1)),
            Message("Deleted", Now, null, deleted: true));
        await db.SaveChangesAsync();
        var service = Service(db);

        var active = await service.GetActiveAsync(CancellationToken.None);
        var managed = await service.GetPageAsync(1, 15, CancellationToken.None);

        Assert.That(active.Select(message => message.Heading), Is.EqualTo(new[] { "Future", "Permanent" }));
        Assert.That(managed.TotalCount, Is.EqualTo(4));
        Assert.That(managed.Items.Select(message => message.Heading), Is.EqualTo(new[] { "Future", "Boundary", "Past", "Permanent" }));
    }

    [Test]
    public async Task ManagementPagesContainFifteenItemsInDescendingPostingOrder()
    {
        await using var db = CreateDb();
        db.ScoutMessages.AddRange(Enumerable.Range(0, 17)
            .Select(index => Message(index.ToString(), Now.AddMinutes(-index), null)));
        await db.SaveChangesAsync();
        var service = Service(db);

        var first = await service.GetPageAsync(1, 15, CancellationToken.None);
        var second = await service.GetPageAsync(2, 15, CancellationToken.None);

        Assert.That(first.Items, Has.Count.EqualTo(15));
        Assert.That(second.Items.Select(message => message.Heading), Is.EqualTo(new[] { "15", "16" }));
        Assert.That(second.TotalCount, Is.EqualTo(17));
        await Assert.ThrowsAsync<ScoutMessageValidationException>(() => service.GetPageAsync(1, 16, CancellationToken.None));
    }

    [TestCase("2027-01-15T12:30", "2027-01-15T12:30:00+00:00")]
    [TestCase("2027-07-15T12:30", "2027-07-15T11:30:00+00:00")]
    public async Task AddConvertsIsleOfManLocalExpirationToUtc(string local, string expected)
    {
        await using var db = CreateDb();
        var result = await Service(db).AddAsync(new CreateScoutMessageRequest(" Heading ", "**Body**", " Leader ", local), UserId, CancellationToken.None);
        Assert.That(result.ExpiresAt, Is.EqualTo(DateTimeOffset.Parse(expected)));
        Assert.That(result.PostedAt, Is.EqualTo(Now));
        Assert.That(result.Heading, Is.EqualTo("Heading"));
        Assert.That(result.Body, Is.EqualTo("**Body**"));
        Assert.That(result.Author, Is.EqualTo("Leader"));
    }

    [TestCase("2027-03-28T01:30")]
    [TestCase("2027-10-31T01:30")]
    [TestCase("not-a-date")]
    public async Task AddRejectsInvalidOrAmbiguousLocalExpiration(string local)
    {
        await using var db = CreateDb();
        var service = Service(db);
        await Assert.ThrowsAsync<ScoutMessageValidationException>(() =>
            service.AddAsync(new CreateScoutMessageRequest("Heading", "Body", "Leader", local), UserId, CancellationToken.None));
        Assert.That(db.ScoutMessages, Is.Empty);
    }

    [Test]
    public async Task AddRequiresAllTextFieldsAndAcceptsNoExpiration()
    {
        await using var db = CreateDb();
        var service = Service(db);
        await Assert.ThrowsAsync<ScoutMessageValidationException>(() =>
            service.AddAsync(new CreateScoutMessageRequest(" ", "Body", "Leader", null), UserId, CancellationToken.None));
        await Assert.ThrowsAsync<ScoutMessageValidationException>(() =>
            service.AddAsync(new CreateScoutMessageRequest("Heading", "", "Leader", null), UserId, CancellationToken.None));
        await Assert.ThrowsAsync<ScoutMessageValidationException>(() =>
            service.AddAsync(new CreateScoutMessageRequest("Heading", "Body", " ", null), UserId, CancellationToken.None));
        var result = await service.AddAsync(new CreateScoutMessageRequest("Heading", "Body", "Leader", null), UserId, CancellationToken.None);
        Assert.That(result.ExpiresAt, Is.Null);
    }

    [Test]
    public async Task DeletionIsAtomicSoftDeletionAndRecordsTheActor()
    {
        await using var db = CreateDb();
        var first = Message("First", Now, null);
        var second = Message("Second", Now, null);
        db.ScoutMessages.AddRange(first, second);
        await db.SaveChangesAsync();
        var service = Service(db);

        Assert.That(await service.SoftDeleteAsync([first.Id, Guid.NewGuid()], UserId, CancellationToken.None), Is.False);
        Assert.That(first.IsDeleted, Is.False);
        Assert.That(await service.SoftDeleteAsync([first.Id, second.Id], UserId, CancellationToken.None), Is.True);
        Assert.That(first.IsDeleted, Is.True);
        Assert.That(first.DeletedAt, Is.EqualTo(Now));
        Assert.That(first.DeletedByUserId, Is.EqualTo(UserId));
        Assert.That(await service.GetActiveAsync(CancellationToken.None), Is.Empty);
        Assert.That((await service.GetPageAsync(1, 15, CancellationToken.None)).TotalCount, Is.Zero);
        await Assert.ThrowsAsync<ScoutMessageValidationException>(() => service.SoftDeleteAsync([first.Id, first.Id], UserId, CancellationToken.None));
    }

    private static ScoutMessage Message(string heading, DateTimeOffset posted, DateTimeOffset? expires, bool deleted = false) => new()
    {
        Id = Guid.NewGuid(), Heading = heading, Body = "Body", Author = "Leader",
        PostedAt = posted, ExpiresAt = expires, EnteredByUserId = UserId, IsDeleted = deleted,
        DeletedAt = deleted ? Now : null, DeletedByUserId = deleted ? UserId : null
    };

    private static ProgramXDbContext CreateDb() => new(new DbContextOptionsBuilder<ProgramXDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static ScoutMessagesService Service(ProgramXDbContext db) => new(new ScoutMessageRepository(db), new FixedClock());

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
