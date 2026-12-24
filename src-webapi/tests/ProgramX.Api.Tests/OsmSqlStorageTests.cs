using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Claims;
using System.Net;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using ProgramX.Api.Controllers;
using ProgramX.Api.Osm;
using ProgramX.Contract;
using ProgramX.Data;
using ProgramX.Model;

namespace ProgramX.Api.Tests;

[TestFixture]
public sealed class OsmSqlStorageTests
{
    [Test]
    public async Task PersistsEncryptedKeysAndTokensAndSerializesRefreshes()
    {
        var source = Environment.GetEnvironmentVariable("OSM_TEST_SQL");
        if (string.IsNullOrWhiteSpace(source))
            Assert.Ignore("Set OSM_TEST_SQL to a SQL Server connection with permission to create a temporary database.");
        var connection = new SqlConnectionStringBuilder(source) { InitialCatalog = "ProgramXOsmTest_" + Guid.NewGuid().ToString("N") };
        var connectionString = connection.ConnectionString;
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=ProgramX Test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var generated = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddDays(1));
        using var certificate = X509CertificateLoader.LoadPkcs12(generated.Export(X509ContentType.Pfx, "test-password"),
            "test-password", X509KeyStorageFlags.EphemeralKeySet);
        using var provider = CreateProvider(connectionString, certificate);
        try
        {
            using (var scope = provider.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ProgramXDbContext>();
                await db.Database.MigrateAsync();
                await ExerciseAuthorizationAsync(scope.ServiceProvider);
                var store = scope.ServiceProvider.GetRequiredService<IOsmTokenStore>();
                await store.ExecuteAsync(_ => Task.FromResult<(OsmTokens?, bool)>(
                    (new OsmTokens("secret-access", "secret-refresh", DateTimeOffset.UtcNow.AddMinutes(-1)), true)), CancellationToken.None);
                var stored = await db.OsmCredentials.AsNoTracking().SingleAsync();
                Assert.That(stored.ProtectedTokens, Does.Not.Contain("secret-access").And.Not.Contain("secret-refresh"));
                var keys = await db.DataProtectionKeys.AsNoTracking().ToListAsync();
                Assert.That(keys, Is.Not.Empty);
                Assert.That(keys[0].Xml, Does.Contain("encryptedKey").IgnoreCase);
            }

            var refreshCount = 0;
            async Task Refresh()
            {
                using var scope = provider.CreateScope();
                var store = scope.ServiceProvider.GetRequiredService<IOsmTokenStore>();
                await store.ExecuteAsync(async existing =>
                {
                    if (existing!.ExpiresAt > DateTimeOffset.UtcNow)
                        return ((OsmTokens?)null, true);
                    Interlocked.Increment(ref refreshCount);
                    await Task.Delay(200);
                    return (new OsmTokens("rotated", "rotated-refresh", DateTimeOffset.UtcNow.AddHours(1)), true);
                }, CancellationToken.None);
            }
            await Task.WhenAll(Refresh(), Refresh());
            Assert.That(refreshCount, Is.EqualTo(1));

            using var restarted = CreateProvider(connectionString, certificate);
            using var restartedScope = restarted.CreateScope();
            var restartedStore = restartedScope.ServiceProvider.GetRequiredService<IOsmTokenStore>();
            var access = await restartedStore.ExecuteAsync(existing => Task.FromResult< (OsmTokens?, string)>(
                (null, existing!.AccessToken)), CancellationToken.None);
            Assert.That(access, Is.EqualTo("rotated"));
        }
        finally
        {
            using var scope = provider.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ProgramXDbContext>();
            await db.Database.EnsureDeletedAsync();
        }
    }

    private static ServiceProvider CreateProvider(string connectionString, X509Certificate2 certificate)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Osm:ProtectionCertificate"] = "configured",
            ["Osm:ProtectionCertificatePassword"] = "configured",
            ["Osm:ClientId"] = "synthetic-client",
            ["Osm:ClientSecret"] = "synthetic-secret",
            ["Osm:RedirectUri"] = "https://example.test/api/admin/osm/callback"
        }).Build());
        services.AddDbContext<ProgramXDbContext>(options => options.UseSqlServer(connectionString));
        services.AddIdentityCore<Account>().AddRoles<IdentityRole<Guid>>().AddEntityFrameworkStores<ProgramXDbContext>();
        services.AddDataProtection().SetApplicationName("ProgramX-Osm-Storage-Test")
            .PersistKeysToDbContext<ProgramXDbContext>().ProtectKeysWithCertificate(certificate);
        services.AddScoped<IOsmTokenStore, OsmTokenStore>();
        return services.BuildServiceProvider();
    }

    private static async Task ExerciseAuthorizationAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<ProgramXDbContext>();
        var users = services.GetRequiredService<UserManager<Account>>();
        var roles = services.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        var admin = new Account { Id = Guid.NewGuid(), UserName = "admin", Status = ProgramXConstants.ActiveStatus };
        Assert.That((await roles.CreateAsync(new IdentityRole<Guid>(ProgramXConstants.AdminRole))).Succeeded, Is.True);
        Assert.That((await users.CreateAsync(admin)).Succeeded, Is.True);
        Assert.That((await users.AddToRoleAsync(admin, ProgramXConstants.AdminRole)).Succeeded, Is.True);
        var handler = new TokenHandler();
        var endpoint = new OsmTokenEndpoint(new HttpClient(handler), services.GetRequiredService<IConfiguration>(),
            NullLogger<OsmTokenEndpoint>.Instance);
        var controller = new AdminOsmController(db, users, services.GetRequiredService<IConfiguration>(), endpoint,
            services.GetRequiredService<IOsmTokenStore>(), Substitute.For<IOsmTokenClient>(), NullLogger<AdminOsmController>.Instance);
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, admin.Id.ToString()),
                    new Claim(ClaimTypes.Role, ProgramXConstants.AdminRole)
                }, "test"))
            }
        };
        var started = (OkObjectResult)await controller.AuthorizeOsm(CancellationToken.None);
        using var startJson = System.Text.Json.JsonDocument.Parse(System.Text.Json.JsonSerializer.Serialize(started.Value));
        var launch = new Uri(startJson.RootElement.GetProperty("url").GetString()!);
        var state = QueryHelpers.ParseQuery(launch.Query)["state"].ToString();
        db.ChangeTracker.Clear();
        controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };
        var redirect = (RedirectResult)await controller.Launch(state, CancellationToken.None);
        var parameters = QueryHelpers.ParseQuery(new Uri(redirect.Url!).Query);
        Assert.That(parameters["state"].ToString(), Is.EqualTo(state));
        Assert.That(parameters["redirect_uri"].ToString(), Is.EqualTo("https://example.test/api/admin/osm/callback"));
        Assert.That(parameters["scope"].ToString(), Is.EqualTo("section:event:read section:programme:read"));
        Assert.That(controller.Response.Headers.SetCookie.ToString(), Does.Contain("secure").IgnoreCase.And.Contain("httponly").IgnoreCase);
        controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };
        controller.Request.Headers.Cookie = $"__Secure-ProgramXOsm={state}";
        Assert.That(await controller.Callback(state, "synthetic-code", CancellationToken.None), Is.TypeOf<ContentResult>());
        Assert.That(await controller.Callback(state, "synthetic-code", CancellationToken.None), Is.TypeOf<BadRequestResult>());
        Assert.That(handler.Count, Is.EqualTo(1));
    }

    private sealed class TokenHandler : HttpMessageHandler
    {
        public int Count { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Count++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"access_token":"synthetic-token","refresh_token":"synthetic-refresh","token_type":"Bearer","expires_in":3600}""",
                    Encoding.UTF8, "application/json")
            });
        }
    }
}
