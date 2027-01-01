using System.Data.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Http;
using NSubstitute;
using ProgramX.Api.Controllers;
using ProgramX.Api.Osm;
using ProgramX.Api.Scouts;
using ProgramX.Data;

namespace ProgramX.Api.Tests;

[TestFixture]
public sealed class OsmCacheTests
{
    [Test]
    public async Task AdminStatusChecksLiveOsmAndShowsLatestCacheTimeEvenWhenOsmFails()
    {
        var options = new DbContextOptionsBuilder<ProgramXDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new ProgramXDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var clock = new TestClock();
        var cache = new OsmCache(db, clock, NullLogger<OsmCache>.Instance);
        var tokens = Substitute.For<IOsmTokenClient>();
        tokens.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("synthetic-token");
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Osm:SectionId"] = "123" }).Build();
        var handler = new UpcomingHandler();
        var live = new OsmUpcomingClient(new HttpClient(handler), tokens, config, NullLogger<OsmUpcomingClient>.Instance);
        var endpoint = new OsmTokenEndpoint(new HttpClient(handler), config, NullLogger<OsmTokenEndpoint>.Instance);
        var store = Substitute.For<IOsmTokenStore>();
        OsmTokens? stored = new("token", "refresh", clock.Now, "section:event:read");
        store.ExecuteAsync(Arg.Any<Func<OsmTokens?, Task<(OsmTokens? Updated, string? Result)>>>(), Arg.Any<CancellationToken>())
            .Returns(async call => (await call.Arg<Func<OsmTokens?, Task<(OsmTokens? Updated, string? Result)>>>()(stored)).Result);
        var controller = new AdminOsmCacheController(cache)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var empty = (AdminOsmStatusResponse)((OkObjectResult)(await controller.Status(live, endpoint, store, NullLogger<AdminOsmCacheController>.Instance, CancellationToken.None)).Result!).Value!;
        Assert.That(empty.Health, Is.EqualTo("healthy"));
        Assert.That(empty.LatestCachedAt, Is.Null);
        Assert.That(empty.GrantedScopes, Is.EqualTo(new[] { "section:event:read" }));
        Assert.That(empty.RequestedScopes, Does.Contain("section:member:read"));
        Assert.That(handler.Count, Is.EqualTo(1));
        Assert.That(controller.Response.Headers.CacheControl.ToString(), Is.EqualTo("no-store"));

        await cache.GetOrLoadAsync("one", _ => Task.FromResult("one"), _ => true, CancellationToken.None);
        clock.Now = clock.Now.AddHours(1);
        await cache.GetOrLoadAsync("two", _ => Task.FromResult("two"), _ => true, CancellationToken.None);
        handler.FailTerms = true;
        stored = new OsmTokens("token", "refresh", clock.Now);
        var failed = (AdminOsmStatusResponse)((OkObjectResult)(await controller.Status(live, endpoint, store, NullLogger<AdminOsmCacheController>.Instance, CancellationToken.None)).Result!).Value!;
        Assert.That(failed.Health, Is.EqualTo("unhealthy"));
        Assert.That(failed.LatestCachedAt, Is.EqualTo(clock.Now));
        Assert.That(failed.GrantedScopes, Is.Null);
        Assert.That(handler.Count, Is.EqualTo(2));

        await cache.FlushAsync(CancellationToken.None);
        Assert.That(await cache.GetLatestStoredAtAsync(CancellationToken.None), Is.Null);
    }

    [Test]
    public async Task DetailCacheDoesNotReuseEntriesWithoutHelperCounts()
    {
        var options = new DbContextOptionsBuilder<ProgramXDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new ProgramXDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var clock = new TestClock();
        var cache = new OsmCache(db, clock, NullLogger<OsmCache>.Instance);
        var oldActivity = new UpcomingScoutsActivity("10", "meeting", "Old meeting", new DateOnly(2099, 1, 2),
            null, null, true, null, null);
        var oldDetail = new UpcomingScoutsActivityDetail(oldActivity, null, null, null, false, null);
        await cache.GetOrLoadAsync("123:detail:meeting:10", _ => Task.FromResult(oldDetail), _ => true, CancellationToken.None);
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Osm:SectionId"] = "123" }).Build();
        var tokens = Substitute.For<IOsmTokenClient>();
        tokens.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("synthetic-token");
        var handler = new UpcomingHandler();
        var live = new OsmUpcomingClient(new HttpClient(handler), tokens, config, NullLogger<OsmUpcomingClient>.Instance);
        var client = new CachedOsmUpcomingClient(live, cache, config, clock);

        var detail = await client.GetDetailAsync("meeting", "10", CancellationToken.None);

        Assert.That(detail!.Activity.Title, Is.EqualTo("Meeting"));
        Assert.That(handler.Count, Is.GreaterThan(0));
    }

    [Test]
    public async Task BatchReadsEntriesRegardlessOfAgeFromTheCurrentGeneration()
    {
        var options = new DbContextOptionsBuilder<ProgramXDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new ProgramXDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var clock = new TestClock();
        var cache = new OsmCache(db, clock, NullLogger<OsmCache>.Instance);
        await cache.GetOrLoadAsync("one", _ => Task.FromResult("first"), _ => true, CancellationToken.None);
        clock.Now = clock.Now.AddMinutes(30);
        await cache.GetOrLoadAsync("two", _ => Task.FromResult("second"), _ => true, CancellationToken.None);
        clock.Now = clock.Now.AddDays(30);
        var snapshot = await cache.GetReadSnapshotAsync(["one", "two", "missing"], CancellationToken.None);
        Assert.That(cache.TryGetCachedJson(snapshot, "one", out _), Is.True);
        Assert.That(cache.TryGetCachedJson(snapshot, "two", out _), Is.True);
        Assert.That(cache.TryGetCachedJson(snapshot, "missing", out _), Is.False);
        await cache.FlushAsync(CancellationToken.None);
        snapshot = await cache.GetReadSnapshotAsync(["two"], CancellationToken.None);
        Assert.That(cache.TryGetCachedJson(snapshot, "two", out _), Is.False);
    }

    [Test]
    public async Task BatchSnapshotReusesEntriesAndReadsKeysOutsideTheSnapshotNormally()
    {
        var options = new DbContextOptionsBuilder<ProgramXDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new ProgramXDbContext(options);
        await using var otherDb = new ProgramXDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var clock = new TestClock();
        var cache = new OsmCache(db, clock, NullLogger<OsmCache>.Instance);
        var other = new OsmCache(otherDb, clock, NullLogger<OsmCache>.Instance);
        await cache.GetOrLoadAsync("one", _ => Task.FromResult("old"), _ => true, CancellationToken.None);
        clock.Now = clock.Now.AddHours(2);
        var snapshot = await cache.GetReadSnapshotAsync(["one"], CancellationToken.None);
        await other.GetOrLoadAsync("two", _ => Task.FromResult("other"), _ => true, CancellationToken.None);

        Task<string> Unavailable(CancellationToken _) => throw new OsmTokenException(503, transient: true);
        Assert.That(await cache.GetOrLoadAsync("one", Unavailable, _ => true, CancellationToken.None, snapshot), Is.EqualTo("old"));
        Assert.That(await cache.GetOrLoadAsync("two", Unavailable, _ => true, CancellationToken.None, snapshot), Is.EqualTo("other"));
    }

    [Test]
    public async Task BatchSnapshotAfterFlushDoesNotContainOldEntries()
    {
        var options = new DbContextOptionsBuilder<ProgramXDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new ProgramXDbContext(options);
        await using var otherDb = new ProgramXDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var clock = new TestClock();
        var cache = new OsmCache(db, clock, NullLogger<OsmCache>.Instance);
        var other = new OsmCache(otherDb, clock, NullLogger<OsmCache>.Instance);
        await cache.GetOrLoadAsync("one", _ => Task.FromResult("old"), _ => true, CancellationToken.None);
        clock.Now = clock.Now.AddHours(2);
        await other.FlushAsync(CancellationToken.None);
        var snapshot = await cache.GetReadSnapshotAsync(["one"], CancellationToken.None);
        await Assert.ThrowsAsync<OsmTokenException>(async () =>
            await cache.GetOrLoadAsync<string>("one", _ => throw new OsmTokenException(503, transient: true),
                _ => true, CancellationToken.None, snapshot));
    }

    [Test]
    public async Task BatchReadFailureFallsBackToIndividualLoads()
    {
        var options = new DbContextOptionsBuilder<ProgramXDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new ProgramXDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var cache = new OsmCache(db, new TestClock(), NullLogger<OsmCache>.Instance);
        db.OsmCacheGenerations.Remove(await db.OsmCacheGenerations.SingleAsync());
        await db.SaveChangesAsync();
        var snapshot = await cache.GetReadSnapshotAsync(["one"], CancellationToken.None);
        Assert.That(snapshot, Is.Null);
        Assert.That(await cache.GetOrLoadAsync("one", _ => Task.FromResult("live"), _ => true,
            CancellationToken.None, snapshot), Is.EqualTo("live"));
    }

    [Test]
    public async Task FlushResetsTheGenerationWithinAReadScope()
    {
        var options = new DbContextOptionsBuilder<ProgramXDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new ProgramXDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var cache = new OsmCache(db, new TestClock(), NullLogger<OsmCache>.Instance);
        using (cache.BeginReadScope())
        {
            await cache.GetOrLoadAsync("one", _ => Task.FromResult("old"), _ => true, CancellationToken.None);
            await cache.FlushAsync(CancellationToken.None);
            Assert.That(await cache.GetOrLoadAsync("one", _ => Task.FromResult("new"), _ => true, CancellationToken.None),
                Is.EqualTo("new"));
            var snapshot = await cache.GetReadSnapshotAsync(["one"], CancellationToken.None);
            Assert.That(cache.TryGetCachedJson(snapshot, "one", out _), Is.True);
        }
    }

    [Test]
    public async Task DashboardBatchReturnsCachedAndFailedItemsIndependently()
    {
        var options = new DbContextOptionsBuilder<ProgramXDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        var clock = new TestClock();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Osm:SectionId"] = "123" }).Build();
        var tokens = Substitute.For<IOsmTokenClient>();
        tokens.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("synthetic-token");
        var handler = new UpcomingHandler();
        var services = new ServiceCollection()
            .AddSingleton(options)
            .AddScoped<ProgramXDbContext>()
            .AddScoped(provider => new OsmCache(provider.GetRequiredService<ProgramXDbContext>(), clock, NullLogger<OsmCache>.Instance))
            .AddScoped(_ => new OsmUpcomingClient(new HttpClient(handler), tokens, config, NullLogger<OsmUpcomingClient>.Instance))
            .BuildServiceProvider();
        await using var provider = services;
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ProgramXDbContext>();
        await db.Database.EnsureCreatedAsync();
        var cache = scope.ServiceProvider.GetRequiredService<OsmCache>();
        await cache.GetOrLoadAsync("123:dashboard-extra:meeting:10:1:description",
            _ => Task.FromResult(new UpcomingActivityExtra(Description: "[Camp]")), _ => true, CancellationToken.None);
        await cache.GetOrLoadAsync("123:files:meeting:10",
            _ => Task.FromResult<IReadOnlyList<ScoutsSectionFile>>([new("42", "Guide", 1)]), _ => true, CancellationToken.None);
        clock.Now = clock.Now.AddDays(30);
        var upcoming = Substitute.For<IOsmUpcomingClient>();
        upcoming.GetDashboardSummaryAsync(Arg.Any<CancellationToken>()).Returns(
            [new UpcomingSummaryItem(new UpcomingScoutsActivity("10", "meeting", "Meeting", new DateOnly(2099, 1, 2),
                null, null, null, null, null), "1")]);
        var controller = new ScoutsDashboardExtrasController(upcoming, cache, config,
            provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<ScoutsDashboardExtrasController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        var reference = Guid.NewGuid().ToString();
        controller.Request.Headers["X-Correlation-ID"] = reference;
        await using var body = new MemoryStream();
        controller.Response.Body = body;
        Assert.That(await controller.Get(CancellationToken.None), Is.InstanceOf<EmptyResult>());
        body.Position = 0;
        using var reader = new StreamReader(body);
        var lines = (await reader.ReadToEndAsync()).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        var items = lines.Select(line => System.Text.Json.JsonSerializer.Deserialize<DashboardExtraResult>(
            line, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!).ToArray();
        Assert.That(items, Has.Length.EqualTo(3));
        Assert.That(items.Single(item => item.Kind == "description").Extra!.Description, Is.EqualTo("[Camp]"));
        Assert.That(items.Single(item => item.Kind == "files").Extra!.HasFiles, Is.True);
        Assert.That(items.Single(item => item.Kind == "at-home").CorrelationId, Is.EqualTo(reference));
        Assert.That(items.Select(item => item.Kind), Is.EqualTo(new[] { "description", "files", "at-home" }));
        await upcoming.Received(1).GetDashboardSummaryAsync(Arg.Any<CancellationToken>());
        Assert.That(handler.Count, Is.EqualTo(1));
    }

    [Test]
    public async Task UsesCachedDataRegardlessOfAgeUntilFlushed()
    {
        var options = new DbContextOptionsBuilder<ProgramXDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new ProgramXDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var clock = new TestClock();
        var cache = new OsmCache(db, clock, NullLogger<OsmCache>.Instance);
        var calls = 0;
        Task<string> Load(CancellationToken _) => Task.FromResult($"version-{++calls}");
        Assert.That(await cache.GetOrLoadAsync("section:list", Load, _ => true, CancellationToken.None), Is.EqualTo("version-1"));
        Assert.That(await cache.GetOrLoadAsync("section:list", Load, _ => true, CancellationToken.None), Is.EqualTo("version-1"));
        Assert.That(calls, Is.EqualTo(1));
        clock.Now = clock.Now.AddDays(30);
        Assert.That(await cache.GetOrLoadAsync("section:list", Load, _ => true, CancellationToken.None), Is.EqualTo("version-1"));
        Assert.That(calls, Is.EqualTo(1));
        await cache.FlushAsync(CancellationToken.None);
        Assert.That(await cache.GetOrLoadAsync("section:list", Load, _ => true, CancellationToken.None), Is.EqualTo("version-2"));
        Assert.That(calls, Is.EqualTo(2));
    }

    [Test]
    public async Task SkipsIncompleteAndMissingResultsAndFallsBackWhenCacheIsNotInitialized()
    {
        var options = new DbContextOptionsBuilder<ProgramXDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new ProgramXDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var cache = new OsmCache(db, new TestClock(), NullLogger<OsmCache>.Instance);
        var calls = 0;
        Task<string?> Load(CancellationToken _) => Task.FromResult<string?>(++calls == 1 ? null : "partial");
        Assert.That(await cache.GetOrLoadAsync("one", Load, _ => false, CancellationToken.None), Is.Null);
        Assert.That(await cache.GetOrLoadAsync("one", Load, _ => false, CancellationToken.None), Is.EqualTo("partial"));
        Assert.That(calls, Is.EqualTo(2));
        Assert.That(await db.OsmCacheEntries.CountAsync(), Is.Zero);
        db.OsmCacheGenerations.Remove(await db.OsmCacheGenerations.SingleAsync());
        await db.SaveChangesAsync();
        Assert.That(await cache.GetOrLoadAsync("one", Load, _ => true, CancellationToken.None), Is.EqualTo("partial"));
        Assert.That(await db.OsmCacheEntries.CountAsync(), Is.Zero);
    }

    [Test]
    public async Task UpcomingClientCachesOnlyProcessedDataAndFiltersPastActivities()
    {
        var options = new DbContextOptionsBuilder<ProgramXDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new ProgramXDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var clock = new TestClock { Now = new DateTimeOffset(2099, 1, 2, 23, 30, 0, TimeSpan.Zero) };
        var handler = new UpcomingHandler();
        var tokens = Substitute.For<IOsmTokenClient>();
        tokens.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("synthetic-token");
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Osm:SectionId"] = "123" }).Build();
        var live = new OsmUpcomingClient(new HttpClient(handler), tokens, config, NullLogger<OsmUpcomingClient>.Instance);
        var client = new CachedOsmUpcomingClient(live, new OsmCache(db, clock, NullLogger<OsmCache>.Instance), config, clock);

        Assert.That((await client.GetUpcomingAsync(CancellationToken.None)).Single().Description, Is.EqualTo("[Camp] Bring a coat"));
        Assert.That((await client.GetUpcomingAsync(CancellationToken.None)).Single().Description, Is.EqualTo("[Camp] Bring a coat"));
        Assert.That(handler.Count, Is.EqualTo(4));
        var entry = await db.OsmCacheEntries.SingleAsync();
        Assert.That(entry.Json, Does.Not.Contain("private-member").And.Not.Contain("synthetic-token"));
        clock.Now = clock.Now.AddMinutes(40);
        Assert.That(await client.GetUpcomingAsync(CancellationToken.None), Is.Empty);
        Assert.That(handler.Count, Is.EqualTo(4));
    }

    [Test]
    public async Task DashboardLoadsSummaryFirstAndCachesSuccessfulExtrasIndividually()
    {
        var options = new DbContextOptionsBuilder<ProgramXDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new ProgramXDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var handler = new UpcomingHandler { FailDescription = true, MissingStartTime = true };
        var tokens = Substitute.For<IOsmTokenClient>();
        tokens.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("synthetic-token");
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Osm:SectionId"] = "123" }).Build();
        var clock = new TestClock();
        var live = new OsmUpcomingClient(new HttpClient(handler), tokens, config, NullLogger<OsmUpcomingClient>.Instance);
        var client = new CachedOsmUpcomingClient(live, new OsmCache(db, clock, NullLogger<OsmCache>.Instance), config, clock);

        var summary = await client.GetDashboardAsync(CancellationToken.None);
        Assert.That(summary.Single().Description, Is.Null);
        Assert.That(handler.Count, Is.EqualTo(3), "The list must not request individual descriptions.");
        await Assert.ThrowsAsync<OsmTokenException>(async () =>
            await client.GetDashboardExtraAsync("meeting", "10", "description", CancellationToken.None));
        handler.FailDescription = false;
        Assert.That((await client.GetDashboardExtraAsync("meeting", "10", "description", CancellationToken.None))!.Description,
            Is.EqualTo("[Camp] Bring a coat"));
        Assert.That((await client.GetDashboardExtraAsync("meeting", "10", "description", CancellationToken.None))!.Description,
            Is.EqualTo("[Camp] Bring a coat"));
        Assert.That(handler.Count, Is.EqualTo(5), "Failed extras must be retried and successful extras cached.");
        Assert.That(await client.GetDashboardExtraAsync("meeting", "999", "description", CancellationToken.None), Is.Null);
        Assert.That(handler.Count, Is.EqualTo(5));
    }

    [Test]
    public async Task EventDashboardExtrasAreFetchedSeparately()
    {
        var handler = new EventExtraHandler();
        var tokens = Substitute.For<IOsmTokenClient>();
        tokens.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("synthetic-token");
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Osm:SectionId"] = "123" }).Build();
        var client = new OsmUpcomingClient(new HttpClient(handler), tokens, config, NullLogger<OsmUpcomingClient>.Instance);

        var description = await client.GetDashboardExtraAsync("event", "20", "1", "description", CancellationToken.None);
        Assert.That(description.Description, Is.EqualTo("[Camp]"));
        Assert.That(handler.Paths, Is.EqualTo(new[] { "/v3/events/event/20/summary" }));
        var atHome = await client.GetDashboardExtraAsync("event", "20", "1", "at-home", CancellationToken.None);
        Assert.That(atHome.Enabled, Is.True);
        var badges = await client.GetDashboardExtraAsync("event", "20", "1", "badges", CancellationToken.None);
        Assert.That(badges.Badges!.Single().Name, Is.EqualTo("Skills"));
        Assert.That(handler.Paths, Is.EqualTo(new[] {
            "/v3/events/event/20/summary", "/v3/events/event/20/basic_details", "/v3/events/event/20/badges" }));
    }

    [Test]
    public async Task UnavailableDescriptionsAreReportedAndRetriedInsteadOfCached()
    {
        var options = new DbContextOptionsBuilder<ProgramXDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new ProgramXDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var handler = new UpcomingHandler { FailDescription = true };
        var tokens = Substitute.For<IOsmTokenClient>();
        tokens.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("synthetic-token");
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Osm:SectionId"] = "123" }).Build();
        var clock = new TestClock();
        var live = new OsmUpcomingClient(new HttpClient(handler), tokens, config, NullLogger<OsmUpcomingClient>.Instance);
        var client = new CachedOsmUpcomingClient(live, new OsmCache(db, clock, NullLogger<OsmCache>.Instance), config, clock);

        Assert.That((await client.GetUpcomingAsync(CancellationToken.None)).Single().DescriptionUnavailable, Is.True);
        Assert.That(await db.OsmCacheEntries.CountAsync(), Is.Zero);
        handler.FailDescription = false;
        var recovered = (await client.GetUpcomingAsync(CancellationToken.None)).Single();
        Assert.That(recovered.DescriptionUnavailable, Is.False);
        Assert.That(recovered.Description, Is.EqualTo("[Camp] Bring a coat"));
        Assert.That(await db.OsmCacheEntries.CountAsync(), Is.EqualTo(1));
    }

    [Test]
    public async Task FileListsAreCachedButDownloadsRecheckTheLiveManifest()
    {
        var options = new DbContextOptionsBuilder<ProgramXDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new ProgramXDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var handler = new FilesHandler();
        var tokens = Substitute.For<IOsmTokenClient>();
        tokens.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("synthetic-token");
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Osm:SectionId"] = "123" }).Build();
        var live = new OsmSectionFilesClient(new HttpClient(handler), tokens, config, NullLogger<OsmSectionFilesClient>.Instance);
        var client = new CachedOsmSectionFilesClient(live, new OsmCache(db, new TestClock(), NullLogger<OsmCache>.Instance), config);

        Assert.That(await client.GetFilesAsync(CancellationToken.None), Has.Count.EqualTo(1));
        Assert.That(await client.GetFilesAsync(CancellationToken.None), Has.Count.EqualTo(1));
        Assert.That(handler.Count, Is.EqualTo(1));
        Assert.That((await client.GetFileAsync("42", CancellationToken.None))!.Content, Is.EqualTo(new byte[] { 1, 2, 3 }));
        handler.FilePresent = false;
        Assert.That(await client.GetFileAsync("42", CancellationToken.None), Is.Null);
        Assert.That(handler.Count, Is.EqualTo(4));
        Assert.That(await db.OsmCacheEntries.CountAsync(), Is.EqualTo(1));
    }

    [Test]
    public async Task CorruptEntryIsReloadedAndReplaced()
    {
        var options = new DbContextOptionsBuilder<ProgramXDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new ProgramXDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var clock = new TestClock();
        var cache = new OsmCache(db, clock, NullLogger<OsmCache>.Instance);
        await cache.GetOrLoadAsync("one", _ => Task.FromResult("old"), _ => true, CancellationToken.None);
        var entry = await db.OsmCacheEntries.SingleAsync();
        entry.Json = "{";
        await db.SaveChangesAsync();
        Assert.That(await cache.GetOrLoadAsync("one", _ => Task.FromResult("new"), _ => true, CancellationToken.None), Is.EqualTo("new"));
        Assert.That(await cache.GetOrLoadAsync("one", _ => throw new AssertionException("Unexpected reload."),
            (string _) => true, CancellationToken.None), Is.EqualTo("new"));
    }

    [Test]
    public async Task FlushEndpointIsAdministratorOnlyAndClearsEntries()
    {
        var authorization = (AuthorizeAttribute)Attribute.GetCustomAttribute(typeof(AdminOsmCacheController), typeof(AuthorizeAttribute))!;
        Assert.That(authorization.Roles, Is.EqualTo("admin"));
        var options = new DbContextOptionsBuilder<ProgramXDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new ProgramXDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var cache = new OsmCache(db, new TestClock(), NullLogger<OsmCache>.Instance);
        await cache.GetOrLoadAsync("one", _ => Task.FromResult("value"), _ => true, CancellationToken.None);
        var controller = new AdminOsmCacheController(cache)
        {
            ControllerContext = new ControllerContext { HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext() }
        };
        Assert.That(await controller.Flush(CancellationToken.None), Is.InstanceOf<NoContentResult>());
        Assert.That(await db.OsmCacheEntries.CountAsync(), Is.Zero);
    }

    [Test]
    public async Task SqlFlushPreventsInFlightFetchFromRepopulatingOldGeneration()
    {
        var source = Environment.GetEnvironmentVariable("OSM_TEST_SQL");
        if (string.IsNullOrWhiteSpace(source))
            Assert.Ignore("Set OSM_TEST_SQL to a SQL Server connection with permission to create a temporary database.");
        var connection = new SqlConnectionStringBuilder(source) { InitialCatalog = "ProgramXOsmCacheTest_" + Guid.NewGuid().ToString("N") };
        var options = new DbContextOptionsBuilder<ProgramXDbContext>()
            .UseSqlServer(connection.ConnectionString, sql => sql.EnableRetryOnFailure()).Options;
        await using var db = new ProgramXDbContext(options);
        await using var otherDb = new ProgramXDbContext(options);
        try
        {
            await db.Database.MigrateAsync();
            var clock = new TestClock();
            var cache = new OsmCache(db, clock, NullLogger<OsmCache>.Instance);
            var other = new OsmCache(otherDb, clock, NullLogger<OsmCache>.Instance);
            var pending = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            var request = cache.GetOrLoadAsync("one", _ => pending.Task, _ => true, CancellationToken.None);
            await other.FlushAsync(CancellationToken.None);
            pending.SetResult("old");
            Assert.That(await request, Is.EqualTo("old"));
            Assert.That(await otherDb.OsmCacheEntries.CountAsync(), Is.Zero);
            Assert.That(await other.GetOrLoadAsync("one", _ => Task.FromResult("new"), _ => true, CancellationToken.None), Is.EqualTo("new"));
            Assert.That(await otherDb.OsmCacheEntries.CountAsync(), Is.EqualTo(1));
            await otherDb.Database.ExecuteSqlRawAsync("DROP TABLE [OsmCacheEntries]; DROP TABLE [OsmCacheGenerations];");
            Assert.That(await other.GetOrLoadAsync("one", _ => Task.FromResult("live"), _ => true, CancellationToken.None), Is.EqualTo("live"));
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }

    [Test]
    public async Task SqlBatchReusesGenerationAndEntriesAcrossMisses()
    {
        var source = Environment.GetEnvironmentVariable("OSM_TEST_SQL");
        if (string.IsNullOrWhiteSpace(source))
            Assert.Ignore("Set OSM_TEST_SQL to a SQL Server connection with permission to create a temporary database.");
        var connection = new SqlConnectionStringBuilder(source) { InitialCatalog = "ProgramXOsmCacheTest_" + Guid.NewGuid().ToString("N") };
        var counter = new CacheReadCounter();
        var options = new DbContextOptionsBuilder<ProgramXDbContext>()
            .UseSqlServer(connection.ConnectionString, sql => sql.EnableRetryOnFailure()).AddInterceptors(counter).Options;
        await using var db = new ProgramXDbContext(options);
        try
        {
            await db.Database.MigrateAsync();
            var clock = new TestClock();
            var cache = new OsmCache(db, clock, NullLogger<OsmCache>.Instance);
            await cache.GetOrLoadAsync("stale", _ => Task.FromResult("old"), _ => true, CancellationToken.None);
            clock.Now = clock.Now.AddHours(2);
            await cache.GetOrLoadAsync("summary", _ => Task.FromResult("summary"), _ => true, CancellationToken.None);
            counter.Reset();

            using (cache.BeginReadScope())
            {
                Assert.That(await cache.GetOrLoadAsync("summary", _ => throw new AssertionException("Unexpected reload."),
                    (string _) => true, CancellationToken.None), Is.EqualTo("summary"));
                var snapshot = await cache.GetReadSnapshotAsync(["stale", "missing-one", "missing-two"], CancellationToken.None);
                Assert.That(counter.GenerationReads, Is.EqualTo(1));
                Assert.That(counter.EntryReads, Is.EqualTo(2));
                foreach (var key in new[] { "missing-one", "missing-two" })
                {
                    await Assert.ThrowsAsync<OsmTokenException>(async () =>
                        await cache.GetOrLoadAsync<string>(key, _ => throw new OsmTokenException(502),
                            _ => true, CancellationToken.None, snapshot));
                }
                Assert.That(await cache.GetOrLoadAsync<string>("stale",
                    _ => throw new OsmTokenException(503, transient: true), _ => true, CancellationToken.None, snapshot),
                    Is.EqualTo("old"));
                Assert.That(counter.GenerationReads, Is.EqualTo(1), "Cached entries must reuse the snapshot generation.");
                Assert.That(counter.EntryReads, Is.EqualTo(2), "Batch misses must not re-read individual entries.");
            }
            counter.Reset();
            await cache.GetOrLoadAsync("summary", _ => throw new AssertionException("Unexpected reload."),
                (string _) => true, CancellationToken.None);
            Assert.That(counter.GenerationReads, Is.EqualTo(1), "A new request must re-read the generation.");
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }

    private sealed class CacheReadCounter : DbCommandInterceptor
    {
        public int GenerationReads { get; private set; }
        public int EntryReads { get; private set; }

        public void Reset() => (GenerationReads, EntryReads) = (0, 0);

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("FROM [OsmCacheGenerations]", StringComparison.Ordinal)) GenerationReads++;
            if (command.CommandText.Contains("FROM [OsmCacheEntries]", StringComparison.Ordinal)) EntryReads++;
            return ValueTask.FromResult(result);
        }
    }

    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 26, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class UpcomingHandler : HttpMessageHandler
    {
        public int Count { get; private set; }
        public bool FailTerms { get; set; }
        public bool FailDescription { get; set; }
        public bool MissingStartTime { get; set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Count++;
            if (FailTerms && request.RequestUri!.AbsolutePath == "/api.php")
                return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.ServiceUnavailable));
            if (FailDescription && request.RequestUri!.AbsolutePath == "/ext/programme/" &&
                request.RequestUri.Query.Contains("action=getProgramme&", StringComparison.Ordinal))
                return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.ServiceUnavailable));
            var body = request.RequestUri!.AbsolutePath switch
            {
                "/api.php" => """{"123":[{"termid":"1","enddate":"2099-12-31"}]}""",
                "/ext/programme/" when request.RequestUri.Query.Contains("getProgrammeSummary", StringComparison.Ordinal) =>
                    MissingStartTime ? """{"items":[{"eveningid":"10","title":"Meeting","meetingdate":"2099-01-02","member":"private-member"}]}"""
                    : """{"items":[{"eveningid":"10","title":"Meeting","meetingdate":"2099-01-02","starttime":"18:00","endtime":"19:00","member":"private-member"}]}""",
                "/ext/programme/" => """{"items":[{"eveningid":"10","notesforparents":"[Camp] Bring a coat","member":"private-member"}]}""",
                "/ext/events/summary/" => """{"items":[]}""",
                _ => throw new AssertionException("Unexpected OSM request.")
            };
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json")
            });
        }
    }

    private sealed class FilesHandler : HttpMessageHandler
    {
        public int Count { get; private set; }
        public bool FilePresent { get; set; } = true;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Count++;
            if (request.RequestUri!.Query.Contains("action=get", StringComparison.Ordinal))
                return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new ByteArrayContent([1, 2, 3]) });
            var manifest = FilePresent
                ? """{"status":true,"data":{"manifest":{"/sample.txt":{"upload_id":42,"path":"/sample.txt","name":"sample.txt","bytes":3}}}}"""
                : """{"status":true,"data":{"manifest":[]}}""";
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent(manifest, System.Text.Encoding.UTF8, "application/json")
            });
        }
    }

    private sealed class EventExtraHandler : HttpMessageHandler
    {
        public List<string> Paths { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            Paths.Add(path);
            var body = path switch
            {
                "/v3/events/event/20/summary" => """{"status":true,"meta":{"event":{"eventid":"20","publicnotes":"[Camp]"}}}""",
                "/v3/events/event/20/basic_details" => """{"status":true,"data":{"extra":{"at_home":{"enabled":true}}}}""",
                "/v3/events/event/20/badges" => """{"status":true,"data":[{"badgeLongName":"Skills","picture":"/sites/onlinescoutmanager.co.uk/badge_images/img_1.png"}]}""",
                _ => throw new AssertionException("Unexpected OSM request.")
            };
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json")
            });
        }
    }
}
