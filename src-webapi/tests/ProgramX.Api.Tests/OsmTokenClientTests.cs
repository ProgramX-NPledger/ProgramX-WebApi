using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.ApplicationInsights.Channel;
using Microsoft.ApplicationInsights.DataContracts;
using Microsoft.ApplicationInsights.Extensibility;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using ProgramX.Api.Controllers;
using ProgramX.Api.Osm;
using ProgramX.Api.Scouts;
using ProgramX.Contract;
using ProgramX.Data;
using ProgramX.Model;

namespace ProgramX.Api.Tests;

[TestFixture]
public sealed class OsmTokenClientTests
{
    [Test]
    public void UsesDefaultOrConfiguredAuthorizationScopes()
    {
        var values = new Dictionary<string, string?>();
        var config = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        var endpoint = new OsmTokenEndpoint(new HttpClient(new StubHandler((_, _) => throw new AssertionException("Unexpected HTTP request"))),
            config, new RecordingLogger<OsmTokenEndpoint>());
        Assert.That(endpoint.TryGetAuthorizationScopes(out var scopes), Is.True);
        Assert.That(scopes, Is.EqualTo("section:event:read section:programme:read section:member:read section:badge:read section:attendance:read"));

        config["Osm:Scopes"] = "section:event:read section:administration:read";
        Assert.That(endpoint.TryGetAuthorizationScopes(out scopes), Is.True);
        Assert.That(scopes, Is.EqualTo("section:event:read section:administration:read"));
    }

    [TestCase("")]
    [TestCase("section:event:read  section:member:read")]
    [TestCase("section:event:read\nsection:member:read")]
    [TestCase("section:event:read\"")]
    public void RejectsInvalidAuthorizationScopes(string configured)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Osm:Scopes"] = configured }).Build();
        var logger = new RecordingLogger<OsmTokenEndpoint>();
        var endpoint = new OsmTokenEndpoint(new HttpClient(new StubHandler((_, _) => throw new AssertionException("Unexpected HTTP request"))),
            config, logger);
        Assert.That(endpoint.TryGetAuthorizationScopes(out _), Is.False);
        Assert.That(logger.Messages, Does.Contain("OSM scopes configuration is invalid."));
    }

    [Test]
    public async Task ExchangesAuthorizationCodeUsingFormWithoutLoggingSecrets()
    {
        var handler = new StubHandler((_, _) => Json("""{"access_token":"synthetic-token","refresh_token":"synthetic-refresh","token_type":"Bearer","expires_in":3600,"scope":"section:event:read section:member:read"}"""));
        var logger = new RecordingLogger<OsmTokenEndpoint>();
        var endpoint = Endpoint(handler, logger);
        var token = await endpoint.ExchangeAsync("authorization_code", "synthetic-code", CancellationToken.None);
        Assert.That(token.AccessToken, Is.EqualTo("synthetic-token"));
        Assert.That(token.GrantedScopes, Is.EqualTo("section:event:read section:member:read"));
        Assert.That(handler.Body, Does.Contain("grant_type=authorization_code").And.Contain("client_id=client%3Aid")
            .And.Contain("client_secret=secret%2Bvalue").And.Contain("code=synthetic-code")
            .And.Contain("redirect_uri=https%3A%2F%2Fexample.test%2Fapi%2Fadmin%2Fosm%2Fcallback"));
        Assert.That(handler.Authorization, Is.Null);
        Assert.That(string.Join(" ", logger.Messages), Does.Not.Contain("synthetic-token").And.Not.Contain("secret").And.Not.Contain("synthetic-code"));
    }

    [Test]
    public async Task RefreshesExpiredTokenAndPreservesUnrotatedRefreshToken()
    {
        var handler = new StubHandler((_, _) => Json("""{"access_token":"new-token","token_type":"bearer","expires_in":3600}"""));
        var store = new MemoryStore { Tokens = new OsmTokens("old-token", "old-refresh", DateTimeOffset.UtcNow.AddSeconds(-1), "section:event:read") };
        var client = new OsmTokenClient(store, Endpoint(handler));
        Assert.That(await client.GetAccessTokenAsync(CancellationToken.None), Is.EqualTo("new-token"));
        Assert.That(store.Tokens!.RefreshToken, Is.EqualTo("old-refresh"));
        Assert.That(store.Tokens.GrantedScopes, Is.EqualTo("section:event:read"));
        Assert.That(handler.Body, Does.Contain("grant_type=refresh_token").And.Contain("refresh_token=old-refresh"));
    }

    [Test]
    public async Task RefreshUsesScopesReportedByOsmAndLegacyTokensRemainReadable()
    {
        var old = System.Text.Json.JsonSerializer.Deserialize<OsmTokens>(
            """{"AccessToken":"old","RefreshToken":"refresh","ExpiresAt":"2020-01-01T00:00:00+00:00"}""")!;
        Assert.That(old.GrantedScopes, Is.Null);
        var store = new MemoryStore { Tokens = old };
        var handler = new StubHandler((_, _) => Json("""{"access_token":"new","token_type":"Bearer","expires_in":3600,"scope":"section:member:read"}"""));
        var client = new OsmTokenClient(store, Endpoint(handler));

        await client.GetAccessTokenAsync(CancellationToken.None);
        Assert.That(store.Tokens!.GrantedScopes, Is.EqualTo("section:member:read"));
    }

    [Test]
    public async Task MissingAuthorizationDoesNotRequestToken()
    {
        var handler = new StubHandler((_, _) => throw new AssertionException("Unexpected HTTP request"));
        var client = new OsmTokenClient(new MemoryStore(), Endpoint(handler));
        var error = await Assert.ThrowsAsync<OsmTokenException>(async () => await client.GetAccessTokenAsync(CancellationToken.None));
        Assert.That(error!.StatusCode, Is.EqualTo(503));
        Assert.That(handler.Count, Is.Zero);
    }

    [TestCase(HttpStatusCode.Unauthorized, "{}", 502)]
    [TestCase(HttpStatusCode.OK, "not json", 502)]
    [TestCase(HttpStatusCode.OK, """{"access_token":"token","token_type":"unexpected","expires_in":3600}""", 502)]
    [TestCase(HttpStatusCode.OK, """{"access_token":"token","token_type":"Bearer","expires_in":3600,"scope":"bad scope\nvalue"}""", 502)]
    [TestCase(HttpStatusCode.TooManyRequests, "{}", 429)]
    public async Task TokenErrorsFailClosed(HttpStatusCode status, string body, int expected)
    {
        var handler = new StubHandler((_, _) =>
        {
            var response = new HttpResponseMessage(status) { Content = new StringContent(body) };
            if (status == HttpStatusCode.TooManyRequests)
                response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(30));
            return response;
        });
        var error = await Assert.ThrowsAsync<OsmTokenException>(async () =>
            await Endpoint(handler).ExchangeAsync("authorization_code", "code", CancellationToken.None));
        Assert.That(error!.StatusCode, Is.EqualTo(expected));
        Assert.That(error.RetryAfter, Is.EqualTo(status == HttpStatusCode.TooManyRequests ? "30" : null));
        Assert.That(error.Transient, Is.EqualTo(status == HttpStatusCode.TooManyRequests));
    }

    [Test]
    public async Task CallbackRequiresMatchingCookieAndConsumesStateOnce()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<ProgramXDbContext>(o => o.UseInMemoryDatabase(Guid.NewGuid().ToString()));
        services.AddIdentityCore<Account>().AddRoles<IdentityRole<Guid>>().AddEntityFrameworkStores<ProgramXDbContext>();
        await using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ProgramXDbContext>();
        await db.Database.EnsureCreatedAsync();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<Account>>();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        var admin = new Account { Id = Guid.NewGuid(), UserName = "admin", Status = ProgramXConstants.ActiveStatus };
        Assert.That((await users.CreateAsync(admin)).Succeeded, Is.True);
        Assert.That((await roles.CreateAsync(new IdentityRole<Guid>(ProgramXConstants.AdminRole))).Succeeded, Is.True);
        Assert.That((await users.AddToRoleAsync(admin, ProgramXConstants.AdminRole)).Succeeded, Is.True);
        var state = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        db.OsmAuthorizationStates.Add(new OsmAuthorizationState
        {
            StateHash = Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(state))),
            AccountId = admin.Id,
            ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(5)
        });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var store = new MemoryStore();
        var handler = new StubHandler((_, _) => Json("""{"access_token":"token","refresh_token":"refresh","token_type":"Bearer","expires_in":3600}"""));
        var controller = new AdminOsmController(db, users, Config(), Endpoint(handler), store,
            Substitute.For<IOsmTokenClient>(), new OsmCache(db, TimeProvider.System,
                Microsoft.Extensions.Logging.Abstractions.NullLogger<OsmCache>.Instance), new RecordingLogger<AdminOsmController>());
        controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };
        Assert.That(await controller.Callback(state, "code", CancellationToken.None), Is.TypeOf<BadRequestResult>());
        controller.HttpContext.Request.Headers.Cookie = $"__Secure-ProgramXOsm={state}";
        Assert.That(await controller.Callback(state, "code", CancellationToken.None), Is.TypeOf<ContentResult>());
        Assert.That(store.Tokens!.AccessToken, Is.EqualTo("token"));
        Assert.That(await controller.Callback(state, "code", CancellationToken.None), Is.TypeOf<BadRequestResult>());
        Assert.That(handler.Count, Is.EqualTo(1));
        var authorization = (AuthorizeAttribute)Attribute.GetCustomAttribute(
            typeof(AdminOsmController).GetMethod(nameof(AdminOsmController.AuthorizeOsm))!, typeof(AuthorizeAttribute))!;
        Assert.That(authorization.Roles, Is.EqualTo(ProgramXConstants.AdminRole));
    }

    [Test]
    public async Task UpcomingMergesFutureTermsAscendingWithTimesAndHelperStatus()
    {
        var handler = new StubHandler((request, _) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path == "/api.php")
                return Json("""{"54338":[{"termid":"1","enddate":"2099-06-30"},{"termid":"2","enddate":"2000-01-01"},{"termid":"3","enddate":"2099-12-31"}]}""");
            if (path == "/v3/events/event/20/badges")
            {
                Assert.That(request.Headers.Authorization!.ToString(), Is.EqualTo("Bearer token"));
                return Json("""{"status":true,"data":[{"badgeLongName":"Orienteer","picture":"sites/onlinescoutmanager.co.uk/badge_images/img_1.png","data":"PRIVATE_DETAIL"}]}""");
            }
            if (path == "/v3/events/event/30/badges")
                return Json("""{"status":true,"data":[]}""");
            if (path == "/v3/events/event/20/summary")
                return Json("""{"status":true,"meta":{"event":{"eventid":20,"publicnotes":"[Event tag] Event details","private":"private"}}}""");
            if (path == "/v3/events/event/30/summary")
                return Json("""{"status":true,"meta":{"event":{"eventid":30,"publicnotes":"Later event"}}}""");
            var query = QueryHelpers.ParseQuery(request.RequestUri.Query);
            var term = query["termid"].ToString();
            if (path == "/ext/programme/")
            {
                if (query["action"] == "getProgramme")
                    return term == "1"
                        ? Json("""{"items":[{"eveningid":"10","starttime":"18:30:00","endtime":"20:00:00","notesforparents":"[Meeting tag] Meeting details","help":[{"scout":"private"}]}]}""")
                        : Json("""{"items":[{"eveningid":"11","starttime":null,"endtime":null}]}""");
                Assert.That(query["verbose"].ToString(), Is.EqualTo("1"));
                return term == "1"
                    ? Json("""{"items":[{"eveningid":"10","title":"Meeting","meetingdate":"2099-06-02","parentsrequired":"2","parentsattendingcount":"1","leaders":"private","badges":[{"name":"Teamwork","img":"sites/onlinescoutmanager.co.uk/badge_images/img_16449625.png"},{"name":"Membership","img":"https://oymcdn.co.uk/sites/onlinescoutmanager.co.uk/badge_images/img_228929.png"}]}]}""")
                    : Json("""{"items":[{"eveningid":"11","title":"Later meeting","meetingdate":"2099-09-10","badges":[]}]}""");
            }
            return term == "1"
                ? Json("""{"items":[{"eventid":"20","name":"Event","startdate_g":"2099-06-01","enddate":"04/06/2099","starttime":"11:00:00","endtime":"14:00:00","rota_required":2,"rota_accepted":2,"location":"private"}]}""")
                : Json("""{"items":[{"eventid":"30","name":"Later event","startdate_g":"2099-09-11","enddate_g":"2099-09-11","rota_required":null,"rota_accepted":0}]}""");
        });
        var token = Substitute.For<IOsmTokenClient>();
        token.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("token");
        var client = new OsmUpcomingClient(new HttpClient(handler), token, Config(), new RecordingLogger<OsmUpcomingClient>());
        var result = await client.GetUpcomingAsync(CancellationToken.None);
        Assert.That(result.Select(x => x.Title), Is.EqualTo(new[] { "Event", "Meeting", "Later meeting", "Later event" }));
        Assert.That(result[1].StartTime, Is.EqualTo("18:30"));
        Assert.That(result[1].EndTime, Is.EqualTo("20:00"));
        Assert.That(result[1].NeedsHelpers, Is.True);
        Assert.That(result[1].HelpersRequired, Is.EqualTo(2));
        Assert.That(result[0].StartTime, Is.EqualTo("11:00"));
        Assert.That(result[0].NeedsHelpers, Is.False);
        Assert.That(result[0].HelpersRequired, Is.EqualTo(2));
        Assert.That(result[0].DurationDays, Is.EqualTo(4));
        Assert.That(result[1].DurationDays, Is.Null);
        Assert.That(result[3].DurationDays, Is.EqualTo(1));
        Assert.That(result[3].NeedsHelpers, Is.Null);
        Assert.That(result[3].HelpersRequired, Is.Null);
        Assert.That(result[2].StartTime, Is.Null);
        Assert.That(result[1].Badges, Is.EqualTo(new[]
        {
            new UpcomingScoutsBadge("Teamwork", "https://oymcdn.co.uk/sites/onlinescoutmanager.co.uk/badge_images/img_16449625.png"),
            new UpcomingScoutsBadge("Membership", "https://oymcdn.co.uk/sites/onlinescoutmanager.co.uk/badge_images/img_228929.png")
        }));
        Assert.That(result[2].Badges, Is.Empty);
        Assert.That(result[0].Badges, Is.EqualTo(new[] { new UpcomingScoutsBadge("Orienteer", "https://oymcdn.co.uk/sites/onlinescoutmanager.co.uk/badge_images/img_1.png") }));
        Assert.That(result[3].Badges, Is.Empty);
        Assert.That(handler.Count, Is.EqualTo(13));
        Assert.That(result[0].Description, Is.EqualTo("[Event tag] Event details"));
        Assert.That(result[1].Description, Is.EqualTo("[Meeting tag] Meeting details"));
        Assert.That(System.Text.Json.JsonSerializer.Serialize(result), Does.Not.Contain("private"));
        Assert.That(System.Text.Json.JsonSerializer.Serialize(result), Does.Not.Contain("PRIVATE_DETAIL"));
    }

    [Test]
    public async Task UpcomingSkipsInvalidBadgesAndKeepsActivity()
    {
        var handler = new StubHandler((request, _) => request.RequestUri!.AbsolutePath switch
        {
            "/api.php" => Json("""{"54338":[{"termid":"1","enddate":"2099-12-31"}]}"""),
            "/ext/programme/" when QueryHelpers.ParseQuery(request.RequestUri.Query)["action"] == "getProgrammeSummary" =>
                Json("""{"items":[{"eveningid":"10","title":"Meeting","meetingdate":"2099-06-02","starttime":"18:00","badges":[{"name":"Valid","img":"sites/onlinescoutmanager.co.uk/badge_images/img_1.png"},{"name":"External","img":"https://evil.example/sites/onlinescoutmanager.co.uk/badge_images/img_2.png"},{"name":"Traversal","img":"sites/onlinescoutmanager.co.uk/badge_images/../other.png"},{"name":"Missing image"}]},{"eveningid":"11","title":"No badges","meetingdate":"2099-06-03","starttime":"18:00"},{"eveningid":"12","title":"Bad list","meetingdate":"2099-06-04","starttime":"18:00","badges":{}}]}"""),
            _ => Json("""{"items":[]}""")
        });
        var token = Substitute.For<IOsmTokenClient>();
        token.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("token");
        var logger = new RecordingLogger<OsmUpcomingClient>();
        var client = new OsmUpcomingClient(new HttpClient(handler), token, Config(), logger);

        var result = await client.GetUpcomingAsync(CancellationToken.None);
        Assert.That(result, Has.Count.EqualTo(3));
        Assert.That(result[0].Badges, Is.EqualTo(new[]
        {
            new UpcomingScoutsBadge("Valid", "https://oymcdn.co.uk/sites/onlinescoutmanager.co.uk/badge_images/img_1.png")
        }));
        Assert.That(result[1].Badges, Is.Null);
        Assert.That(result[2].Badges, Is.Null);
        Assert.That(logger.Messages.Count(message => message.StartsWith("OSM meeting badge", StringComparison.Ordinal)), Is.EqualTo(4));
    }

    [Test]
    public async Task EventBadgesRejectUnsafeEntriesAndDoNotPublishOtherFields()
    {
        var logger = new RecordingLogger<OsmUpcomingClient>();
        var handler = new StubHandler((request, _) => request.RequestUri!.AbsolutePath switch
        {
            "/api.php" => Json("""{"54338":[{"termid":"1","enddate":"2099-12-31"}]}"""),
            "/ext/programme/" => Json("""{"items":[]}"""),
            "/ext/events/summary/" => Json("""{"items":[{"eventid":"20","name":"Event","startdate_g":"2099-06-01"}]}"""),
            "/v3/events/event/20/badges" => Json("""
                {"status":true,"data":[
                  {"badgeLongName":"Valid","picture":"sites/onlinescoutmanager.co.uk/badge_images/img_1.png","data":"PRIVATE_DETAIL"},
                  {"badgeLongName":"Valid","picture":"sites/onlinescoutmanager.co.uk/badge_images/img_1.png"},
                  {"badgeLongName":"External","picture":"https://evil.example/sites/onlinescoutmanager.co.uk/badge_images/img_2.png"},
                  {"badgeLongName":"Traversal","picture":"sites/onlinescoutmanager.co.uk/badge_images/../other.png"},
                  {"badgeLongName":"Missing image"}
                ]}
                """),
            "/v3/events/event/20/summary" => Json("""{"status":true,"meta":{"event":{"eventid":20,"publicnotes":"[Tag] Public","other":"PRIVATE_DETAIL"}}}"""),
            _ => throw new AssertionException("Unexpected request")
        });
        var token = Substitute.For<IOsmTokenClient>();
        token.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("token");
        var client = new OsmUpcomingClient(new HttpClient(handler), token, Config(), logger);
        var result = await client.GetUpcomingAsync(CancellationToken.None);
        Assert.That(result.Single().Badges, Is.EqualTo(new[]
        {
            new UpcomingScoutsBadge("Valid", "https://oymcdn.co.uk/sites/onlinescoutmanager.co.uk/badge_images/img_1.png")
        }));
        Assert.That(System.Text.Json.JsonSerializer.Serialize(result), Does.Not.Contain("PRIVATE_DETAIL"));
        Assert.That(string.Join(" ", logger.Messages), Does.Not.Contain("PRIVATE_DETAIL"));
        Assert.That(logger.Messages.Count(message => message.StartsWith("OSM event badge", StringComparison.Ordinal)), Is.EqualTo(3));
    }

    [Test]
    public async Task UnavailableEventBadgesDoNotHideActivitiesAndRateLimitsStopFurtherBatches()
    {
        var badgeRequests = 0;
        var handler = new StubHandler((request, _) => request.RequestUri!.AbsolutePath switch
        {
            "/api.php" => Json("""{"54338":[{"termid":"1","enddate":"2099-12-31"}]}"""),
            "/ext/programme/" => Json("""{"items":[]}"""),
            "/ext/events/summary/" => Json("""{"items":[{"eventid":"20","name":"One","startdate_g":"2099-06-01"},{"eventid":"21","name":"Two","startdate_g":"2099-06-02"},{"eventid":"22","name":"Three","startdate_g":"2099-06-03"},{"eventid":"23","name":"Four","startdate_g":"2099-06-04"}]}"""),
            _ => RateLimited()
        });
        HttpResponseMessage RateLimited()
        {
            Interlocked.Increment(ref badgeRequests);
            return new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        }
        var token = Substitute.For<IOsmTokenClient>();
        token.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("token");
        var logger = new RecordingLogger<OsmUpcomingClient>();
        var client = new OsmUpcomingClient(new HttpClient(handler), token, Config(), logger);
        var result = await client.GetUpcomingAsync(CancellationToken.None);
        Assert.That(result, Has.Count.EqualTo(4));
        Assert.That(result.All(item => item.Badges is null), Is.True);
        Assert.That(result.All(item => item.DescriptionUnavailable), Is.True);
        Assert.That(badgeRequests, Is.EqualTo(3));
        Assert.That(logger.Messages.Any(message => message.Contains("event badges are unavailable", StringComparison.Ordinal)), Is.True);
        Assert.That(await client.FindUpcomingAsync("event", "20", CancellationToken.None), Is.Not.Null);
        Assert.That(badgeRequests, Is.EqualTo(3));
    }

    [TestCase("""{"status":false,"data":[]}""")]
    [TestCase("""{"status":true,"data":{}}""")]
    public async Task DetailRemainsAvailableWhenEventBadgesAreInvalid(string badges)
    {
        var logger = new RecordingLogger<OsmUpcomingClient>();
        var handler = new StubHandler((request, _) => request.RequestUri!.AbsolutePath switch
        {
            "/api.php" => Json("""{"54338":[{"termid":"1","enddate":"2099-12-31"}]}"""),
            "/ext/programme/" => Json("""{"items":[]}"""),
            "/ext/events/summary/" => Json("""{"items":[{"eventid":"20","name":"Event","startdate_g":"2099-06-01"}]}"""),
            "/v3/events/event/20/summary" => Json("""{"status":true,"meta":{"event":{"eventid":20,"publicnotes":"Notes","kit_list_collection_id":0}}}"""),
            "/v3/events/event/20/badges" => Json(badges),
            _ => throw new AssertionException("Unexpected request")
        });
        var token = Substitute.For<IOsmTokenClient>();
        token.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("token");
        var client = new OsmUpcomingClient(new HttpClient(handler), token, Config(), logger);
        var detail = await client.GetDetailAsync("event", "20", CancellationToken.None);
        Assert.That(detail!.Description, Is.EqualTo("Notes"));
        Assert.That(detail.Activity.Badges, Is.Null);
        Assert.That(logger.Messages.Any(message => message.StartsWith("OSM event badge", StringComparison.Ordinal)), Is.True);
    }

    [Test]
    public async Task UpcomingCalculatesCalendarDurationAndPreservesMissingEndDates()
    {
        var handler = new StubHandler((request, _) => request.RequestUri!.AbsolutePath switch
        {
            "/api.php" => Json("""{"54338":[{"termid":"1","enddate":"2100-12-31"}]}"""),
            "/ext/events/summary/" => Json("""{"items":[{"eventid":"1","name":"Across months","startdate_g":"2100-02-27","enddate":"02/03/2100"},{"eventid":"2","name":"Unknown end","startdate_g":"2100-03-05"},{"eventid":"3","name":"Empty end","startdate_g":"2100-03-06","enddate":""}]}"""),
            _ => Json("""{"items":[]}""")
        });
        var token = Substitute.For<IOsmTokenClient>();
        token.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("token");
        var client = new OsmUpcomingClient(new HttpClient(handler), token, Config(), new RecordingLogger<OsmUpcomingClient>());

        var result = await client.GetUpcomingAsync(CancellationToken.None);
        Assert.That(result.Select(activity => activity.DurationDays), Is.EqualTo(new int?[] { 4, null, null }));
    }

    [Test]
    public async Task AtHomeAvailabilityReadsMeetingAndEventSettingsWithoutExposingOtherFields()
    {
        var handler = new StubHandler((request, _) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            var query = QueryHelpers.ParseQuery(request.RequestUri.Query);
            if (path == "/api.php") return Json("""{"54338":[{"termid":"1","enddate":"2099-12-31"}]}""");
            if (path == "/ext/programme/" && query["action"] == "getProgrammeSummary")
                return Json("""{"items":[{"eveningid":"10","title":"Meeting","meetingdate":"2099-06-02","starttime":"18:00"},{"eveningid":"11","title":"Unknown","meetingdate":"2099-06-03","starttime":"19:00"}]}""");
            if (path == "/ext/programme/")
                return query["eveningid"] == "10"
                    ? Json("""{"items":[{"eveningid":"10","config":{"programmes_at_home":{"enabled":true,"introduction":"PRIVATE"}}}]}""")
                    : Json("""{"items":[{"eveningid":"11","config":{}}]}""");
            if (path == "/ext/events/summary/")
                return Json("""{"items":[{"eventid":"20","name":"Event","startdate_g":"2099-06-01"},{"eventid":"21","name":"Other event","startdate_g":"2099-06-04"}]}""");
            if (path == "/v3/events/event/20/basic_details")
                return Json("""{"status":true,"data":{"extra":{"at_home":{"enabled":false,"introduction":"PRIVATE"}}}}""");
            if (path == "/v3/events/event/21/basic_details")
                return Json("""{"status":true,"data":{"extra":{"at_home":{"enabled":true}}}}""");
            throw new AssertionException("Unexpected request");
        });
        var token = Substitute.For<IOsmTokenClient>();
        token.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("token");
        var client = new OsmUpcomingClient(new HttpClient(handler), token, Config(), new RecordingLogger<OsmUpcomingClient>());

        var result = await client.GetUpcomingWithAtHomeAsync(CancellationToken.None);
        Assert.That(result.Select(activity => activity.AtHomeEnabled), Is.EqualTo(new bool?[] { false, true, null, true }));
        Assert.That(result.Single(activity => activity.Id == "10").StartTime, Is.EqualTo("18:00"));
        Assert.That(System.Text.Json.JsonSerializer.Serialize(result), Does.Not.Contain("PRIVATE"));
    }

    [TestCase("meeting", "10", "<p>Parent meeting notes</p>")]
    [TestCase("event", "20", "<p>Parent event notes</p>")]
    public async Task DetailReturnsOnlyParentFacingNotesForAnUpcomingActivity(string type, string id, string expected)
    {
        var logger = new RecordingLogger<OsmUpcomingClient>();
        var handler = new StubHandler((request, _) => request.RequestUri!.AbsolutePath switch
        {
            "/api.php" => Json("""{"54338":[{"termid":"1","enddate":"2099-12-31"}]}"""),
            "/ext/programme/" when QueryHelpers.ParseQuery(request.RequestUri.Query)["action"] == "getProgrammeSummary" =>
                Json("""{"items":[{"eveningid":"10","title":"Meeting","meetingdate":"2099-06-02","starttime":"18:00"}]}"""),
            "/ext/programme/" => Json("""{"items":[{"eveningid":"10","notesforparents":"<p>Parent meeting notes</p>","config":{"programmes_at_home":{"enabled":true}},"planning_notes":"PRIVATE_PREPARATION","prenotes":"PRIVATE_LEADER","games":"PRIVATE_GAMES","activity_notes":"PRIVATE_ACTIVITY","postnotes":"PRIVATE_END","leaders":"PRIVATE_STAFF_NOTES","primary_leader_id":"101","notesforhelpingparents":"PRIVATE_HELPER_NOTES","help":[{"scout":"PRIVATE_MEMBER"}]}]}"""),
            "/ext/events/summary/" => Json("""{"items":[{"eventid":"20","name":"Event","startdate_g":"2099-06-01"}]}"""),
            "/v3/events/event/20/summary" => Json("""{"status":true,"data":{"at_home":{"enabled":true},"members":[{"full_name":"PRIVATE_MEMBER"}]},"meta":{"event":{"eventid":20,"publicnotes":"<p>Parent event notes</p>","kit_list_collection_id":0,"notes":"PRIVATE_LEADER","members":[{"dob":"PRIVATE_BIRTHDATE"}]}}}"""),
            "/v3/events/event/20/badges" => Json("""{"status":true,"data":[{"badgeLongName":"Orienteer","picture":"sites/onlinescoutmanager.co.uk/badge_images/img_1.png"}]}"""),
            _ => throw new AssertionException("Unexpected request")
        });
        var token = Substitute.For<IOsmTokenClient>();
        token.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("token");
        var client = new OsmUpcomingClient(new HttpClient(handler), token, Config(), logger);

        var result = await client.GetDetailAsync(type, id, CancellationToken.None);
        Assert.That(result!.Activity.Id, Is.EqualTo(id));
        Assert.That(result.Activity.AtHomeEnabled, Is.True);
        Assert.That(result.Description, Is.EqualTo(expected));
        Assert.That(result.KitList, Is.Null);
        if (type == "meeting") Assert.That(result.BookingSettings, Is.Null);
        else Assert.That(result.Activity.Badges, Is.EqualTo(new[] { new UpcomingScoutsBadge("Orienteer", "https://oymcdn.co.uk/sites/onlinescoutmanager.co.uk/badge_images/img_1.png") }));
        Assert.That(System.Text.Json.JsonSerializer.Serialize(result), Does.Not.Contain("PRIVATE_"));
        Assert.That(string.Join(" ", logger.Messages), Does.Not.Contain("PRIVATE_").And.Not.Contain(expected));
        Assert.That(await client.GetDetailAsync(type, "999", CancellationToken.None), Is.Null);
    }

    [Test]
    public async Task MeetingScheduleReturnsNotesAndAllProgrammeActivitiesForUpcomingMeetings()
    {
        var logger = new RecordingLogger<OsmUpcomingClient>();
        var handler = new StubHandler((request, _) => request.RequestUri!.AbsolutePath switch
        {
            "/api.php" => Json("""{"54338":[{"termid":"1","enddate":"2099-12-31"}]}"""),
            "/ext/programme/" when QueryHelpers.ParseQuery(request.RequestUri.Query)["action"] == "getProgrammeSummary" =>
                Json("""{"items":[{"eveningid":"10","title":"Meeting","meetingdate":"2099-06-02","starttime":"18:00"}]}"""),
            "/ext/programme/" => Json("""{"items":[{"eveningid":"10","planning_notes":"Prepare","prenotes":"Welcome","games":"Game","activity_notes":"Activity","postnotes":"Finish","activities":[{"activityid":"101","activity_unique_id":"201","programmes_at_home":"1"},{"activityid":"102","activity_unique_id":"202","programmes_at_home":"0"}],"help":[{"scout":"PRIVATE_MEMBER"}]}]}"""),
            "/ext/programme/activities/" when QueryHelpers.ParseQuery(request.RequestUri.Query)["id"] == "101" =>
                Json("""{"details":{"id":"201","activityid":"101","title":"Activity one","description":"Description","resources":"Resources","instructions":"Instructions","author":"PRIVATE_AUTHOR"}}"""),
            "/ext/programme/activities/" => Json("""{"details":{"id":"202","activityid":"102","title":"Activity two","description":null,"resources":"","instructions":"Second"}}"""),
            "/ext/events/summary/" => Json("""{"items":[]}"""),
            _ => throw new AssertionException("Unexpected request")
        });
        var token = Substitute.For<IOsmTokenClient>();
        token.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("token");
        var client = new OsmUpcomingClient(new HttpClient(handler), token, Config(), logger);

        var schedule = await client.GetMeetingScheduleAsync("10", CancellationToken.None);
        Assert.That(schedule, Is.Not.Null);
        Assert.That((schedule!.Preparation, schedule.StartOfMeeting, schedule.Games, schedule.Activity, schedule.EndOfMeeting),
            Is.EqualTo(("Prepare", "Welcome", "Game", "Activity", "Finish")));
        Assert.That(schedule.Activities, Is.EqualTo(new[]
        {
            new UpcomingScoutsAtHomeActivity("201", "Activity one", "Description", "Resources", "Instructions"),
            new UpcomingScoutsAtHomeActivity("202", "Activity two", null, null, "Second")
        }));
        Assert.That(System.Text.Json.JsonSerializer.Serialize(schedule), Does.Not.Contain("PRIVATE_MEMBER"));
        Assert.That(System.Text.Json.JsonSerializer.Serialize(schedule), Does.Not.Contain("PRIVATE_AUTHOR"));
        Assert.That(string.Join(" ", logger.Messages), Does.Not.Contain("Prepare").And.Not.Contain("PRIVATE_MEMBER"));
        Assert.That(await client.GetMeetingScheduleAsync("999", CancellationToken.None), Is.Null);
    }

    [Test]
    public async Task MeetingScheduleKeepsNotesWhenProgrammeActivityIsInvalid()
    {
        var handler = new StubHandler((request, _) => request.RequestUri!.AbsolutePath == "/ext/programme/"
            ? Json("""{"items":[{"eveningid":"10","planning_notes":"Prepare","prenotes":"","games":"","activity_notes":"","postnotes":"","activities":[{"activityid":"101","activity_unique_id":"201"}]}]}""")
            : Json("""{"details":{"id":"999","activityid":"101","title":"Wrong","description":"","resources":"","instructions":""}}"""));
        var token = Substitute.For<IOsmTokenClient>();
        token.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("token");
        var client = new OsmUpcomingClient(new HttpClient(handler), token, Config(), new RecordingLogger<OsmUpcomingClient>());

        var schedule = await client.GetMeetingScheduleAsync("10", "1", CancellationToken.None);
        Assert.That(schedule.Preparation, Is.EqualTo("Prepare"));
        Assert.That(schedule.Activities, Is.Null);
    }

    [TestCase("[]", true)]
    [TestCase("null", false)]
    [TestCase("""[{"activityid":"101","activity_unique_id":"201"},{"activityid":"101","activity_unique_id":"201"}]""", false)]
    public async Task MeetingScheduleDistinguishesEmptyFromInvalidActivityLists(string activities, bool empty)
    {
        var handler = new StubHandler((request, _) => request.RequestUri!.AbsolutePath == "/ext/programme/"
            ? Json($$"""{"items":[{"eveningid":"10","planning_notes":"","prenotes":"","games":"","activity_notes":"","postnotes":"","activities":{{activities}}}]}""")
            : Json("""{"details":{"id":"201","activityid":"101","title":"Activity","description":"","resources":"","instructions":""}}"""));
        var token = Substitute.For<IOsmTokenClient>();
        token.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("token");
        var client = new OsmUpcomingClient(new HttpClient(handler), token, Config(), new RecordingLogger<OsmUpcomingClient>());

        var schedule = await client.GetMeetingScheduleAsync("10", "1", CancellationToken.None);
        if (empty) Assert.That(schedule.Activities, Is.Empty);
        else Assert.That(schedule.Activities, Is.Null);
    }

    [TestCase("123", true)]
    [TestCase("0", true)]
    [TestCase("456", false)]
    public async Task MeetingStaffingResolvesLeaderAndPreservesNotesWhenUnavailable(string leaderId, bool available)
    {
        var leaderRequests = 0;
        var handler = new StubHandler((request, _) =>
        {
            if (request.RequestUri!.AbsolutePath == "/ext/programme/")
                return Json($$"""{"items":[{"eveningid":"10","planning_notes":"","prenotes":"","games":"","activity_notes":"","postnotes":"","activities":[],"primary_leader_id":"{{leaderId}}","leaders":"**Leader notes**","parentsrequired":"2","notesforhelpingparents":"Helper notes","help":[{"scout":"PRIVATE_MEMBER"}]}]}""");
            leaderRequests++;
            Assert.That(request.RequestUri.AbsolutePath, Is.EqualTo("/ext/members/contact/"));
            var query = QueryHelpers.ParseQuery(request.RequestUri.Query);
            Assert.That(query["action"].ToString(), Is.EqualTo("getListOfMembers"));
            Assert.That(query["sectionid"].ToString(), Is.EqualTo("54338"));
            Assert.That(query["termid"].ToString(), Is.EqualTo("1"));
            return Json("""{"items":[{"scoutid":123,"full_name":"Alex Example"},{"scoutid":999,"full_name":"PRIVATE_OTHER"}]}""");
        });
        var token = Substitute.For<IOsmTokenClient>();
        token.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("token");
        var logger = new RecordingLogger<OsmUpcomingClient>();
        var client = new OsmUpcomingClient(new HttpClient(handler), token, Config(), logger);

        var schedule = await client.GetMeetingScheduleAsync("10", "1", CancellationToken.None);
        Assert.That(schedule.Staffing, Is.EqualTo(new UpcomingMeetingStaffing(
            leaderId == "123" ? "Alex Example" : null, available, "**Leader notes**", 2, "Helper notes")));
        Assert.That(leaderRequests, Is.EqualTo(leaderId == "0" ? 0 : 1));
        Assert.That(System.Text.Json.JsonSerializer.Serialize(schedule), Does.Not.Contain("PRIVATE_"));
        Assert.That(string.Join(" ", logger.Messages), Does.Not.Contain("Alex Example").And.Not.Contain("PRIVATE_"));
    }

    [TestCase("[]", "invalid_response")]
    [TestCase("""{"status":false}""", "unsuccessful_status")]
    [TestCase("""{"status":true,"items":{}}""", "invalid_members")]
    [TestCase("""{"items":[]}""", "leader_not_listed")]
    [TestCase("""{"items":[{"scoutid":"bad","full_name":"PRIVATE_NAME"}]}""", "invalid_member_id")]
    [TestCase("""{"items":[{"scoutid":123,"full_name":"PRIVATE_NAME"},{"scoutid":"123","full_name":"PRIVATE_NAME"}]}""", "duplicate_leader")]
    [TestCase("""{"items":[{"scoutid":123,"full_name":null}]}""", "invalid_leader_name")]
    public async Task MeetingLeaderDiagnosticsReportOnlySafeFailureReason(string leaderResponse, string reason)
    {
        var handler = new StubHandler((request, _) => request.RequestUri!.AbsolutePath == "/ext/programme/"
            ? Json("""{"items":[{"eveningid":"10","planning_notes":"","prenotes":"","games":"","activity_notes":"","postnotes":"","activities":[],"primary_leader_id":"123","leaders":"","parentsrequired":"2","notesforhelpingparents":""}]}""")
            : Json(leaderResponse));
        var token = Substitute.For<IOsmTokenClient>();
        token.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("token");
        var logger = new RecordingLogger<OsmUpcomingClient>();
        var client = new OsmUpcomingClient(new HttpClient(handler), token, Config(), logger);

        var schedule = await client.GetMeetingScheduleAsync("10", "1", CancellationToken.None);
        Assert.That(schedule.Staffing!.LeaderNameAvailable, Is.False);
        var warning = logger.Messages.Single(message => message.StartsWith("OSM meeting leader lookup is unavailable.", StringComparison.Ordinal));
        Assert.That(warning, Does.Contain($"Reason: {reason}").And.Not.Contain("PRIVATE_NAME").And.Not.Contain("123"));
    }

    [Test]
    public async Task MeetingLeaderFallsBackToMemberFirstAndLastName()
    {
        var handler = new StubHandler((request, _) => request.RequestUri!.AbsolutePath == "/ext/programme/"
            ? Json("""{"items":[{"eveningid":"10","planning_notes":"","prenotes":"","games":"","activity_notes":"","postnotes":"","activities":[],"primary_leader_id":"123","leaders":"","parentsrequired":"0","notesforhelpingparents":""}]}""")
            : Json("""{"items":[{"scoutid":"123","firstname":"Alex","lastname":"Example"}]}"""));
        var token = Substitute.For<IOsmTokenClient>();
        token.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("token");
        var client = new OsmUpcomingClient(new HttpClient(handler), token, Config(), new RecordingLogger<OsmUpcomingClient>());

        var schedule = await client.GetMeetingScheduleAsync("10", "1", CancellationToken.None);
        Assert.That(schedule.Staffing!.LeaderName, Is.EqualTo("Alex Example"));
    }

    [TestCase("""{"items":[{"eveningid":"10","planning_notes":{},"prenotes":"Welcome","games":"","activity_notes":null,"postnotes":""}]}""")]
    [TestCase("""{"items":[{"eveningid":"10","prenotes":"Welcome","games":"","activity_notes":null,"postnotes":""}]}""")]
    public async Task MeetingScheduleRejectsMissingOrInvalidNotes(string response)
    {
        var handler = new StubHandler((_, _) => Json(response));
        var token = Substitute.For<IOsmTokenClient>();
        token.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("token");
        var client = new OsmUpcomingClient(new HttpClient(handler), token, Config(), new RecordingLogger<OsmUpcomingClient>());

        var error = await Assert.ThrowsAsync<OsmTokenException>(() => client.GetMeetingScheduleAsync("10", "1", CancellationToken.None));
        Assert.That(error!.StatusCode, Is.EqualTo(502));
    }

    [Test]
    public async Task MeetingScheduleControllerRequiresScoutingAndValidatesRequests()
    {
        var authorization = (AuthorizeAttribute)Attribute.GetCustomAttribute(
            typeof(ScoutsController).GetMethod(nameof(ScoutsController.GetMeetingSchedule))!, typeof(AuthorizeAttribute))!;
        Assert.That(authorization.Policy, Is.EqualTo(ProgramXConstants.ScoutingRole));
        var upcoming = Substitute.For<IOsmUpcomingClient>();
        upcoming.GetMeetingScheduleAsync("99", Arg.Any<CancellationToken>()).Returns((UpcomingMeetingSchedule?)null);
        var controller = new ScoutsController(Substitute.For<IScoutsOsmClient>(), upcoming,
            Substitute.For<IScoutsPostsClient>(), Substitute.For<IOsmSectionFilesClient>(),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<ScoutsController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        var invalid = (ObjectResult)await controller.GetMeetingSchedule("../99", CancellationToken.None);
        var missing = (ObjectResult)await controller.GetMeetingSchedule("99", CancellationToken.None);
        Assert.That(invalid.StatusCode, Is.EqualTo(400));
        Assert.That(missing.StatusCode, Is.EqualTo(404));
        Assert.That(controller.Response.Headers.CacheControl.ToString(), Is.EqualTo("no-store"));
        await upcoming.Received(1).GetMeetingScheduleAsync("99", Arg.Any<CancellationToken>());
    }

    [TestCase("meeting", "10")]
    [TestCase("event", "20")]
    public async Task DetailReturnsOnlySelectedAtHomeActivities(string type, string id)
    {
        var requests = new List<string>();
        var handler = new StubHandler((request, _) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            var query = QueryHelpers.ParseQuery(request.RequestUri.Query);
            if (path == "/api.php") return Json("""{"54338":[{"termid":"1","enddate":"2099-12-31"}]}""");
            if (path == "/ext/programme/" && query["action"] == "getProgrammeSummary")
                return Json("""{"items":[{"eveningid":"10","title":"Meeting","meetingdate":"2099-06-02","starttime":"18:00"}]}""");
            if (path == "/ext/programme/")
                return Json("""{"items":[{"eveningid":"10","notesforparents":"Notes","config":{"programmes_at_home":{"enabled":true,"introduction":"Welcome home"}},"activities":[{"activityid":"101","activity_unique_id":"201","programmes_at_home":"1"},{"activityid":"102","activity_unique_id":"202","programmes_at_home":"0","title":"PRIVATE_LEADER"}]}]}""");
            if (path == "/ext/events/summary/")
                return Json("""{"items":[{"eventid":"20","name":"Event","startdate_g":"2099-06-01"}]}""");
            if (path == "/v3/events/event/20/summary")
                return Json("""{"status":true,"data":{"at_home":{"enabled":true},"members":[{"name":"PRIVATE_MEMBER"}]},"meta":{"event":{"eventid":20,"publicnotes":"Notes","kit_list_collection_id":0,"extra":{"at_home":{"introduction":"Welcome home","activities":[201]}},"activities":[{"activity_id":102,"activity_unique_id":202,"notes":"PRIVATE_LEADER"},{"activity_id":101,"activity_unique_id":201}]}}}""");
            if (path == "/v3/events/event/20/badges") return Json("""{"status":true,"data":[]}""");
            if (path == "/ext/programme/activities/")
            {
                requests.Add(query["activity_unique_id"].ToString());
                Assert.That(query["id"].ToString(), Is.EqualTo("101"));
                Assert.That(query["version"].ToString(), Is.EqualTo("0"));
                Assert.That(query["section"].ToString(), Is.EqualTo("scouts"));
                Assert.That(query["sectionid"].ToString(), Is.EqualTo("54338"));
                return Json("""{"details":{"id":"201","activityid":"101","title":"Build a shelter","description":"Description","resources":"Resources","instructions":"Instructions","author":"PRIVATE_AUTHOR"},"files":[{"name":"PRIVATE_FILE"}]}""");
            }
            throw new AssertionException("Unexpected request");
        });
        var token = Substitute.For<IOsmTokenClient>();
        token.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("token");
        var client = new OsmUpcomingClient(new HttpClient(handler), token, Config(), new RecordingLogger<OsmUpcomingClient>());

        var result = await client.GetDetailAsync(type, id, CancellationToken.None);
        Assert.That(result!.AtHomeUnavailable, Is.False);
        Assert.That(result.AtHome!.Introduction, Is.EqualTo("Welcome home"));
        Assert.That(result.AtHome.Activities, Is.EqualTo(new[]
        {
            new UpcomingScoutsAtHomeActivity("201", "Build a shelter", "Description", "Resources", "Instructions")
        }));
        Assert.That(requests, Is.EqualTo(new[] { "201" }));
        Assert.That(System.Text.Json.JsonSerializer.Serialize(result), Does.Not.Contain("PRIVATE_"));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task DetailKeepsMainActivityWhenAtHomeDataIsInvalid(bool mismatchedActivity)
    {
        var handler = new StubHandler((request, _) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            var query = QueryHelpers.ParseQuery(request.RequestUri.Query);
            if (path == "/api.php") return Json("""{"54338":[{"termid":"1","enddate":"2099-12-31"}]}""");
            if (path == "/ext/programme/" && query["action"] == "getProgrammeSummary")
                return Json("""{"items":[{"eveningid":"10","title":"Meeting","meetingdate":"2099-06-02","starttime":"18:00"}]}""");
            if (path == "/ext/programme/")
                return mismatchedActivity
                    ? Json("""{"items":[{"eveningid":"10","notesforparents":"Notes","config":{"programmes_at_home":{"enabled":true,"introduction":"Welcome"}},"activities":[{"activityid":"101","activity_unique_id":"201","programmes_at_home":"1"}]}]}""")
                    : Json("""{"items":[{"eveningid":"10","notesforparents":"Notes","config":{"programmes_at_home":{"enabled":true}}}]}""");
            if (path == "/ext/events/summary/") return Json("""{"items":[]}""");
            if (path == "/ext/programme/activities/")
                return Json("""{"details":{"id":"999","activityid":"101","title":"Wrong activity","description":"Wrong","resources":"","instructions":""}}""");
            throw new AssertionException("Unexpected request");
        });
        var token = Substitute.For<IOsmTokenClient>();
        token.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("token");
        var client = new OsmUpcomingClient(new HttpClient(handler), token, Config(), new RecordingLogger<OsmUpcomingClient>());

        var result = await client.GetDetailAsync("meeting", "10", CancellationToken.None);
        Assert.That(result!.Description, Is.EqualTo("Notes"));
        Assert.That(result.AtHome, Is.Null);
        Assert.That(result.AtHomeUnavailable, Is.True);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task EventAtHomeRequiresEnabledStatusAndMatchedSelections(bool enabled)
    {
        var handler = new StubHandler((request, _) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path == "/api.php") return Json("""{"54338":[{"termid":"1","enddate":"2099-12-31"}]}""");
            if (path == "/ext/programme/") return Json("""{"items":[]}""");
            if (path == "/ext/events/summary/")
                return Json("""{"items":[{"eventid":"20","name":"Event","startdate_g":"2099-06-01"}]}""");
            if (path == "/v3/events/event/20/summary")
                return Json(enabled
                    ? """{"status":true,"data":{"at_home":{"enabled":true}},"meta":{"event":{"eventid":20,"publicnotes":"Notes","kit_list_collection_id":0,"extra":{"at_home":{"introduction":"Welcome","activities":[201]}},"activities":[{"activity_id":102,"activity_unique_id":202}]}}}"""
                    : """{"status":true,"data":{"at_home":{"enabled":false}},"meta":{"event":{"eventid":20,"publicnotes":"Notes","kit_list_collection_id":0,"extra":{"at_home":{"introduction":"PRIVATE","activities":[201]}},"activities":[{"activity_id":101,"activity_unique_id":201}]}}}""");
            if (path == "/v3/events/event/20/badges") return Json("""{"status":true,"data":[]}""");
            throw new AssertionException("Unexpected activity lookup");
        });
        var token = Substitute.For<IOsmTokenClient>();
        token.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("token");
        var client = new OsmUpcomingClient(new HttpClient(handler), token, Config(), new RecordingLogger<OsmUpcomingClient>());

        var detail = await client.GetDetailAsync("event", "20", CancellationToken.None);
        Assert.That(detail!.Activity.AtHomeEnabled, Is.EqualTo(enabled));
        Assert.That(detail.AtHome, Is.Null);
        Assert.That(detail.AtHomeUnavailable, Is.EqualTo(enabled));
        Assert.That(System.Text.Json.JsonSerializer.Serialize(detail), Does.Not.Contain("PRIVATE"));
    }

    [TestCase("\"confdate\":\"2099-05-30\",\"allowchanges\":true,", "2099-05-30", true, true)]
    [TestCase("\"confdate\":null,\"allowchanges\":\"0\",", null, true, false)]
    [TestCase("\"confdate\":\"\",\"allowchanges\":null,", null, true, null)]
    [TestCase("", null, false, null)]
    public async Task DetailReturnsEventBookingSettings(string fields, string? deadline, bool available, bool? changes)
    {
        var handler = new StubHandler((request, _) => request.RequestUri!.AbsolutePath switch
        {
            "/api.php" => Json("""{"54338":[{"termid":"1","enddate":"2099-12-31"}]}"""),
            "/ext/programme/" => Json("""{"items":[]}"""),
            "/ext/events/summary/" => Json("""{"items":[{"eventid":"20","name":"Event","startdate_g":"2099-06-01"}]}"""),
            "/v3/events/event/20/summary" => Json($$"""{"status":true,"meta":{"event":{ {{fields}} "eventid":20,"publicnotes":"Notes","kit_list_collection_id":0 } } }"""),
            "/v3/events/event/20/badges" => Json("""{"status":true,"data":[]}"""),
            _ => throw new AssertionException("Unexpected request")
        });
        var token = Substitute.For<IOsmTokenClient>();
        token.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("token");
        var client = new OsmUpcomingClient(new HttpClient(handler), token, Config(), new RecordingLogger<OsmUpcomingClient>());

        var settings = (await client.GetDetailAsync("event", "20", CancellationToken.None))!.BookingSettings;
        Assert.That(settings, Is.Not.Null);
        Assert.That(settings!.ConfirmationDeadline?.ToString("yyyy-MM-dd"), Is.EqualTo(deadline));
        Assert.That(settings.ConfirmationDeadlineAvailable, Is.EqualTo(available));
        Assert.That(settings.AllowChanges, Is.EqualTo(changes));
    }

    [Test]
    public async Task DetailRejectsInvalidBookingDeadline()
    {
        var handler = new StubHandler((request, _) => request.RequestUri!.AbsolutePath switch
        {
            "/api.php" => Json("""{"54338":[{"termid":"1","enddate":"2099-12-31"}]}"""),
            "/ext/programme/" => Json("""{"items":[]}"""),
            "/ext/events/summary/" => Json("""{"items":[{"eventid":"20","name":"Event","startdate_g":"2099-06-01"}]}"""),
            _ => Json("""{"status":true,"meta":{"event":{"eventid":20,"publicnotes":"Notes","kit_list_collection_id":0,"confdate":"2099-02-30"}}}""")
        });
        var token = Substitute.For<IOsmTokenClient>();
        token.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("token");
        var client = new OsmUpcomingClient(new HttpClient(handler), token, Config(), new RecordingLogger<OsmUpcomingClient>());
        var error = await Assert.ThrowsAsync<OsmTokenException>(() => client.GetDetailAsync("event", "20", CancellationToken.None));
        Assert.That(error!.StatusCode, Is.EqualTo(502));
    }

    [TestCase("24", "true", "3", "2", 19, false)]
    [TestCase("24", "false", "3", "2", 24, false)]
    [TestCase("24", "false", "null", "null", 24, false)]
    [TestCase("24", "\"1\"", "\"3\"", "\"2\"", 19, false)]
    [TestCase("4", "true", "3", "2", 0, false)]
    [TestCase("0", "false", "null", "null", null, false)]
    [TestCase("24", "true", "null", "2", null, true)]
    [TestCase("24", "null", "3", "2", null, true)]
    [TestCase("null", "false", "3", "2", null, true)]
    public async Task DetailCalculatesScoutAttendanceLimit(string limit, string includesLeaders, string leaders,
        string youngLeaders, int? expected, bool unavailable)
    {
        var handler = new StubHandler((request, _) => request.RequestUri!.AbsolutePath switch
        {
            "/api.php" => Json("""{"54338":[{"termid":"1","enddate":"2099-12-31"}]}"""),
            "/ext/programme/" => Json("""{"items":[]}"""),
            "/ext/events/summary/" => Json($$"""{"items":[{"eventid":"20","name":"Event","startdate_g":"2099-06-01","yes_leaders":{{leaders}},"yes_yls":{{youngLeaders}} }]}"""),
            "/v3/events/event/20/summary" => Json($$"""{"status":true,"meta":{"event":{"eventid":20,"publicnotes":"Notes","kit_list_collection_id":0,"attendancelimit":{{limit}},"limitincludesleaders":{{includesLeaders}} } } }"""),
            "/v3/events/event/20/badges" => Json("""{"status":true,"data":[]}"""),
            _ => throw new AssertionException("Unexpected request")
        });
        var token = Substitute.For<IOsmTokenClient>();
        token.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("token");
        var client = new OsmUpcomingClient(new HttpClient(handler), token, Config(), new RecordingLogger<OsmUpcomingClient>());

        var detail = await client.GetDetailAsync("event", "20", CancellationToken.None);
        Assert.That(detail!.MaximumAttendees, Is.EqualTo(expected));
        Assert.That(detail.AttendanceLimitUnavailable, Is.EqualTo(unavailable));
    }

    [Test]
    public async Task DetailReturnsOnlyKitItemsBelongingToTheSelectedEvent()
    {
        var handler = new StubHandler((request, _) => request.RequestUri!.AbsolutePath switch
        {
            "/api.php" => Json("""{"54338":[{"termid":"1","enddate":"2099-12-31"}]}"""),
            "/ext/programme/" => Json("""{"items":[]}"""),
            "/ext/events/summary/" => Json("""{"items":[{"eventid":"20","name":"Event","startdate_g":"2099-06-01"}]}"""),
            "/v3/events/event/20/summary" => Json("""{"status":true,"meta":{"event":{"eventid":20,"publicnotes":"Bring your kit","kit_list_collection_id":42,"members":[{"dob":"PRIVATE_BIRTHDATE"}]}}}"""),
            "/v3/events/event/20/badges" => Json("""{"status":true,"data":[]}"""),
            "/v3/kit/54338/event" => Json("""
                {"status":true,"data":[
                  {"id":1,"associated_type":"event","section_id":0,"heading":"Clothing","name":"Coat","description":"Warm","collection_items":[{"collection_id":42,"item_id":1,"quantity":2},{"collection_id":43,"item_id":1,"quantity":1}]},
                  {"id":2,"associated_type":"event","section_id":54338,"heading":"Clothing","name":"Hat","description":"","collection_items":[{"collection_id":42,"item_id":2,"quantity":1}]},
                  {"id":3,"associated_type":"event","section_id":54338,"heading":"Other","name":"OTHER_LIST_ONLY","description":"","collection_items":[{"collection_id":43,"item_id":3,"quantity":1}]}
                ],"meta":{"collections":[
                  {"id":42,"associated_type":"event","section_id":54338,"name":"Camp kit","instructions":"Label everything"},
                  {"id":43,"associated_type":"event","section_id":54338,"name":"OTHER_LIST_ONLY","instructions":""}
                ]}}
                """),
            _ => throw new AssertionException("Unexpected request")
        });
        var token = Substitute.For<IOsmTokenClient>();
        token.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("token");
        var client = new OsmUpcomingClient(new HttpClient(handler), token, Config(), new RecordingLogger<OsmUpcomingClient>());

        var detail = await client.GetDetailAsync("event", "20", CancellationToken.None);
        Assert.That(detail!.KitList!.Name, Is.EqualTo("Camp kit"));
        Assert.That(detail.KitList.Instructions, Is.EqualTo("Label everything"));
        Assert.That(detail.KitList.Items, Is.EqualTo(new[]
        {
            new UpcomingScoutsKitItem("Clothing", "Coat", "Warm", 2),
            new UpcomingScoutsKitItem("Clothing", "Hat", null, 1)
        }));
        Assert.That(System.Text.Json.JsonSerializer.Serialize(detail), Does.Not.Contain("OTHER_LIST_ONLY").And.Not.Contain("PRIVATE_BIRTHDATE"));
    }

    [Test]
    public async Task DetailRejectsKitItemsWithMismatchedMembership()
    {
        var handler = new StubHandler((request, _) => request.RequestUri!.AbsolutePath switch
        {
            "/api.php" => Json("""{"54338":[{"termid":"1","enddate":"2099-12-31"}]}"""),
            "/ext/programme/" => Json("""{"items":[]}"""),
            "/ext/events/summary/" => Json("""{"items":[{"eventid":"20","name":"Event","startdate_g":"2099-06-01"}]}"""),
            "/v3/events/event/20/summary" => Json("""{"status":true,"meta":{"event":{"eventid":20,"publicnotes":"","kit_list_collection_id":42}}}"""),
            _ => Json("""{"status":true,"data":[{"id":1,"associated_type":"event","section_id":0,"collection_items":[{"collection_id":42,"item_id":2,"quantity":1}]}],"meta":{"collections":[{"id":42,"section_id":54338,"associated_type":"event","name":"Kit","instructions":""}]}}""")
        });
        var token = Substitute.For<IOsmTokenClient>();
        token.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("token");
        var client = new OsmUpcomingClient(new HttpClient(handler), token, Config(), new RecordingLogger<OsmUpcomingClient>());

        var error = await Assert.ThrowsAsync<OsmTokenException>(() => client.GetDetailAsync("event", "20", CancellationToken.None));
        Assert.That(error!.StatusCode, Is.EqualTo(502));
    }

    [Test]
    public async Task DetailRejectsMismatchedEventResponse()
    {
        var handler = new StubHandler((request, _) => request.RequestUri!.AbsolutePath switch
        {
            "/api.php" => Json("""{"54338":[{"termid":"1","enddate":"2099-12-31"}]}"""),
            "/ext/programme/" => Json("""{"items":[]}"""),
            "/ext/events/summary/" => Json("""{"items":[{"eventid":"20","name":"Event","startdate_g":"2099-06-01"}]}"""),
            _ => Json("""{"status":true,"meta":{"event":{"eventid":21,"publicnotes":"Other event"}}}""")
        });
        var token = Substitute.For<IOsmTokenClient>();
        token.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("token");
        var client = new OsmUpcomingClient(new HttpClient(handler), token, Config(), new RecordingLogger<OsmUpcomingClient>());

        var error = await Assert.ThrowsAsync<OsmTokenException>(() => client.GetDetailAsync("event", "20", CancellationToken.None));
        Assert.That(error!.StatusCode, Is.EqualTo(502));
    }

    [Test]
    public async Task DetailControllerValidatesInputAndReturnsNotFoundWithoutCaching()
    {
        var upcoming = Substitute.For<IOsmUpcomingClient>();
        upcoming.GetDetailAsync("event", "99", Arg.Any<CancellationToken>()).Returns((UpcomingScoutsActivityDetail?)null);
        var controller = new ScoutsController(Substitute.For<IScoutsOsmClient>(), upcoming,
            Substitute.For<IScoutsPostsClient>(), Substitute.For<IOsmSectionFilesClient>(),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<ScoutsController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var invalid = (ObjectResult)await controller.GetUpcomingDetail("event", "../99", CancellationToken.None);
        Assert.That(invalid.StatusCode, Is.EqualTo(400));
        var missing = (ObjectResult)await controller.GetUpcomingDetail("event", "99", CancellationToken.None);
        Assert.That(missing.StatusCode, Is.EqualTo(404));
        Assert.That(controller.Response.Headers.CacheControl.ToString(), Is.EqualTo("no-store"));
        await upcoming.Received(1).GetDetailAsync("event", "99", Arg.Any<CancellationToken>());
    }

    [TestCase("""{"eventid":"20","name":"Event","startdate_g":"2099-06-01","starttime":"25:00"}""")]
    [TestCase("""{"eventid":"20","name":"Event","startdate_g":"2099-06-01","rota_required":-1,"rota_accepted":0}""")]
    [TestCase("""{"eventid":"20","name":"Event","startdate_g":"2099-06-01","enddate":"31/02/2099"}""")]
    [TestCase("""{"eventid":"20","name":"Event","startdate_g":"2099-06-01","enddate":"31/05/2099"}""")]
    public async Task UpcomingRejectsInvalidTimeHelperCountOrEndDate(string item)
    {
        var handler = new StubHandler((request, _) => request.RequestUri!.AbsolutePath switch
        {
            "/api.php" => Json("""{"54338":[{"termid":"1","enddate":"2099-12-31"}]}"""),
            "/ext/programme/" => Json("""{"items":[]}"""),
            _ => Json("""{"items":[""" + item + "]}")
        });
        var token = Substitute.For<IOsmTokenClient>();
        token.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("token");
        var client = new OsmUpcomingClient(new HttpClient(handler), token, Config(), new RecordingLogger<OsmUpcomingClient>());

        var error = await Assert.ThrowsAsync<OsmTokenException>(() => client.GetUpcomingAsync(CancellationToken.None));
        Assert.That(error!.StatusCode, Is.EqualTo(502));
    }

    [Test]
    public void OsmDependencyAndCallbackTelemetryAreDiscarded()
    {
        var sink = new TelemetrySink();
        var processor = new OsmDependencyTelemetryProcessor(sink);
        processor.Process(new DependencyTelemetry { Target = "www.onlinescoutmanager.co.uk", Data = "https://www.onlinescoutmanager.co.uk/oauth/token" });
        processor.Process(new RequestTelemetry { Url = new Uri("https://example.test/api/admin/osm/callback?code=secret") });
        processor.Process(new DependencyTelemetry { Target = "other.example", Data = "https://other.example/" });
        Assert.That(sink.Items, Has.Count.EqualTo(1));
    }

    private static IConfiguration Config() => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["Osm:ClientId"] = "client:id", ["Osm:ClientSecret"] = "secret+value",
        ["Osm:RedirectUri"] = "https://example.test/api/admin/osm/callback", ["Osm:SectionId"] = "54338"
    }).Build();

    private static OsmTokenEndpoint Endpoint(StubHandler handler, ILogger<OsmTokenEndpoint>? logger = null) =>
        new(new HttpClient(handler), Config(), logger ?? new RecordingLogger<OsmTokenEndpoint>());

    private static HttpResponseMessage Json(string body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private sealed class MemoryStore : IOsmTokenStore
    {
        public OsmTokens? Tokens { get; set; }
        public async Task<T> ExecuteAsync<T>(Func<OsmTokens?, Task<(OsmTokens? Updated, T Result)>> action, CancellationToken cancellationToken)
        {
            var (updated, result) = await action(Tokens);
            Tokens = updated ?? Tokens;
            return result;
        }
    }

    private sealed class StubHandler(Func<HttpRequestMessage, CancellationToken, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public int Count { get; private set; }
        public string? Body { get; private set; }
        public string? Authorization { get; private set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Count++;
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            Authorization = request.Headers.Authorization?.ToString();
            return respond(request, cancellationToken);
        }
    }

    private sealed class RecordingLogger<T> : ILogger<T>
    {
        public List<string> Messages { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Messages.Add(formatter(state, exception));
    }

    private sealed class TelemetrySink : ITelemetryProcessor
    {
        public List<ITelemetry> Items { get; } = [];
        public void Process(ITelemetry item) => Items.Add(item);
    }
}
