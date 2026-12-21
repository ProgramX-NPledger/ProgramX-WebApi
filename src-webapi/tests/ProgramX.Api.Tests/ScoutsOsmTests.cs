using NUnit.Framework;
using ProgramX.Api.Scouts;

namespace ProgramX.Api.Tests;

[TestFixture]
public sealed class ScoutsOsmTests
{
    [Test]
    public async Task FixtureReturnsApprovedActivitiesInStartOrder()
    {
        var client = new FixtureScoutsOsmClient();
        var activities = await client.GetActivitiesAsync(null, null, CancellationToken.None);

        Assert.That(activities.Select(x => x.Id), Is.EqualTo(new[] { "demo-first-aid", "winter-camp" }));
        Assert.That(activities.All(x => x.Attachments.Count > 0), Is.True);
    }

    [Test]
    public async Task UnknownActivityAndAttachmentAreNotReturned()
    {
        var client = new FixtureScoutsOsmClient();

        Assert.That(await client.GetActivityAsync("meeting", "unknown", CancellationToken.None), Is.Null);
        Assert.That(await client.GetAttachmentAsync("meeting", "demo-first-aid", "unknown", CancellationToken.None), Is.Null);
    }

    [Test]
    public async Task RangeFilterReturnsMatchingActivityOnly()
    {
        var client = new FixtureScoutsOsmClient();
        var from = new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var activities = await client.GetActivitiesAsync(from, null, CancellationToken.None);

        Assert.That(activities.Select(x => x.Id), Is.EqualTo(new[] { "winter-camp" }));
    }
}
