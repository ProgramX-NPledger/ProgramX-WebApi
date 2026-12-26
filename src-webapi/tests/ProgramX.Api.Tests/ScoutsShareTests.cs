using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using ProgramX.Api.Osm;
using ProgramX.Api.Scouts;

namespace ProgramX.Api.Tests;

[TestFixture]
public sealed class ScoutsShareTests
{
    [Test]
    public async Task ReturnsEscapedPreviewAndSafeDetailLink()
    {
        var upcoming = Substitute.For<IOsmUpcomingClient>();
        upcoming.FindUpcomingAsync("event", "20", Arg.Any<CancellationToken>()).Returns(
            new UpcomingScoutsActivity("20", "event", "Camp \"<fun>\"", new DateOnly(2099, 1, 1),
                "18:30", "20:00", null, null, null));
        var controller = CreateController(upcoming);
        controller.Request.QueryString = new QueryString("?service=1stmarown-scouts&src=whatsapp&typ=vanilla&origin=https%3A%2F%2Fscouts.example");

        var result = (ContentResult)await controller.Get("event", "20", "https://scouts.example", CancellationToken.None);
        Assert.That(result.ContentType, Does.StartWith("text/html"));
        Assert.That(result.Content, Does.Contain("property=\"og:title\" content=\"Camp &quot;&lt;fun&gt;&quot;\"")
            .And.Contain("1 January 2099, 18:30")
            .And.Contain("https://scouts.example/scouts-logo.png")
            .And.Contain("https://api.example/api/scouts/share/event/20?service=1stmarown-scouts&amp;src=whatsapp&amp;typ=vanilla&amp;origin=https%3A%2F%2Fscouts.example")
            .And.Contain("https://scouts.example/scouts/upcoming/event/20?service=1stmarown-scouts&amp;src=whatsapp&amp;typ=vanilla")
            .And.Not.Contain("<fun>"));
        Assert.That(controller.Response.Headers.CacheControl.ToString(), Is.EqualTo("no-store"));

        controller.Request.QueryString = QueryString.Empty;
        var legacy = (ContentResult)await controller.Get("event", "20", "https://scouts.example", CancellationToken.None);
        Assert.That(legacy.Content, Does.Contain("https://scouts.example/scouts/upcoming/event/20?service=1stmarown-scouts\"")
            .And.Not.Contain("src=whatsapp"));
    }

    [Test]
    public async Task RejectsInvalidOriginAndMissingActivities()
    {
        var upcoming = Substitute.For<IOsmUpcomingClient>();
        var controller = CreateController(upcoming);

        Assert.That(await controller.Get("event", "20", "https://evil.example", CancellationToken.None), Is.InstanceOf<BadRequestResult>());
        Assert.That(await controller.Get("event", "../20", "https://scouts.example", CancellationToken.None), Is.InstanceOf<BadRequestResult>());
        Assert.That(await controller.Get("event", "20", "https://scouts.example/path", CancellationToken.None), Is.InstanceOf<BadRequestResult>());
        Assert.That(await controller.Get("event", "20", "https://scouts.example", CancellationToken.None), Is.InstanceOf<NotFoundResult>());
        await upcoming.Received(1).FindUpcomingAsync("event", "20", Arg.Any<CancellationToken>());
    }

    [TestCase("https://apps.programx.co.uk")]
    [TestCase("https://zealous-coast-09063a10f.5.azurestaticapps.net")]
    public async Task AcceptsConfiguredFrontendOriginsForSharePreviews(string origin)
    {
        var upcoming = Substitute.For<IOsmUpcomingClient>();
        upcoming.FindUpcomingAsync("event", "20", Arg.Any<CancellationToken>()).Returns(
            new UpcomingScoutsActivity("20", "event", "Camp", new DateOnly(2099, 1, 1),
                null, null, null, null, null));
        var controller = CreateController(upcoming,
            "https://zealous-coast-09063a10f.5.azurestaticapps.net, https://apps.programx.co.uk");

        var result = (ContentResult)await controller.Get("event", "20", origin, CancellationToken.None);

        Assert.That(result.Content, Does.Contain($"{origin}/scouts/upcoming/event/20"));
        Assert.That(await controller.Get("event", "20", "https://example.com", CancellationToken.None),
            Is.InstanceOf<BadRequestResult>());
    }

    [Test]
    public async Task PropagatesUpstreamFailure()
    {
        var upcoming = Substitute.For<IOsmUpcomingClient>();
        upcoming.FindUpcomingAsync("event", "20", Arg.Any<CancellationToken>()).Returns<Task<UpcomingScoutsActivity?>>(
            _ => throw new OsmTokenException(StatusCodes.Status503ServiceUnavailable));
        var controller = CreateController(upcoming);
        var result = (ContentResult)await controller.Get("event", "20", "https://scouts.example", CancellationToken.None);
        Assert.That(result.StatusCode, Is.EqualTo(503));
        Assert.That(result.Content, Does.Contain("unavailable"));
    }

    private static ScoutsShareController CreateController(IOsmUpcomingClient upcoming, string origins = "https://scouts.example")
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Frontend:Origins"] = origins
        }).Build();
        var context = new DefaultHttpContext();
        context.Request.Host = new HostString("api.example");
        context.Request.Path = "/api/scouts/share/event/20";
        return new ScoutsShareController(upcoming, configuration)
        {
            ControllerContext = new ControllerContext { HttpContext = context }
        };
    }
}
