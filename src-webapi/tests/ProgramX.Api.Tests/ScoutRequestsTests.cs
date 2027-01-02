using Microsoft.EntityFrameworkCore;
using NSubstitute;
using ProgramX.Api.ScoutScores;
using ProgramX.Api.Visits;
using ProgramX.Contract;
using ProgramX.Data;
using ProgramX.Model;

namespace ProgramX.Api.Tests;

[TestFixture]
public sealed class ScoutRequestsTests
{
    [Test]
    public async Task SummaryAndPageIncludeOnlyScoutRequestsInTheTerm()
    {
        var options = new DbContextOptionsBuilder<ProgramXDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new ProgramXDbContext(options);
        PageVisit Visit(int month, int day, int hour, string page, string? source = null, bool portal = false, string query = "") => new()
        {
            RecordedAt = new DateTimeOffset(2026, month, day, hour, 0, 0, TimeSpan.Zero),
            Page = page, Source = source, NavigatedToParentPortal = portal, QueryString = query
        };
        db.PageVisits.AddRange(Enumerable.Range(0, 21).Select(_ => Visit(9, 2, 10, "/scout-scores", "whatsapp")));
        db.PageVisits.AddRange(
            // 23:00 UTC in summer is the following day in the UK.
            Visit(9, 1, 23, "/", query: "?service=1stmarown-scouts"),
            Visit(9, 2, 11, "/scouts/messages", "whatsapp", portal: true),
            Visit(9, 2, 12, "/"),
            Visit(9, 2, 12, "/administration"),
            Visit(8, 1, 12, "/scout-scores"));
        await db.SaveChangesAsync();
        var osm = Substitute.For<IOsmScoreDirectoryClient>();
        osm.GetTermsAsync(Arg.Any<CancellationToken>()).Returns(new[]
        {
            new OsmScoreTerm("term-1", "Autumn", new DateOnly(2026, 9, 1), new DateOnly(2026, 12, 31))
        });
        var clock = Substitute.For<TimeProvider>();
        clock.GetUtcNow().Returns(new DateTimeOffset(2026, 9, 3, 12, 0, 0, TimeSpan.Zero));
        var service = new ScoutRequestsService(db, osm, clock);

        var summary = await service.GetSummaryAsync("term-1", CancellationToken.None);
        var secondPage = await service.GetPageAsync(new ScoutRequestQuery { TermId = "term-1", Page = 2 }, CancellationToken.None);
        var direct = await service.GetPageAsync(new ScoutRequestQuery
        {
            TermId = "term-1", Source = "(none)", ParentPortal = false, Date = new DateOnly(2026, 9, 2)
        }, CancellationToken.None);

        Assert.That(summary!.Days.Select(day => (day.Visits, day.ParentPortalVisits)),
            Is.EqualTo(new[] { (0, 0), (22, 1), (0, 0) }));
        Assert.That(summary.Sources.Select(source => (source.Source, source.Count)),
            Is.EqualTo(new[] { ((string?)null, 1), ("whatsapp", 21) }));
        Assert.That((secondPage!.TotalCount, secondPage.Page, secondPage.Items.Count), Is.EqualTo((23, 2, 3)));
        Assert.That(direct!.Items.Single().Page, Is.EqualTo("/"));
        Assert.That(await service.GetSummaryAsync("unknown", CancellationToken.None), Is.Null);
    }

    [Test]
    public async Task ReturnsFiltersAndSortsRecordedUsernames()
    {
        var options = new DbContextOptionsBuilder<ProgramXDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new ProgramXDbContext(options);
        var date = new DateTimeOffset(2026, 9, 2, 10, 0, 0, TimeSpan.Zero);
        db.PageVisits.AddRange(
            new PageVisit { RecordedAt = date, Page = "/scouts/messages", Username = "zoe" },
            new PageVisit { RecordedAt = date, Page = "/scouts/messages", Username = "alex" },
            new PageVisit { RecordedAt = date, Page = "/scouts/messages" });
        await db.SaveChangesAsync();
        var osm = Substitute.For<IOsmScoreDirectoryClient>();
        osm.GetTermsAsync(Arg.Any<CancellationToken>()).Returns(new[]
        {
            new OsmScoreTerm("term-1", "Autumn", new DateOnly(2026, 9, 1), new DateOnly(2026, 12, 31))
        });
        var service = new ScoutRequestsService(db, osm, TimeProvider.System);

        var sorted = await service.GetPageAsync(new ScoutRequestQuery { TermId = "term-1", SortBy = "username", SortDirection = "asc" }, CancellationToken.None);
        var filtered = await service.GetPageAsync(new ScoutRequestQuery { TermId = "term-1", Username = "alex" }, CancellationToken.None);

        Assert.That(sorted!.Items.Select(item => item.Username), Is.EqualTo(new string?[] { null, "alex", "zoe" }));
        Assert.That(filtered!.Items.Select(item => item.Username), Is.EqualTo(new[] { "alex" }));
    }
}
