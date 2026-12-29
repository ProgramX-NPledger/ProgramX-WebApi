using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using ProgramX.Api.Controllers;
using ProgramX.Contract;
using ProgramX.Data;
using ProgramX.Domain;
using ProgramX.Model;

namespace ProgramX.Api.Tests;

[TestFixture]
public sealed class ScoutsRoleTests
{
    [Test]
    public async Task ScoutsRoleCanBeGrantedAndRevokedWithoutChangingPrimaryRole()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<ProgramXDbContext>(options => options.UseInMemoryDatabase(Guid.NewGuid().ToString()));
        services.AddIdentityCore<Account>().AddRoles<IdentityRole<Guid>>().AddEntityFrameworkStores<ProgramXDbContext>();
        await using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<Account>>();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        var account = new Account { Id = Guid.NewGuid(), UserName = "scout", Email = "scout@example.test", Status = ProgramXConstants.ActiveStatus };
        Assert.That((await users.CreateAsync(account)).Succeeded, Is.True);
        Assert.That((await roles.CreateAsync(new IdentityRole<Guid> { Name = ProgramXConstants.NormalRole })).Succeeded, Is.True);
        Assert.That((await users.AddToRoleAsync(account, ProgramXConstants.NormalRole)).Succeeded, Is.True);
        var admin = new AdminAccountsController(users, roles);

        Assert.That(await admin.UpdateScoutsRole(account.Id, new UpdateScoutsRoleRequest(true)), Is.TypeOf<OkObjectResult>());
        Assert.That(await users.GetRolesAsync(account), Is.EquivalentTo(new[] { "normal", "scouts" }));

        var catalog = Substitute.For<IServiceCatalogRepository>();
        catalog.GetAllAsync(Arg.Any<CancellationToken>()).Returns(Array.Empty<ServiceCatalogEntry>());
        var home = new HomeController(catalog, users)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, account.Id.ToString()) }))
                }
            }
        };
        var homeResult = (OkObjectResult)await home.Get(CancellationToken.None);
        Assert.That(((HomeResponse)homeResult.Value!).HasScoutsRole, Is.True);

        Assert.That(await admin.UpdateRole(account.Id, new UpdateAccountRoleRequest("admin")), Is.TypeOf<OkObjectResult>());
        Assert.That(await users.GetRolesAsync(account), Is.EquivalentTo(new[] { "admin", "scouts" }));
        Assert.That(await admin.UpdateScoutsRole(account.Id, new UpdateScoutsRoleRequest(false)), Is.TypeOf<OkObjectResult>());
        Assert.That(await users.GetRolesAsync(account), Is.EquivalentTo(new[] { "admin" }));
        homeResult = (OkObjectResult)await home.Get(CancellationToken.None);
        Assert.That(((HomeResponse)homeResult.Value!).HasScoutsRole, Is.False);
    }

    [Test]
    public async Task ScoutingRoleCanBeGrantedAndRevokedWithoutChangingOtherRoles()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<ProgramXDbContext>(options => options.UseInMemoryDatabase(Guid.NewGuid().ToString()));
        services.AddIdentityCore<Account>().AddRoles<IdentityRole<Guid>>().AddEntityFrameworkStores<ProgramXDbContext>();
        await using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<Account>>();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        var account = new Account { Id = Guid.NewGuid(), UserName = "scout", Email = "scout@example.test", Status = ProgramXConstants.ActiveStatus };
        Assert.That((await users.CreateAsync(account)).Succeeded, Is.True);
        Assert.That((await roles.CreateAsync(new IdentityRole<Guid> { Name = ProgramXConstants.ScoutsRole })).Succeeded, Is.True);
        Assert.That((await users.AddToRoleAsync(account, ProgramXConstants.ScoutsRole)).Succeeded, Is.True);
        var admin = new AdminAccountsController(users, roles);

        var granted = (OkObjectResult)await admin.UpdateScoutingRole(account.Id, new UpdateScoutingRoleRequest(true));
        Assert.That(await users.GetRolesAsync(account), Is.EquivalentTo(new[] { "scouts", "scouting" }));
        Assert.That(granted.Value!.ToString(), Does.Contain("HasScoutingRole = True"));

        await admin.UpdateScoutingRole(account.Id, new UpdateScoutingRoleRequest(false));
        Assert.That(await users.GetRolesAsync(account), Is.EquivalentTo(new[] { "scouts" }));
    }

    [Test]
    public async Task MissingScoutsRoleSelectionIsRejected()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<ProgramXDbContext>(options => options.UseInMemoryDatabase(Guid.NewGuid().ToString()));
        services.AddIdentityCore<Account>().AddRoles<IdentityRole<Guid>>().AddEntityFrameworkStores<ProgramXDbContext>();
        await using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<Account>>();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        var account = new Account { Id = Guid.NewGuid(), UserName = "scout", Email = "scout@example.test", Status = ProgramXConstants.ActiveStatus };
        Assert.That((await users.CreateAsync(account)).Succeeded, Is.True);

        var result = await new AdminAccountsController(users, roles).UpdateScoutsRole(account.Id, new UpdateScoutsRoleRequest(null));
        Assert.That(((ObjectResult)result).StatusCode, Is.EqualTo(422));
    }
}
