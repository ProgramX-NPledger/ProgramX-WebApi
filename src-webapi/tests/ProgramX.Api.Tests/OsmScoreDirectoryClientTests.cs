using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using ProgramX.Api.Osm;
using ProgramX.Api.ScoutScores;

namespace ProgramX.Api.Tests;

[TestFixture]
public sealed class OsmScoreDirectoryClientTests
{
    private const string TermsJson = """
        {"54338":[
          {"termid":"100","name":"Earlier","startdate":"2026-01-01","enddate":"2026-04-30"},
          {"termid":"200","name":"Current","startdate":"2026-05-01","enddate":"2026-08-31"},
          {"termid":"300","name":"Later","startdate":"2026-09-01","enddate":"2026-12-31"}
        ]}
        """;
    private static readonly TimeProvider Clock = new TestClock(new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero));

    [Test]
    public async Task AttendanceUsesDatedRegisterAndRejectsMissingMeetings()
    {
        var tokens = Substitute.For<IOsmTokenClient>();
        tokens.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("synthetic-token");
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Osm:SectionId"] = "54338" }).Build();
        const string register = """
            {"meetings":{"2026-06-01":"Meeting"},"items":[
              {"scoutid":1,"firstname":"One","lastname":"Scout","patrolid":1,"patrol":"Foxes","startdate":"2026-01-01","enddate":null,"2026-06-01":"Yes"},
              {"scoutid":2,"firstname":"Two","lastname":"Scout","patrolid":1,"patrol":"Foxes","startdate":"2026-01-01","enddate":null,"2026-06-01":"No"},
              {"scoutid":3,"firstname":"Three","lastname":"Scout","patrolid":1,"patrol":"Foxes","startdate":"2026-01-01","enddate":null},
              {"scoutid":6,"firstname":"Absent","lastname":"Scout","patrolid":1,"patrol":"Foxes","startdate":"2026-01-01","enddate":null,"2026-06-01":"Absent"},
              {"scoutid":4,"firstname":"Late","lastname":"Scout","patrolid":1,"patrol":"Foxes","startdate":"2026-06-02","enddate":null},
              {"scoutid":5,"firstname":"Leader","patrolid":-2}
            ]}
            """;
        using var http = new HttpClient(new JsonHandler(register));
        var client = new OsmScoreDirectoryClient(http, tokens, configuration, Clock, NullLogger<OsmScoreDirectoryClient>.Instance);
        var term = new OsmScoreTerm("200", "Term", new DateOnly(2026, 5, 1), new DateOnly(2026, 8, 31));
        var result = await client.GetAttendanceAsync(term, new DateOnly(2026, 6, 1), CancellationToken.None);
        Assert.That(result.Select(row => (row.Member.Id, row.Present)),
            Is.EqualTo(new (string, bool?)[] { ("1", true), ("2", null), ("3", false), ("6", null) }));
        Assert.That(result.Select(row => row.Mark), Is.EqualTo(new[] { "Yes", "No", null, "Absent" }));
        await Assert.ThrowsAsync<ScoutScoreValidationException>(() => client.GetAttendanceAsync(term, new DateOnly(2026, 6, 2), CancellationToken.None));
    }

    [Test]
    public async Task MemberPermissionFailureIsPreservedAsAnAuthorizationFailure()
    {
        var tokens = Substitute.For<IOsmTokenClient>();
        tokens.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("synthetic-token");
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Osm:SectionId"] = "54338" }).Build();
        using var httpClient = new HttpClient(new TermsHandler(TermsJson, new ForbiddenHandler()));
        var client = new OsmScoreDirectoryClient(
            httpClient, tokens, configuration, Clock, NullLogger<OsmScoreDirectoryClient>.Instance);

        var exception = await Assert.ThrowsAsync<OsmTokenException>(
            () => client.GetMembersAsync(CancellationToken.None));

        Assert.That(exception!.StatusCode, Is.EqualTo(StatusCodes.Status403Forbidden));
    }

    [Test]
    public async Task UnexpectedMemberResponseIsIdentifiedWithoutLoggingMemberData()
    {
        var tokens = Substitute.For<IOsmTokenClient>();
        tokens.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("synthetic-token");
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Osm:SectionId"] = "54338" }).Build();
        using var httpClient = new HttpClient(new TermsHandler(TermsJson, new JsonHandler("{}")));
        var client = new OsmScoreDirectoryClient(
            httpClient, tokens, configuration, Clock, NullLogger<OsmScoreDirectoryClient>.Instance);

        var exception = await Assert.ThrowsAsync<OsmTokenException>(
            () => client.GetMembersAsync(CancellationToken.None));

        Assert.That(exception!.FailureReason, Is.EqualTo("invalid_member_list"));
    }

    [Test]
    public async Task UpstreamHttpStatusIsPreservedAsASafeFailureReason()
    {
        var tokens = Substitute.For<IOsmTokenClient>();
        tokens.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("synthetic-token");
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Osm:SectionId"] = "54338" }).Build();
        using var httpClient = new HttpClient(new TermsHandler(TermsJson, new StatusHandler(HttpStatusCode.NotFound)));
        var client = new OsmScoreDirectoryClient(
            httpClient, tokens, configuration, Clock, NullLogger<OsmScoreDirectoryClient>.Instance);

        var exception = await Assert.ThrowsAsync<OsmTokenException>(
            () => client.GetMembersAsync(CancellationToken.None));

        Assert.That(exception!.FailureReason, Is.EqualTo("upstream_http_404"));
    }

    [TestCase(2026, 6, 1, "200")]
    [TestCase(2027, 1, 1, "300")]
    public async Task MemberLookupUsesCurrentTermOrLatestWhenNoneIsCurrent(int year, int month, int day, string expectedTerm)
    {
        var tokens = Substitute.For<IOsmTokenClient>();
        tokens.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("synthetic-token");
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Osm:SectionId"] = "54338" }).Build();
        var handler = new MemberRequestHandler();
        using var httpClient = new HttpClient(new TermsHandler(TermsJson, handler));
        var clock = new TestClock(new DateTimeOffset(year, month, day, 0, 0, 0, TimeSpan.Zero));
        var client = new OsmScoreDirectoryClient(
            httpClient, tokens, configuration, clock, NullLogger<OsmScoreDirectoryClient>.Instance);

        var members = await client.GetMembersAsync(CancellationToken.None);

        Assert.That(handler.Method, Is.EqualTo(HttpMethod.Get));
        Assert.That(handler.Path, Is.EqualTo("/ext/members/contact/"));
        Assert.That(handler.Query!["action"].ToString(), Is.EqualTo("getListOfMembers"));
        Assert.That(handler.Query["sectionid"].ToString(), Is.EqualTo("54338"));
        Assert.That(handler.Query["termid"].ToString(), Is.EqualTo(expectedTerm));
        Assert.That(members, Has.Count.EqualTo(1));
        Assert.That(members[0].Id, Is.EqualTo("3100001"));
    }

    [Test]
    public async Task MemberLookupFailsExplicitlyWhenNoTermsAreAvailable()
    {
        var tokens = Substitute.For<IOsmTokenClient>();
        tokens.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("synthetic-token");
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Osm:SectionId"] = "54338" }).Build();
        var handler = new MemberRequestHandler();
        using var httpClient = new HttpClient(new TermsHandler("""{"54338":[]}""", handler));
        var client = new OsmScoreDirectoryClient(
            httpClient, tokens, configuration, Clock, NullLogger<OsmScoreDirectoryClient>.Instance);

        var exception = await Assert.ThrowsAsync<OsmTokenException>(
            () => client.GetMembersAsync(CancellationToken.None));

        Assert.That(exception!.FailureReason, Is.EqualTo("no_osm_terms"));
        Assert.That(handler.Method, Is.Null);
    }

    [TestCase("Wolves APL", "Wolves")]
    [TestCase("Wolves PL ", "Wolves")]
    [TestCase("WolvesAPL", "Wolves")]
    [TestCase("Wolves", "Wolves")]
    [TestCase("Wolves apl", "Wolves apl")]
    public async Task MemberLookupRemovesPatrolLeaderSuffixes(string patrol, string expected)
    {
        var tokens = Substitute.For<IOsmTokenClient>();
        tokens.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("synthetic-token");
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Osm:SectionId"] = "54338" }).Build();
        var json = System.Text.Json.JsonSerializer.Serialize(new
        {
            items = new[]
            {
                new { scoutid = 3100001, firstname = "Alex", lastname = "Scout", patrolid = 12001, patrol, active = true }
            }
        });
        using var httpClient = new HttpClient(new TermsHandler(TermsJson, new JsonHandler(json)));
        var client = new OsmScoreDirectoryClient(
            httpClient, tokens, configuration, Clock, NullLogger<OsmScoreDirectoryClient>.Instance);

        var members = await client.GetMembersAsync(CancellationToken.None);

        Assert.That(members.Single().PatrolName, Is.EqualTo(expected));
        Assert.That(members.Single().PatrolId, Is.EqualTo("12001"));
    }

    [Test]
    public async Task MemberLookupRejectsPatrolNameContainingOnlyLeaderSuffix()
    {
        var tokens = Substitute.For<IOsmTokenClient>();
        tokens.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("synthetic-token");
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Osm:SectionId"] = "54338" }).Build();
        using var httpClient = new HttpClient(new TermsHandler(TermsJson, new JsonHandler(
            """{"items":[{"scoutid":3100001,"firstname":"Alex","patrolid":12001,"patrol":"PL","active":true}]}""")));
        var client = new OsmScoreDirectoryClient(
            httpClient, tokens, configuration, Clock, NullLogger<OsmScoreDirectoryClient>.Instance);

        var exception = await Assert.ThrowsAsync<OsmTokenException>(
            () => client.GetMembersAsync(CancellationToken.None));

        Assert.That(exception!.FailureReason, Is.EqualTo("invalid_member_patrol"));
    }

    [Test]
    public async Task MemberLookupAcceptsBlankOptionalFieldsAndIgnoresInactiveRecords()
    {
        var tokens = Substitute.For<IOsmTokenClient>();
        tokens.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("synthetic-token");
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Osm:SectionId"] = "54338" }).Build();
        using var httpClient = new HttpClient(new TermsHandler(TermsJson, new JsonHandler(
            """{"items":[{"scoutid":3100001,"firstname":"Alex","lastname":"","full_name":"","patrolid":12001,"patrol":"Blue","enddate":"","active":true},{"active":false,"firstname":{}}]}""")));
        var client = new OsmScoreDirectoryClient(
            httpClient, tokens, configuration, Clock, NullLogger<OsmScoreDirectoryClient>.Instance);

        var members = await client.GetMembersAsync(CancellationToken.None);

        Assert.That(members.Single().Name, Is.EqualTo("Alex"));
    }

    [Test]
    public async Task MemberLookupRecognizesOsmAccessDenialInSuccessfulHttpResponse()
    {
        var tokens = Substitute.For<IOsmTokenClient>();
        tokens.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("synthetic-token");
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Osm:SectionId"] = "54338" }).Build();
        using var httpClient = new HttpClient(new TermsHandler(TermsJson, new JsonHandler(
            """{"status":false,"error":{"message":"sensitive upstream message","code":"access-error-3"},"data":[]}""")));
        var client = new OsmScoreDirectoryClient(
            httpClient, tokens, configuration, Clock, NullLogger<OsmScoreDirectoryClient>.Instance);

        var exception = await Assert.ThrowsAsync<OsmTokenException>(
            () => client.GetMembersAsync(CancellationToken.None));

        Assert.That(exception!.StatusCode, Is.EqualTo(StatusCodes.Status403Forbidden));
        Assert.That(exception.FailureReason, Is.EqualTo("osm_member_access_denied"));
        Assert.That(exception.Message, Does.Not.Contain("sensitive upstream message"));
    }

    [TestCase("""{"status":false,"error":{"code":"unknown-error"}}""", "osm_member_request_rejected")]
    [TestCase("""{"items":[null]}""", "invalid_member_entry")]
    [TestCase("""{"items":[{"active":"unknown"}]}""", "invalid_member_active")]
    [TestCase("""{"items":[{"active":true,"patrolid":12001,"patrol":"Blue","scoutid":"secret"}]}""", "invalid_member_id")]
    [TestCase("""{"items":[{"active":true,"patrolid":12001,"patrol":"Blue","scoutid":1,"firstname":{}}]}""", "invalid_member_field_firstname")]
    public async Task MemberLookupReportsSafeFailureCategoryForMalformedResponses(string json, string expectedReason)
    {
        var tokens = Substitute.For<IOsmTokenClient>();
        tokens.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("synthetic-token");
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Osm:SectionId"] = "54338" }).Build();
        using var httpClient = new HttpClient(new TermsHandler(TermsJson, new JsonHandler(json)));
        var client = new OsmScoreDirectoryClient(
            httpClient, tokens, configuration, Clock, NullLogger<OsmScoreDirectoryClient>.Instance);

        var exception = await Assert.ThrowsAsync<OsmTokenException>(
            () => client.GetMembersAsync(CancellationToken.None));

        Assert.That(exception!.FailureReason, Is.EqualTo(expectedReason));
        Assert.That(exception.FailureReason, Does.Not.Contain("secret"));
    }

    private sealed class ForbiddenHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.Forbidden));
    }

    private sealed class StatusHandler(HttpStatusCode statusCode) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(new HttpResponseMessage(statusCode));
        }
    }

    private sealed class JsonHandler(string json) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json")
            });
    }

    private sealed class TermsHandler(string termsJson, HttpMessageHandler inner) : DelegatingHandler(inner)
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            request.RequestUri!.AbsolutePath == "/api.php"
                ? Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(termsJson, System.Text.Encoding.UTF8, "application/json")
                })
                : base.SendAsync(request, cancellationToken);
    }

    private sealed class MemberRequestHandler : HttpMessageHandler
    {
        public HttpMethod? Method { get; private set; }
        public string? Path { get; private set; }
        public Dictionary<string, Microsoft.Extensions.Primitives.StringValues>? Query { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Method = request.Method;
            Path = request.RequestUri!.AbsolutePath;
            Query = QueryHelpers.ParseQuery(request.RequestUri.Query);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """{"items":[{"scoutid":3100001,"firstname":"Alex","lastname":"Scout","patrolid":12001,"patrol":"Blue","active":true}]}""",
                    System.Text.Encoding.UTF8,
                    "application/json")
            });
        }
    }

    private sealed class TestClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
