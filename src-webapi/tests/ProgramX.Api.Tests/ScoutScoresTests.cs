using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using ProgramX.Api.Osm;
using ProgramX.Api.ScoutScores;
using ProgramX.Contract;
using ProgramX.Data;
using ProgramX.Domain;
using ProgramX.Model;
using System.Security.Claims;

namespace ProgramX.Api.Tests;

[TestFixture]
public sealed class ScoutScoresTests
{
    [Test]
    public void ScoreControllerKeepsDashboardPublicAndManagementScoutingOnly()
    {
        var controller = typeof(ScoutScoresController);
        var publicActions = new[] { nameof(ScoutScoresController.GetTerms), nameof(ScoutScoresController.GetReasons), nameof(ScoutScoresController.GetDashboard) };
        var protectedActions = new[]
        {
            nameof(ScoutScoresController.GetManagement),
            nameof(ScoutScoresController.GetManagementById),
            nameof(ScoutScoresController.GetMembers),
            nameof(ScoutScoresController.Add),
            nameof(ScoutScoresController.PreviewImport),
            nameof(ScoutScoresController.CommitImport),
            nameof(ScoutScoresController.PreviewAttendance),
            nameof(ScoutScoresController.CommitAttendance),
            nameof(ScoutScoresController.Delete),
            nameof(ScoutScoresController.BulkDelete),
            nameof(ScoutScoresController.ToggleDisplayed)
        };

        Assert.Multiple(() =>
        {
            foreach (var action in publicActions)
                Assert.That(controller.GetMethod(action)?.GetCustomAttributes(typeof(AllowAnonymousAttribute), false), Is.Not.Empty, action);
            foreach (var action in protectedActions)
            {
                var authorization = controller.GetMethod(action)?.GetCustomAttributes(typeof(AuthorizeAttribute), false)
                    .Cast<AuthorizeAttribute>().SingleOrDefault();
                Assert.That(authorization?.Policy, Is.EqualTo(ProgramXConstants.ScoutingRole), action);
            }
        });
    }

    [Test]
    public async Task AttendanceMarkedNoOrAbsentIsPreviewedButNeverScored()
    {
        var options = new DbContextOptionsBuilder<ProgramXDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new ProgramXDbContext(options);
        var date = new DateOnly(2026, 12, 21);
        var term = new OsmScoreTerm("1", "Term", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31));
        var absent = new OsmScoreMember("1", "Absent Member", "1", "Foxes");
        var present = new OsmScoreMember("2", "Present Member", "1", "Foxes");
        var no = new OsmScoreMember("3", "No Member", "1", "Foxes");
        var unmarked = new OsmScoreMember("4", "Unmarked Member", "1", "Foxes");
        var osm = Substitute.For<IOsmScoreDirectoryClient>();
        osm.GetTermsAsync(Arg.Any<CancellationToken>()).Returns(new[] { term });
        osm.GetAttendanceAsync(term, date, Arg.Any<CancellationToken>()).Returns(
            new[] { new OsmScoreAttendance(absent, "Absent"), new OsmScoreAttendance(present, "Yes"),
                new OsmScoreAttendance(no, "No"), new OsmScoreAttendance(unmarked, null) });
        var service = new ScoutScoresService(new ScoutScoreRepository(db), osm, TimeProvider.System);

        var preview = await service.PreviewAttendanceAsync(date, CancellationToken.None);
        Assert.That(preview.Rows.Single(row => row.MemberId == "1").Present, Is.Null);
        Assert.That(preview.Rows.Single(row => row.MemberId == "3").Present, Is.Null);
        Assert.That(preview.Rows.Single(row => row.MemberId == "3").Mark, Is.EqualTo("No"));
        osm.GetAttendanceAsync(term, date, Arg.Any<CancellationToken>()).Returns(
            new[] { new OsmScoreAttendance(absent, "Absent"), new OsmScoreAttendance(present, "Yes"),
                new OsmScoreAttendance(no, "Absent"), new OsmScoreAttendance(unmarked, null) });
        await Assert.ThrowsAsync<ScoutScoreValidationException>(() =>
            service.CommitAttendanceAsync(new CommitScoutAttendanceRequest(date, preview.Revision), Guid.NewGuid(), CancellationToken.None));
        osm.GetAttendanceAsync(term, date, Arg.Any<CancellationToken>()).Returns(
            new[] { new OsmScoreAttendance(absent, "Absent"), new OsmScoreAttendance(present, "Yes"),
                new OsmScoreAttendance(no, "No"), new OsmScoreAttendance(unmarked, null) });
        var result = await service.CommitAttendanceAsync(new CommitScoutAttendanceRequest(date, preview.Revision), Guid.NewGuid(), CancellationToken.None);
        Assert.That(result, Is.EqualTo(new ScoutScoreImportResultDto(2, 2)));
        Assert.That((await db.ScoutScores.OrderBy(score => score.MemberId).ToArrayAsync()).Select(score => (score.MemberId, score.ScoreValue)),
            Is.EqualTo(new[] { ("2", 1), ("4", -1) }));
    }

    [Test]
    public async Task AttendanceRequiresPreviewAndSkipsExistingScores()
    {
        var options = new DbContextOptionsBuilder<ProgramXDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new ProgramXDbContext(options);
        var date = new DateOnly(2026, 12, 21);
        var term = new OsmScoreTerm("1", "Term", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31));
        var first = new OsmScoreMember("1", "One", "1", "Foxes");
        var second = new OsmScoreMember("2", "Two", "1", "Foxes");
        var osm = Substitute.For<IOsmScoreDirectoryClient>();
        osm.GetTermsAsync(Arg.Any<CancellationToken>()).Returns(new[] { term });
        osm.GetAttendanceAsync(term, date, Arg.Any<CancellationToken>()).Returns(
            new[] { new OsmScoreAttendance(first, "Yes"), new OsmScoreAttendance(second, null) });
        var service = new ScoutScoresService(new ScoutScoreRepository(db), osm,
            new FixedClock(new DateTimeOffset(2026, 12, 28, 12, 0, 0, TimeSpan.Zero)));
        var user = Guid.NewGuid();

        var preview = await service.PreviewAttendanceAsync(date, CancellationToken.None);
        Assert.That(await db.ScoutScores.CountAsync(), Is.Zero);
        osm.GetAttendanceAsync(term, date.AddDays(1), Arg.Any<CancellationToken>()).Returns(
            new[] { new OsmScoreAttendance(first, "Yes"), new OsmScoreAttendance(second, null) });
        await Assert.ThrowsAsync<ScoutScoreValidationException>(() =>
            service.CommitAttendanceAsync(new CommitScoutAttendanceRequest(date.AddDays(1), preview.Revision), user, CancellationToken.None));
        osm.GetAttendanceAsync(term, date, Arg.Any<CancellationToken>()).Returns(
            new[] { new OsmScoreAttendance(first, null), new OsmScoreAttendance(second, null) });
        await Assert.ThrowsAsync<ScoutScoreValidationException>(() =>
            service.CommitAttendanceAsync(new CommitScoutAttendanceRequest(date, preview.Revision), user, CancellationToken.None));
        osm.GetAttendanceAsync(term, date, Arg.Any<CancellationToken>()).Returns(
            new[] { new OsmScoreAttendance(first, "Yes"), new OsmScoreAttendance(second, null) });
        Assert.That(await db.ScoutScores.CountAsync(), Is.Zero);
        var result = await service.CommitAttendanceAsync(new CommitScoutAttendanceRequest(date, preview.Revision), user, CancellationToken.None);
        Assert.That(result.CreatedCount, Is.EqualTo(2));
        Assert.That((await db.ScoutScores.OrderBy(s => s.MemberId).ToArrayAsync()).Select(s => (s.MemberId, s.ScoreValue)),
            Is.EqualTo(new[] { ("1", 1), ("2", -1) }));
        await Assert.ThrowsAsync<ScoutScoreValidationException>(() =>
            service.CommitAttendanceAsync(new CommitScoutAttendanceRequest(date, preview.Revision), user, CancellationToken.None));
        var repeated = await service.PreviewAttendanceAsync(date, CancellationToken.None);
        Assert.That(repeated.Rows.All(row => row.AlreadyScored), Is.True);
        var skipped = await service.CommitAttendanceAsync(new CommitScoutAttendanceRequest(date, repeated.Revision), user, CancellationToken.None);
        Assert.That(skipped, Is.EqualTo(new ScoutScoreImportResultDto(0, 2)));
        Assert.That(await db.ScoutScores.CountAsync(), Is.EqualTo(2));

        var futureDate = new DateOnly(2026, 12, 29);
        osm.GetAttendanceAsync(term, futureDate, Arg.Any<CancellationToken>()).Returns(
            new[] { new OsmScoreAttendance(first, "Yes") });
        var futurePreview = await service.PreviewAttendanceAsync(futureDate, CancellationToken.None);
        var futureResult = await service.CommitAttendanceAsync(
            new CommitScoutAttendanceRequest(futureDate, futurePreview.Revision), user, CancellationToken.None);
        Assert.That(futureResult.CreatedCount, Is.EqualTo(1));
        Assert.That(await db.ScoutScores.CountAsync(score => score.ScoreDate == futureDate), Is.EqualTo(1));
    }

    [Test]
    public async Task ScoutingAuthorizationAcceptsCurrentRoleMembershipWithoutJwtRoleClaim()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<ProgramXDbContext>(options =>
            options.UseInMemoryDatabase(Guid.NewGuid().ToString()));
        services.AddIdentityCore<Account>()
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<ProgramXDbContext>();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<Account>>();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        var account = new Account
        {
            Id = Guid.NewGuid(),
            UserName = "score-manager",
            Email = "score-manager@example.test",
            Status = ProgramXConstants.ActiveStatus
        };
        Assert.That((await users.CreateAsync(account)).Succeeded, Is.True);
        Assert.That((await roles.CreateAsync(new IdentityRole<Guid>(ProgramXConstants.ScoutingRole))).Succeeded, Is.True);
        Assert.That((await users.AddToRoleAsync(account, ProgramXConstants.ScoutingRole)).Succeeded, Is.True);

        var requirement = new ScoutingRoleRequirement();
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, account.Id.ToString())],
            authenticationType: "test"));
        var authorization = new AuthorizationHandlerContext([requirement], principal, resource: null);
        await new ScoutingRoleAuthorizationHandler(users).HandleAsync(authorization);

        Assert.That(authorization.HasSucceeded, Is.True);

        var unauthorizedAccount = new Account
        {
            Id = Guid.NewGuid(),
            UserName = "other-user",
            Email = "other-user@example.test",
            Status = ProgramXConstants.ActiveStatus
        };
        Assert.That((await users.CreateAsync(unauthorizedAccount)).Succeeded, Is.True);
        var unauthorizedPrincipal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, unauthorizedAccount.Id.ToString())],
            authenticationType: "test"));
        var unauthorized = new AuthorizationHandlerContext([requirement], unauthorizedPrincipal, resource: null);
        await new ScoutingRoleAuthorizationHandler(users).HandleAsync(unauthorized);

        Assert.That(unauthorized.HasSucceeded, Is.False);
    }

    [Test]
    public async Task MemberAccessDeniedResponseExplainsTheRequiredOsmPermission()
    {
        var scores = Substitute.For<IScoutScoresService>();
        scores.GetMembersAsync(Arg.Any<CancellationToken>())
            .Returns<Task<IReadOnlyList<ScoutScoreMemberDto>>>(_ => throw new OsmTokenException(StatusCodes.Status403Forbidden));
        var controller = new ScoutScoresController(scores, NullLogger<ScoutScoresController>.Instance, Substitute.For<IAuthorizationService>())
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var result = (ObjectResult)await controller.GetMembers(CancellationToken.None);
        var error = (ErrorEnvelope)result.Value!;

        Assert.That(result.StatusCode, Is.EqualTo(StatusCodes.Status503ServiceUnavailable));
        Assert.That(error.Error.Message, Does.Contain("section:member:read"));
    }

    [Test]
    public async Task AttendanceAccessDeniedResponseIdentifiesAttendancePermission()
    {
        var scores = Substitute.For<IScoutScoresService>();
        scores.PreviewAttendanceAsync(Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns<Task<ScoutAttendancePreviewDto>>(_ => throw new OsmTokenException(StatusCodes.Status403Forbidden));
        var controller = new ScoutScoresController(scores, NullLogger<ScoutScoresController>.Instance, Substitute.For<IAuthorizationService>())
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var result = (ObjectResult)await controller.PreviewAttendance(new DateOnly(2026, 12, 21), CancellationToken.None);
        var error = (ErrorEnvelope)result.Value!;
        Assert.That(result.StatusCode, Is.EqualTo(StatusCodes.Status503ServiceUnavailable));
        Assert.That(error.Error.Message, Does.Contain("section:attendance:read"));
    }

    [Test]
    public async Task MemberFailureResponseIncludesSafeOsmDiagnostic()
    {
        var scores = Substitute.For<IScoutScoresService>();
        scores.GetMembersAsync(Arg.Any<CancellationToken>())
            .Returns<Task<IReadOnlyList<ScoutScoreMemberDto>>>(_ =>
                throw new OsmTokenException(StatusCodes.Status502BadGateway, failureReason: "invalid_member_response"));
        var controller = new ScoutScoresController(scores, NullLogger<ScoutScoresController>.Instance, Substitute.For<IAuthorizationService>())
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var result = (ObjectResult)await controller.GetMembers(CancellationToken.None);
        var error = (ErrorEnvelope)result.Value!;

        Assert.That(error.Error.Message, Does.Contain("invalid_member_response"));
    }

    [Test]
    public void FixedReasonCatalogueHasUniqueIdsAndSignedValues()
    {
        Assert.That(ScoutScoreRules.Reasons.Select(reason => reason.Id).Distinct(StringComparer.Ordinal).Count(),
            Is.EqualTo(ScoutScoreRules.Reasons.Count));
        Assert.That(ScoutScoreRules.Reasons.All(reason => reason.Score is -1 or 1), Is.True);
        Assert.That(ScoutScoreRules.Reasons.Where(reason => reason.Name == "Scouting Value: Respect").Select(reason => reason.Score).Order(), Is.EqualTo(new[] { -1, 1 }));
    }

    [Test]
    public async Task DashboardAggregatesPatrolScoresByTermAndOmitsMemberIdentity()
    {
        var repository = Substitute.For<IScoutScoreRepository>();
        var osm = Substitute.For<IOsmScoreDirectoryClient>();
        var term = new OsmScoreTerm("term-1", "Winter term", new DateOnly(2026, 12, 1), new DateOnly(2027, 1, 2));
        IReadOnlyList<OsmScoreTerm> terms = [term];
        osm.GetTermsAsync(Arg.Any<CancellationToken>()).Returns(terms);
        IReadOnlyList<ScoutScore> ledger =
        [
            Score(new DateOnly(2026, 12, 23), -1, "did-not-attend"),
            Score(new DateOnly(2026, 12, 28), 1, "attended-session"),
            Score(new DateOnly(2027, 1, 2), 1, "won-game")
        ];
        repository.GetPublicByTermAsync("term-1", Arg.Any<CancellationToken>()).Returns(ledger);
        var service = new ScoutScoresService(repository, osm, new FixedClock(new DateTimeOffset(2026, 12, 28, 12, 0, 0, TimeSpan.Zero)));

        var result = await service.GetDashboardAsync("term-1", CancellationToken.None);

        Assert.That(result, Is.Not.Null);
        var patrol = result!.Patrols.Single();
        Assert.Multiple(() =>
        {
            Assert.That(patrol.CurrentTotal, Is.Zero);
            Assert.That(patrol.WeeklyDifference, Is.EqualTo(3));
            Assert.That(patrol.CurrentWeekScores, Has.Count.EqualTo(2));
            Assert.That(result.Series.Single().Points.Single(point => point.Date.Day == 28).Total, Is.Zero);
            Assert.That(result.Series.Single().Points[^1].Total, Is.EqualTo(1));
            Assert.That(result.ActivityWeek.IsCurrentWeek, Is.True);
            Assert.That(result.ActivityWeek.StartDate, Is.EqualTo(new DateTimeOffset(2026, 12, 28, 0, 0, 0, TimeSpan.Zero)));
            Assert.That(result.ActivityWeek.EndDate, Is.EqualTo(new DateTimeOffset(2027, 1, 3, 0, 0, 0, TimeSpan.Zero)));
            Assert.That(result.ActivityWeek.Scores.Select(item => item.Date.Day), Is.EqualTo(new[] { 2, 28 }));
        });
        var serialized = System.Text.Json.JsonSerializer.Serialize(result);
        Assert.That(serialized, Does.Not.Contain("internal-member"));
        Assert.That(serialized, Does.Not.Contain("member-name"));
    }

    [TestCase("Wolves APL")]
    [TestCase("Wolves PL")]
    public async Task DashboardRemovesPatrolLeaderSuffixFromExistingScoreSnapshots(string patrolName)
    {
        var repository = Substitute.For<IScoutScoreRepository>();
        var osm = Substitute.For<IOsmScoreDirectoryClient>();
        osm.GetTermsAsync(Arg.Any<CancellationToken>()).Returns(
            new[] { new OsmScoreTerm("term-1", "Term", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31)) });
        var score = Score(new DateOnly(2026, 12, 28), 1, "won-game");
        score.PatrolName = patrolName;
        repository.GetPublicByTermAsync("term-1", Arg.Any<CancellationToken>()).Returns(new[] { score });
        var service = new ScoutScoresService(repository, osm, new FixedClock(new DateTimeOffset(2026, 12, 28, 12, 0, 0, TimeSpan.Zero)));

        var result = await service.GetDashboardAsync("term-1", CancellationToken.None);

        Assert.That(result!.Patrols.Single().PatrolName, Is.EqualTo("Wolves"));
        Assert.That(result.Series.Single().PatrolName, Is.EqualTo("Wolves"));
        Assert.That(score.PatrolName, Is.EqualTo(patrolName));
    }

    [Test]
    public async Task DashboardCountsUndisplayedWeeksWithoutExposingHiddenScoresAndIdentifiesObservedPoints()
    {
        var options = new DbContextOptionsBuilder<ProgramXDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new ProgramXDbContext(options);
        ScoutScore Entry(int day, int value, bool displayed = true, bool deleted = false)
        {
            var score = Score(new DateOnly(2026, 12, day), value, "won-game", displayed, deleted);
            if (!displayed)
                score.ReasonName = "hidden-reason";
            return score;
        }
        var otherTerm = Entry(28, 1, displayed: false);
        otherTerm.TermId = "other";
        var hiddenOnly = Entry(28, 1, displayed: false);
        hiddenOnly.TermId = "hidden-only";
        db.ScoutScores.AddRange(
            Entry(1, 1), Entry(15, 1), Entry(15, -1),
            Entry(2, 1, displayed: false), Entry(3, -1, displayed: false),
            Entry(8, 1, displayed: false), Entry(22, 1, displayed: false, deleted: true),
            otherTerm, hiddenOnly);
        await db.SaveChangesAsync();
        var osm = Substitute.For<IOsmScoreDirectoryClient>();
        osm.GetTermsAsync(Arg.Any<CancellationToken>()).Returns(new[]
        {
            new OsmScoreTerm("term-1", "Term", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31)),
            new OsmScoreTerm("hidden-only", "Hidden only", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31))
        });
        var service = new ScoutScoresService(new ScoutScoreRepository(db), osm,
            new FixedClock(new DateTimeOffset(2026, 12, 28, 12, 0, 0, TimeSpan.Zero)));

        var dashboard = await service.GetDashboardAsync("term-1", CancellationToken.None);
        var hiddenOnlyDashboard = await service.GetDashboardAsync("hidden-only", CancellationToken.None);

        Assert.That(dashboard!.UndisplayedWeeks.Count, Is.EqualTo(2));
        Assert.That(dashboard.UndisplayedWeeks.MostRecentDisplayedWeekStart, Is.EqualTo(new DateTimeOffset(2026, 12, 14, 0, 0, 0, TimeSpan.Zero)));
        Assert.That(dashboard.UndisplayedWeeks.MostRecentDisplayedWeekEnd, Is.EqualTo(new DateTimeOffset(2026, 12, 20, 0, 0, 0, TimeSpan.Zero)));
        Assert.That(dashboard.Series.Single().ObservedPoints.Select(point => point.Date.Day), Is.EqualTo(new[] { 1, 15 }));
        Assert.That(dashboard.Series.Single().ObservedPoints.Select(point => point.Total), Is.EqualTo(new[] { 1, 1 }));
        Assert.That(hiddenOnlyDashboard!.UndisplayedWeeks.Count, Is.EqualTo(1));
        Assert.That(hiddenOnlyDashboard.UndisplayedWeeks.MostRecentDisplayedWeekStart, Is.Null);
        Assert.That(hiddenOnlyDashboard.UndisplayedWeeks.MostRecentDisplayedWeekEnd, Is.Null);
        Assert.That(hiddenOnlyDashboard.Series, Is.Empty);
        var serialized = System.Text.Json.JsonSerializer.Serialize(dashboard);
        Assert.That(serialized, Does.Not.Contain("hidden-reason"));
        Assert.That(serialized, Does.Not.Contain("internal-member"));

        var managerDashboard = await service.GetDashboardAsync("term-1", CancellationToken.None, includeUndisplayed: true);

        Assert.That(dashboard.IncludesUndisplayed, Is.False);
        Assert.That(managerDashboard!.IncludesUndisplayed, Is.True);
        Assert.That(managerDashboard.Series.Single().ObservedPoints.Select(point => point.Date.Day), Is.EqualTo(new[] { 1, 2, 3, 8, 15 }));
        Assert.That(managerDashboard.UndisplayedWeeks, Is.EqualTo(dashboard.UndisplayedWeeks));
    }

    [Test]
    public async Task DashboardPreviousWeekUsesEachPatrolsLatestScoreAndPublicScoresInSelectedTerm()
    {
        var options = new DbContextOptionsBuilder<ProgramXDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new ProgramXDbContext(options);
        ScoutScore Entry(int day, string patrol, int value, bool displayed = true, bool deleted = false)
        {
            var score = Score(new DateOnly(2026, 12, day), value, "won-game", displayed, deleted);
            score.PatrolId = patrol;
            score.PatrolName = patrol + " PL";
            score.Details = "private-note";
            return score;
        }
        var otherTerm = Entry(12, "Wolves", 1);
        otherTerm.TermId = "term-2";
        otherTerm.ReasonName = "Other term";
        db.ScoutScores.AddRange(
            Entry(15, "Wolves", 1), Entry(13, "Wolves", -1), Entry(7, "Wolves", 1),
            Entry(6, "Wolves", 1), Entry(10, "Wolves", 1, displayed: false),
            Entry(11, "Wolves", 1, deleted: true),
            Entry(23, "Beavers", 1), Entry(20, "Beavers", 1), Entry(14, "Beavers", -1),
            otherTerm);
        await db.SaveChangesAsync();
        var osm = Substitute.For<IOsmScoreDirectoryClient>();
        osm.GetTermsAsync(Arg.Any<CancellationToken>()).Returns(new[]
        {
            new OsmScoreTerm("term-1", "Winter term", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31)),
            new OsmScoreTerm("term-2", "Other term", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31))
        });
        var service = new ScoutScoresService(new ScoutScoreRepository(db), osm,
            new FixedClock(new DateTimeOffset(2026, 12, 28, 12, 0, 0, TimeSpan.Zero)));

        var dashboard = await service.GetDashboardAsync("term-1", CancellationToken.None);
        var otherDashboard = await service.GetDashboardAsync("term-2", CancellationToken.None);

        var wolves = dashboard!.Patrols.Single(patrol => patrol.PatrolName == "Wolves");
        var beavers = dashboard.Patrols.Single(patrol => patrol.PatrolName == "Beavers");
        Assert.That(wolves.LatestScoringWeek.StartDate.Day, Is.EqualTo(14));
        Assert.That(wolves.LatestScoringWeek.PreviousStartDate.Day, Is.EqualTo(7));
        Assert.That(wolves.LatestScoringWeek.PreviousEndDate.Day, Is.EqualTo(13));
        Assert.That(wolves.LatestScoringWeek.Difference, Is.EqualTo(1));
        Assert.That(beavers.LatestScoringWeek.StartDate.Day, Is.EqualTo(21));
        Assert.That(beavers.LatestScoringWeek.PreviousStartDate.Day, Is.EqualTo(14));
        Assert.That(beavers.LatestScoringWeek.PreviousEndDate.Day, Is.EqualTo(20));
        Assert.That(beavers.LatestScoringWeek.Difference, Is.EqualTo(1));
        Assert.That(dashboard.PreviousWeekActivity.Select(item => item.Date.Day), Is.EqualTo(new[] { 20, 14, 13, 7 }));
        Assert.That(dashboard.PreviousWeekActivity.Select(item => item.Score), Is.EqualTo(new[] { 1, -1, -1, 1 }));
        Assert.That(dashboard.PreviousWeekActivity.Select(item => item.PatrolName),
            Is.EqualTo(new[] { "Beavers", "Beavers", "Wolves", "Wolves" }));
        Assert.That(otherDashboard!.PreviousWeekActivity, Is.Empty);
        Assert.That(dashboard.ActivityWeek.IsCurrentWeek, Is.True);
        Assert.That(dashboard.ActivityWeek.Scores, Is.Empty);
        var serialized = System.Text.Json.JsonSerializer.Serialize(dashboard);
        Assert.That(serialized, Does.Not.Contain("internal-member"));
        Assert.That(serialized, Does.Not.Contain("private-note"));
        Assert.That(serialized, Does.Not.Contain("Other term"));
    }

    [Test]
    public async Task DashboardActivityUsesLatestPublicScoringWeekAcrossPatrolsForPastTerm()
    {
        var options = new DbContextOptionsBuilder<ProgramXDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new ProgramXDbContext(options);
        ScoutScore Entry(int day, string patrol, bool displayed = true, bool deleted = false)
        {
            var score = Score(new DateOnly(2026, 12, day), 1, "won-game", displayed, deleted);
            score.PatrolId = patrol;
            score.PatrolName = patrol + " PL";
            score.Details = "private-note";
            return score;
        }
        var otherTerm = Entry(25, "Other");
        otherTerm.TermId = "other";
        db.ScoutScores.AddRange(
            Entry(20, "Wolves"), Entry(21, "Wolves"), Entry(23, "Beavers"),
            Entry(29, "Wolves", displayed: false), Entry(30, "Wolves", deleted: true), otherTerm);
        await db.SaveChangesAsync();
        var osm = Substitute.For<IOsmScoreDirectoryClient>();
        osm.GetTermsAsync(Arg.Any<CancellationToken>()).Returns(new[]
        {
            new OsmScoreTerm("term-1", "Past term", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31)),
            new OsmScoreTerm("empty", "Empty term", new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30))
        });
        var service = new ScoutScoresService(new ScoutScoreRepository(db), osm,
            new FixedClock(new DateTimeOffset(2027, 1, 5, 12, 0, 0, TimeSpan.Zero)));

        var dashboard = await service.GetDashboardAsync("term-1", CancellationToken.None);
        var empty = await service.GetDashboardAsync("empty", CancellationToken.None);

        Assert.That(dashboard!.ActivityWeek.IsCurrentWeek, Is.False);
        Assert.That(dashboard.ActivityWeek.StartDate, Is.EqualTo(new DateTimeOffset(2026, 12, 21, 0, 0, 0, TimeSpan.Zero)));
        Assert.That(dashboard.ActivityWeek.EndDate, Is.EqualTo(new DateTimeOffset(2026, 12, 27, 0, 0, 0, TimeSpan.Zero)));
        Assert.That(dashboard.ActivityWeek.Scores.Select(item => item.Date.Day), Is.EqualTo(new[] { 23, 21 }));
        Assert.That(dashboard.ActivityWeek.Scores.Select(item => item.PatrolName), Is.EqualTo(new[] { "Beavers", "Wolves" }));
        Assert.That(empty!.ActivityWeek.StartDate, Is.Null);
        Assert.That(empty.ActivityWeek.EndDate, Is.Null);
        Assert.That(empty.ActivityWeek.Scores, Is.Empty);
        var serialized = System.Text.Json.JsonSerializer.Serialize(dashboard.ActivityWeek);
        Assert.That(serialized, Does.Not.Contain("internal-member"));
        Assert.That(serialized, Does.Not.Contain("private-note"));
    }

    [TestCase(1, 1, 1)]
    [TestCase(9999, 12, 31)]
    public async Task DashboardHandlesScoringWeeksAtDateLimits(int year, int month, int day)
    {
        var date = new DateOnly(year, month, day);
        var repository = Substitute.For<IScoutScoreRepository>();
        repository.GetPublicByTermAsync("term-1", Arg.Any<CancellationToken>()).Returns(new[] { Score(date, 1, "won-game") });
        var osm = Substitute.For<IOsmScoreDirectoryClient>();
        osm.GetTermsAsync(Arg.Any<CancellationToken>()).Returns(new[] { new OsmScoreTerm("term-1", "Term", date, date) });
        var service = new ScoutScoresService(repository, osm, new FixedClock(new DateTimeOffset(2026, 12, 28, 0, 0, 0, TimeSpan.Zero)));

        var dashboard = await service.GetDashboardAsync("term-1", CancellationToken.None);

        Assert.That(dashboard!.Patrols.Single().LatestScoringWeek.Scores, Has.Count.EqualTo(1));
        Assert.That(dashboard.PreviousWeekActivity, Is.Empty);
    }

    [Test]
    public void CsvParserPreservesQuotedFieldsAndRepeatedRows()
    {
        var rows = ScoutScoreCsvParser.Parse(
            "Date,Member,Reason,Notes\r\n12/01/2026,\"Scout, Example\",Won game,\"Said \"\"well done\"\"\"\r\n12/01/2026,\"Scout, Example\",Won game,Repeat\r\n");

        Assert.That(rows, Has.Count.EqualTo(2));
        Assert.Multiple(() =>
        {
            Assert.That(rows[0].Member, Is.EqualTo("Scout, Example"));
            Assert.That(rows[0].Details, Is.EqualTo("Said \"well done\""));
            Assert.That(rows[1].Member, Is.EqualTo(rows[0].Member));
        });
    }

    [Test]
    public void CsvParserRejectsUnterminatedQuotedFields()
    {
        Assert.That(
            () => ScoutScoreCsvParser.Parse("Date,Member,Reason,Notes\n12/01/2026,\"Scout,Won game,"),
            Throws.TypeOf<ScoutScoreValidationException>());
    }

    [Test]
    public async Task ImportPreviewIdentifiesOnlyUnmatchedNamedMembersAsSkippable()
    {
        var osm = Substitute.For<IOsmScoreDirectoryClient>();
        IReadOnlyList<OsmScoreMember> members =
        [
            new("member-1", "Example Scout", "patrol-1", "Beavers"),
            new("member-2", "Duplicate Scout", "patrol-1", "Beavers"),
            new("member-3", "Duplicate Scout", "patrol-1", "Beavers")
        ];
        osm.GetMembersAsync(Arg.Any<CancellationToken>()).Returns(members);
        var service = new ScoutScoresService(Substitute.For<IScoutScoreRepository>(), osm, TimeProvider.System);

        var preview = await service.PreviewImportAsync(
            "Date,Member,Reason,Notes\n" +
            "12/01/2026,Example Scout,Won game,Good work\n" +
            "12/01/2026,Missing Scout,Won game,\n" +
            "12/01/2026,Duplicate Scout,Won game,\n" +
            "12/01/2026,,Won game,\n", CancellationToken.None);

        Assert.That(preview.Rows.Select(row => row.MemberNotFound), Is.EqualTo(new[] { false, true, false, false }));
        Assert.That(preview.Rows[1].Errors, Does.Contain("Member did not match an active OSM Member."));
        Assert.That(preview.Rows[2].Errors, Does.Contain("Member matched more than one OSM Member."));
        Assert.That(preview.Rows[3].Errors, Does.Contain("Member is required."));
    }

    [Test]
    public async Task ImportSkipsMembersNoLongerInOsmAndPersistsRemainingRows()
    {
        var repository = Substitute.For<IScoutScoreRepository>();
        var osm = Substitute.For<IOsmScoreDirectoryClient>();
        IReadOnlyList<OsmScoreMember> members = [new("member-1", "Example Scout", "patrol-1", "Beavers")];
        osm.GetMembersAsync(Arg.Any<CancellationToken>()).Returns(members);
        osm.GetTermsAsync(Arg.Any<CancellationToken>()).Returns(Array.Empty<OsmScoreTerm>());
        var service = new ScoutScoresService(repository, osm, TimeProvider.System);
        var request = new CommitScoutScoreImportRequest(
        [
            new("missing-member", null, null, null),
            new("member-1", DateTimeOffset.Parse("2026-12-28T00:00:00Z"), "won-game", "Imported note")
        ]);

        var result = await service.CommitImportAsync(request, Guid.NewGuid(), CancellationToken.None);

        Assert.That(result.CreatedCount, Is.EqualTo(1));
        Assert.That(result.SkippedCount, Is.EqualTo(1));
        await repository.Received(1).AddRangeAsync(
            Arg.Is<IReadOnlyCollection<ScoutScore>>(items =>
                items.Count == 1 && items.Single().MemberId == "member-1" && items.Single().Details == "Imported note"),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task ImportRejectsAnEntirelyMissingMemberSetWithoutPersisting()
    {
        var repository = Substitute.For<IScoutScoreRepository>();
        var osm = Substitute.For<IOsmScoreDirectoryClient>();
        osm.GetMembersAsync(Arg.Any<CancellationToken>()).Returns(Array.Empty<OsmScoreMember>());
        osm.GetTermsAsync(Arg.Any<CancellationToken>()).Returns(Array.Empty<OsmScoreTerm>());
        var service = new ScoutScoresService(repository, osm, TimeProvider.System);
        var request = new CommitScoutScoreImportRequest(
            [new("missing-member", DateTimeOffset.Parse("2026-12-28T00:00:00Z"), "won-game", null)]);

        Assert.That(async () => await service.CommitImportAsync(request, Guid.NewGuid(), CancellationToken.None),
            Throws.TypeOf<ScoutScoreValidationException>());
        await repository.DidNotReceive().AddRangeAsync(
            Arg.Any<IReadOnlyCollection<ScoutScore>>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task ImportDoesNotPersistAnyRowsWhenOneRowIsInvalid()
    {
        var repository = Substitute.For<IScoutScoreRepository>();
        var osm = Substitute.For<IOsmScoreDirectoryClient>();
        IReadOnlyList<OsmScoreMember> members = [new OsmScoreMember("member-1", "Synthetic Scout", "patrol-1", "Beavers")];
        IReadOnlyList<OsmScoreTerm> terms =
        [
            new("term-1", "Winter term", new DateOnly(2026, 12, 1), new DateOnly(2027, 3, 31))
        ];
        osm.GetMembersAsync(Arg.Any<CancellationToken>()).Returns(members);
        osm.GetTermsAsync(Arg.Any<CancellationToken>()).Returns(terms);
        var service = new ScoutScoresService(repository, osm, new FixedClock(DateTimeOffset.UtcNow));
        var request = new CommitScoutScoreImportRequest(
        [
            new ScoutScoreImportItemRequest("missing-member", null, null, null),
            new ScoutScoreImportItemRequest("member-1", DateTimeOffset.Parse("2026-12-28T00:00:00Z"), "won-game", null),
            new ScoutScoreImportItemRequest("member-1", DateTimeOffset.Parse("2026-12-28T00:00:00Z"), "unknown", null)
        ]);

        Assert.That(
            async () => await service.CommitImportAsync(request, Guid.NewGuid(), CancellationToken.None),
            Throws.TypeOf<ScoutScoreValidationException>());
        await repository.DidNotReceive().AddRangeAsync(
            Arg.Any<IReadOnlyCollection<ScoutScore>>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task PublicRepositoryExcludesHiddenAndSoftDeletedScores()
    {
        var options = new DbContextOptionsBuilder<ProgramXDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new ProgramXDbContext(options);
        db.ScoutScores.AddRange(
            Score(new DateOnly(2026, 12, 28), 1, "won-game"),
            Score(new DateOnly(2026, 12, 28), 1, "won-game", displayed: false),
            Score(new DateOnly(2026, 12, 28), 1, "won-game", deleted: true));
        await db.SaveChangesAsync();
        var repository = new ScoutScoreRepository(db);

        var publicScores = await repository.GetPublicByTermAsync("term-1", CancellationToken.None);

        Assert.That(publicScores, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task ToggleDisplayedInvertsMixedScoresAndChangesPublicVisibility()
    {
        var options = new DbContextOptionsBuilder<ProgramXDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new ProgramXDbContext(options);
        var displayed = Score(new DateOnly(2026, 12, 28), 1, "won-game");
        var hidden = Score(new DateOnly(2026, 12, 28), 1, "won-game", displayed: false);
        db.ScoutScores.AddRange(displayed, hidden);
        await db.SaveChangesAsync();
        var repository = new ScoutScoreRepository(db);
        var service = new ScoutScoresService(repository, Substitute.For<IOsmScoreDirectoryClient>(), TimeProvider.System);

        Assert.That(await service.ToggleDisplayedAsync([displayed.Id, hidden.Id, hidden.Id], CancellationToken.None), Is.True);
        Assert.Multiple(() =>
        {
            Assert.That(displayed.Displayed, Is.False);
            Assert.That(hidden.Displayed, Is.True);
        });
        Assert.That((await repository.GetPublicByTermAsync("term-1", CancellationToken.None)).Select(score => score.Id),
            Is.EqualTo(new[] { hidden.Id }));
    }

    [Test]
    public async Task ToggleDisplayedRejectsMissingOrDeletedScoresWithoutChangingAny()
    {
        var options = new DbContextOptionsBuilder<ProgramXDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new ProgramXDbContext(options);
        var active = Score(new DateOnly(2026, 12, 28), 1, "won-game");
        var deleted = Score(new DateOnly(2026, 12, 28), 1, "won-game", deleted: true);
        db.ScoutScores.AddRange(active, deleted);
        await db.SaveChangesAsync();
        var service = new ScoutScoresService(new ScoutScoreRepository(db), Substitute.For<IOsmScoreDirectoryClient>(), TimeProvider.System);

        Assert.That(await service.ToggleDisplayedAsync([active.Id, Guid.NewGuid()], CancellationToken.None), Is.False);
        Assert.That(await service.ToggleDisplayedAsync([active.Id, deleted.Id], CancellationToken.None), Is.False);
        Assert.That(active.Displayed, Is.True);
        Assert.That(deleted.Displayed, Is.True);
        await Assert.ThrowsAsync<ScoutScoreValidationException>(() => service.ToggleDisplayedAsync([], CancellationToken.None));
        await Assert.ThrowsAsync<ScoutScoreValidationException>(() =>
            service.ToggleDisplayedAsync(Enumerable.Range(0, 101).Select(_ => Guid.NewGuid()).ToArray(), CancellationToken.None));
    }

    [Test]
    public async Task ToggleDisplayedControllerReturnsCorrectStatuses()
    {
        var service = Substitute.For<IScoutScoresService>();
        var id = Guid.NewGuid();
        service.ToggleDisplayedAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(false, true);
        var controller = new ScoutScoresController(service, NullLogger<ScoutScoresController>.Instance, Substitute.For<IAuthorizationService>())
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var invalid = (ObjectResult)await controller.ToggleDisplayed(null, CancellationToken.None);
        var missing = (ObjectResult)await controller.ToggleDisplayed(new ToggleScoutScoresDisplayedRequest([id]), CancellationToken.None);
        var success = await controller.ToggleDisplayed(new ToggleScoutScoresDisplayedRequest([id]), CancellationToken.None);
        Assert.Multiple(() =>
        {
            Assert.That(invalid.StatusCode, Is.EqualTo(StatusCodes.Status400BadRequest));
            Assert.That(missing.StatusCode, Is.EqualTo(StatusCodes.Status404NotFound));
            Assert.That(success, Is.InstanceOf<NoContentResult>());
        });
    }

    private static ScoutScore Score(
        DateOnly date, int value, string reasonId, bool displayed = true, bool deleted = false) => new()
    {
        Id = Guid.NewGuid(),
        MemberId = "internal-member",
        PatrolId = "patrol-1",
        PatrolName = "Beavers",
        ScoreDate = date,
        EnteredAt = new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero),
        EnteredByUserId = Guid.NewGuid(),
        ReasonId = reasonId,
        ReasonName = "Synthetic reason",
        ScoreValue = value,
        Displayed = displayed,
        TermId = "term-1",
        TermName = "Winter term",
        IsDeleted = deleted
    };

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
