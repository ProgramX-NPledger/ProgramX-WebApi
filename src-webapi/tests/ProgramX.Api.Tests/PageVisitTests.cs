using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using ProgramX.Api.Controllers;
using ProgramX.Api.Visits;
using ProgramX.Contract;
using ProgramX.Data;
using ProgramX.Model;

namespace ProgramX.Api.Tests;

[TestFixture]
public sealed class PageVisitTests
{
    [Test]
    public async Task RecordsVisitThenAnonymisesAfterThreeDaysAndDeletesAfterTwelveMonths()
    {
        var options = new DbContextOptionsBuilder<ProgramXDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new ProgramXDbContext(options);
        var now = new DateTimeOffset(2026, 12, 26, 12, 0, 0, TimeSpan.Zero);
        var service = new PageVisitService(db, Fingerprints(), new FixedClock(now));
        var context = new DefaultHttpContext();
        context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "leader")], "test"));
        context.Connection.RemoteIpAddress = IPAddress.Parse("203.0.113.10");
        context.Request.Headers.UserAgent = "Test browser";
        var request = new CreatePageVisitRequest
        {
            Page = "/scouts/upcoming/event/20",
            QueryString = "?app=scouting&service=1stmarown-scouts&src=WhatsApp&typ=vanilla&private=value",
            ReferrerOrigin = "https://example.test",
            StatusCode = 200,
            RequestStartedAt = now.AddSeconds(-1),
            ResponseCompletedAt = now,
            ResponseDurationMs = 1000,
            NavigatedToParentPortal = true
        };
        await service.RecordAsync(request, context, CancellationToken.None);
        db.PageVisits.AddRange(
            new PageVisit { RecordedAt = now.AddMonths(-12).AddSeconds(-1) },
            new PageVisit
            {
                RecordedAt = now.AddDays(-3).AddSeconds(-1), IpFingerprint = "fingerprint", UserAgent = "Old browser", Username = "old-leader",
                QueryString = "?src=whatsapp&private=value"
            });
        await db.SaveChangesAsync();

        await service.ApplyRetentionAsync(CancellationToken.None);

        var records = await db.PageVisits.OrderBy(x => x.RecordedAt).ToListAsync();
        Assert.That(records, Has.Count.EqualTo(2));
        var old = records[0];
        var visit = records[1];
        Assert.Multiple(() =>
        {
            Assert.That(old.IpFingerprint, Is.Null);
            Assert.That(old.UserAgent, Is.Empty);
            Assert.That(old.QueryString, Is.EqualTo("?src=whatsapp"));
            Assert.That(old.IsAnonymised, Is.True);
            Assert.That(old.Username, Is.EqualTo("old-leader"));
            Assert.That(visit.Source, Is.EqualTo("whatsapp"));
            Assert.That(visit.SourceType, Is.EqualTo("vanilla"));
            Assert.That(visit.IsAnonymised, Is.False);
            Assert.That(visit.RecordedAt, Is.EqualTo(now));
            Assert.That(visit.IpFingerprint, Has.Length.EqualTo(64).And.Not.Contains("203.0.113.10"));
            Assert.That(visit.UserAgent, Is.EqualTo("Test browser"));
            Assert.That(visit.Username, Is.EqualTo("leader"));
            Assert.That(visit.Page, Is.EqualTo(request.Page));
            Assert.That(visit.QueryString, Is.EqualTo(request.QueryString));
            Assert.That(visit.ReferrerOrigin, Is.EqualTo(request.ReferrerOrigin));
            Assert.That(visit.NavigatedToParentPortal, Is.True);
            Assert.That(visit.StatusCode, Is.EqualTo(200));
            Assert.That(visit.RequestStartedAt, Is.EqualTo(request.RequestStartedAt));
            Assert.That(visit.ResponseCompletedAt, Is.EqualTo(request.ResponseCompletedAt));
            Assert.That(visit.ResponseDurationMs, Is.EqualTo(1000));
        });
    }

    [Test]
    public async Task IgnoresNameClaimsFromUnauthenticatedVisitors()
    {
        var options = new DbContextOptionsBuilder<ProgramXDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new ProgramXDbContext(options);
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "untrusted")]))
        };
        var service = new PageVisitService(db, Fingerprints(), TimeProvider.System);

        await service.RecordAsync(new CreatePageVisitRequest { Page = "/" }, context, CancellationToken.None);

        Assert.That((await db.PageVisits.SingleAsync()).Username, Is.Null);
    }

    [Test]
    public void FingerprintsOnlyVerifiedAddressesAndIgnoresSpoofedForwardingHops()
    {
        var fingerprints = Fingerprints("10.0.0.0/8");
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse("10.0.0.1");
        context.Request.Headers["X-Forwarded-For"] = "198.51.100.99, 203.0.113.10";
        var actual = fingerprints.Get(context);
        context.Request.Headers["X-Forwarded-For"] = "203.0.113.10:12345";
        Assert.That(fingerprints.Get(context), Is.EqualTo(actual).And.Not.Null);
        context.Request.Headers["X-Forwarded-For"] = "203.0.113.11";
        Assert.That(fingerprints.Get(context), Is.Not.EqualTo(actual));
        context.Connection.RemoteIpAddress = IPAddress.Parse("192.0.2.1");
        Assert.That(fingerprints.Get(context), Is.Null);
        context.Request.Headers.Remove("X-Forwarded-For");
        context.Connection.RemoteIpAddress = IPAddress.Parse("10.0.0.1");
        Assert.That(fingerprints.Get(context), Is.Null);
    }

    [Test]
    public async Task RejectsReferrersThatContainAPathOrCredentials()
    {
        var controller = new PageVisitsController(NSubstitute.Substitute.For<IPageVisitService>());
        foreach (var referrer in new[] { "https://example.test/path?private=value", "https://user@example.test" })
        {
            var result = await controller.Create(new CreatePageVisitRequest { Page = "/", ReferrerOrigin = referrer }, CancellationToken.None);
            Assert.That(result, Is.InstanceOf<BadRequestResult>());
        }
    }

    private static ClientIpFingerprint Fingerprints(string trusted = "")
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:SigningKey"] = "synthetic-signing-key-for-visit-tests",
            ["VisitTracking:TrustedProxyNetworks"] = trusted
        }).Build();
        return new ClientIpFingerprint(configuration, NullLogger<ClientIpFingerprint>.Instance);
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
