using NSubstitute;
using ProgramX.Domain.Scouts;

namespace ProgramX.Api.Tests;

public class ScoutsActivityServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 3, 1, 12, 0, 0, TimeSpan.Zero);

    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static ScoutsActivity Activity(string id, string type, DateTimeOffset startsAt) =>
        new(id, type, $"Title {id}", null, startsAt, null, null, null, null, null, null, null, []);

    private static (ScoutsActivityService Service, IScoutsContentSource Source) Create(params ScoutsActivity[] activities)
    {
        var source = Substitute.For<IScoutsContentSource>();
        source.ListActivitiesAsync(default, default, default).ReturnsForAnyArgs(activities);
        return (new ScoutsActivityService(source, new FixedTime(), TimeZoneInfo.Utc), source);
    }

    [Test]
    public async Task ListsNewestFirstWithStableTieBreaksAndDefaultRange()
    {
        var (service, source) = Create(
            Activity("2", "event", Now.AddDays(1)),
            Activity("1", "meeting", Now.AddDays(1)),
            Activity("3", "meeting", Now.AddDays(5)),
            Activity("4", "meeting", Now.AddDays(-200)));

        var page = await service.ListAsync(new ScoutsActivityQuery(null, null), default);

        Assert.That(page.Items.Select(x => x.Id), Is.EqualTo(new[] { "3", "2", "1" }));
        await source.Received(1).ListActivitiesAsync(Now.AddDays(-90), Now.AddDays(365), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task PagesAndReportsHasMore()
    {
        var (service, _) = Create(Enumerable.Range(1, 5).Select(i => Activity(i.ToString(), "meeting", Now.AddDays(i))).ToArray());

        var first = await service.ListAsync(new ScoutsActivityQuery(null, null, 0, 2), default);
        var last = await service.ListAsync(new ScoutsActivityQuery(null, null, 4, 2), default);

        Assert.That(first.Items, Has.Count.EqualTo(2));
        Assert.That(first.HasMore, Is.True);
        Assert.That(last.Items, Has.Count.EqualTo(1));
        Assert.That(last.HasMore, Is.False);
    }

    [TestCase(-1, 20)]
    [TestCase(0, 0)]
    [TestCase(0, 101)]
    public void RejectsInvalidPaging(int offset, int limit)
    {
        var (service, _) = Create();
        Assert.ThrowsAsync<ScoutsValidationException>(() => service.ListAsync(new ScoutsActivityQuery(null, null, offset, limit), default));
    }

    [Test]
    public void RejectsInvertedAndOversizedRanges()
    {
        var (service, _) = Create();
        Assert.ThrowsAsync<ScoutsValidationException>(() => service.ListAsync(new ScoutsActivityQuery(Now, Now.AddDays(-1)), default));
        Assert.ThrowsAsync<ScoutsValidationException>(() => service.ListAsync(new ScoutsActivityQuery(Now, Now.AddDays(732)), default));
    }

    [TestCase("other", "1")]
    [TestCase("meeting", "abc")]
    [TestCase("meeting", "../1")]
    public void RejectsInvalidReferencesBeforeCallingTheSource(string type, string id)
    {
        var (service, source) = Create();

        Assert.ThrowsAsync<ScoutsValidationException>(() => service.GetAsync(type, id, default));
        source.DidNotReceiveWithAnyArgs().GetActivityAsync(default!, default!, default);
    }
}
