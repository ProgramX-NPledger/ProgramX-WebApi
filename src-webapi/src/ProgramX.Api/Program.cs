using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.Extensions.Logging.ApplicationInsights;
using ProgramX.Contract;
using ProgramX.Data;
using ProgramX.Domain;
using ProgramX.Model;
using ProgramX.Api.Scouts;
using ProgramX.Api.Logging;
using ProgramX.Api.Bootstrap;
using ProgramX.Api.Osm;
using ProgramX.Api.Visits;
using ProgramX.Api.ScoutScores;
using ProgramX.Api.ScoutMessages;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplicationInsightsTelemetry();
builder.Services.AddApplicationInsightsTelemetryProcessor<OsmDependencyTelemetryProcessor>();
builder.Logging.AddFilter<ApplicationInsightsLoggerProvider>(
    string.Empty,
    LogLevel.Information);

builder.Services.AddControllers(options =>
{
    options.Filters.Add<ControllerActionLoggingFilter>();
});
builder.Services.AddOpenApi();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<ClientIpFingerprint>();
builder.Services.AddScoped<IPageVisitService, PageVisitService>();
builder.Services.AddHostedService<PageVisitRetentionService>();
builder.Services.AddScoped<IScoutRequestsService, ScoutRequestsService>();
builder.Services.AddScoped<IScoutScoreRepository, ScoutScoreRepository>();
builder.Services.AddScoped<IScoutScoresService, ScoutScoresService>();
builder.Services.AddScoped<IScoutMessageRepository, ScoutMessageRepository>();
builder.Services.AddScoped<IScoutMessagesService, ScoutMessagesService>();
builder.Services.AddScoped<IAuthorizationHandler, ScoutingRoleAuthorizationHandler>();

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? @"Server=(localdb)\MSSQLLocalDB;Database=ProgramX;Trusted_Connection=True";

builder.Services.AddDbContext<ProgramXDbContext>(options =>
{
    if (string.Equals(builder.Configuration["Database:Provider"], "InMemory", StringComparison.OrdinalIgnoreCase))
    {
        options.UseInMemoryDatabase("ProgramX");
    }
    else
    {
        options.UseSqlServer(connectionString, sqlOptions =>
            sqlOptions.EnableRetryOnFailure(
                maxRetryCount: 5,
                maxRetryDelay: TimeSpan.FromSeconds(30),
                errorNumbersToAdd: null));
    }
});

if (!string.Equals(builder.Configuration["Database:Provider"], "InMemory", StringComparison.OrdinalIgnoreCase))
{
    builder.Services.AddDataProtection()
        .SetApplicationName("ProgramX")
        .PersistKeysToDbContext<ProgramXDbContext>();
}

builder.Services
    .AddIdentity<Account, IdentityRole<Guid>>(options =>
    {
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = true;
        options.Password.RequiredLength = 12;
        options.User.RequireUniqueEmail = true;
    })
    .AddEntityFrameworkStores<ProgramXDbContext>()
    .AddDefaultTokenProviders();

builder.Services.AddScoped<IAccountRepository, AccountRepository>();
builder.Services.AddScoped<IServiceCatalogRepository, ServiceCatalogRepository>();
builder.Services.AddScoped<IAdministratorBootstrapService, AdministratorBootstrapService>();
builder.Services.AddSingleton<IScoutsOsmClient, FixtureScoutsOsmClient>();
builder.Services.AddSingleton<IScoutsPostsClient, ScoutsPostsClient>();
builder.Services.AddHttpClient("scouts-posts", client =>
    {
        client.Timeout = TimeSpan.FromSeconds(15);
        client.MaxResponseContentBufferSize = 4 * 1024 * 1024;
    })
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddScoped<IOsmTokenStore, OsmTokenStore>();
builder.Services.AddScoped<IOsmTokenClient, OsmTokenClient>();
builder.Services.AddScoped<OsmCache>();
builder.Services.AddHttpClient<OsmTokenEndpoint>(client =>
    {
        client.Timeout = TimeSpan.FromSeconds(15);
        client.MaxResponseContentBufferSize = 64 * 1024;
    })
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
    .RemoveAllLoggers();
builder.Services.AddHttpClient<OsmUpcomingClient>(client =>
    {
        client.Timeout = TimeSpan.FromSeconds(15);
        client.MaxResponseContentBufferSize = 2 * 1024 * 1024;
    })
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
    .RemoveAllLoggers();
builder.Services.AddHttpClient<OsmSectionFilesClient>(client =>
    {
        client.Timeout = TimeSpan.FromSeconds(15);
    })
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
    .RemoveAllLoggers();
builder.Services.AddScoped<IOsmUpcomingClient, CachedOsmUpcomingClient>();
builder.Services.AddScoped<IOsmSectionFilesClient, CachedOsmSectionFilesClient>();
builder.Services.AddHttpClient<OsmScoreDirectoryClient>(client =>
    {
        client.Timeout = TimeSpan.FromSeconds(15);
        client.MaxResponseContentBufferSize = 2 * 1024 * 1024;
    })
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
    .RemoveAllLoggers();
builder.Services.AddScoped<IOsmScoreDirectoryClient>(services =>
    services.GetRequiredService<OsmScoreDirectoryClient>());

var signingKey = builder.Configuration["Jwt:SigningKey"];
var issuer = builder.Configuration["Jwt:Issuer"];
var audience = builder.Configuration["Jwt:Audience"];

if (string.IsNullOrWhiteSpace(signingKey))
{
    throw new InvalidOperationException("Jwt:SigningKey is required. Configure it through user secrets or secure runtime configuration.");
}

builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
        options.SaveToken = true;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = issuer,
            ValidateAudience = true,
            ValidAudience = audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1)
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("admin", policy => policy.RequireRole(ProgramXConstants.AdminRole));
    options.AddPolicy(ProgramXConstants.ScoutingRole, policy =>
        policy.RequireAuthenticatedUser().AddRequirements(new ScoutingRoleRequirement()));
});

builder.Services.AddRateLimiter(options =>
{
    options.AddFixedWindowLimiter("scouts-upcoming", limiter =>
    {
        limiter.PermitLimit = 6;
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueLimit = 0;
        limiter.AutoReplenishment = true;
    });
    options.AddFixedWindowLimiter("scouts-share", limiter =>
    {
        limiter.PermitLimit = 6;
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueLimit = 0;
        limiter.AutoReplenishment = true;
    });
    options.AddFixedWindowLimiter("scouts-files", limiter =>
    {
        limiter.PermitLimit = 30;
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueLimit = 0;
        limiter.AutoReplenishment = true;
    });
    options.AddPolicy("scouts-dashboard-extras", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.RequestServices.GetRequiredService<ClientIpFingerprint>().Get(context) ?? "unverified",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 300,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
    options.AddPolicy("scouts-dashboard-batch", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.RequestServices.GetRequiredService<ClientIpFingerprint>().Get(context) ?? "unverified",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 6,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
    options.AddPolicy("page-visits", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.RequestServices.GetRequiredService<ClientIpFingerprint>().Get(context) ?? "unverified",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 600,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.HttpContext.Response.Headers.CacheControl = "no-store";
        context.HttpContext.Response.Headers.RetryAfter = "60";
        var correlationId = Guid.TryParse(context.HttpContext.Request.Headers["X-Correlation-ID"].FirstOrDefault(), out var parsed)
            ? parsed.ToString() : context.HttpContext.TraceIdentifier;
        context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("ProgramX.Api.RateLimit")
            .LogWarning("Request rate limited. CorrelationId: {CorrelationId}", correlationId);
        await context.HttpContext.Response.WriteAsJsonAsync(new ErrorEnvelope(
            new ErrorDetails(ProgramXConstants.ErrorCodes.ServiceUnavailable, "Too many requests. Please try again later.",
                new Dictionary<string, string> { ["correlationId"] = correlationId })), cancellationToken);
    };
});

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.WithOrigins(
                builder.Configuration["Frontend:Origins"]?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                ?? ["http://localhost:4200"])
            .AllowAnyHeader()
            .AllowAnyMethod()
            .WithExposedHeaders("Retry-After"));
});

var app = builder.Build();
if (string.Equals(app.Configuration["Database:Provider"], "InMemory", StringComparison.OrdinalIgnoreCase))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<ProgramXDbContext>().Database.EnsureCreatedAsync();
}
var startupLogger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("ProgramX.Api.Startup");
startupLogger.LogInformation(
    "Web application starting. Environment: {EnvironmentName}",
    app.Environment.EnvironmentName);

if (app.Configuration.GetValue<bool>("Database:AutoMigrate"))
{
    await ApplyDatabaseMigrationsAsync(app, startupLogger);
}

app.Lifetime.ApplicationStarted.Register(() =>
{
    startupLogger.LogInformation(
        "Web application startup completed. Environment: {EnvironmentName}",
        app.Environment.EnvironmentName);
});

if (args.Length > 0 && args[0].Equals("bootstrap-admin", StringComparison.OrdinalIgnoreCase))
{
    var options = ParseBootstrapOptions(args);
    await BootstrapAdminAsync(app, options);
    return;
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new ErrorEnvelope(
            new ErrorDetails(ProgramXConstants.ErrorCodes.InternalError, "An unexpected error occurred.", null)));
    });
});

app.UseRouting();
app.UseCors();
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api/scouts/dashboard") &&
        Guid.TryParse(context.Request.Headers["X-Correlation-ID"].FirstOrDefault(), out var correlationId))
        context.TraceIdentifier = correlationId.ToString();
    await next();
});
app.UseRateLimiter();
app.UseHttpsRedirection();
app.UseMiddleware<BootstrapAccessMiddleware>();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

static BootstrapOptions ParseBootstrapOptions(string[] args)
{
    var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    for (var i = 1; i < args.Length - 1; i++)
    {
        if (args[i].StartsWith("--", StringComparison.Ordinal))
        {
            values[args[i][2..]] = args[i + 1];
        }
    }

    return new BootstrapOptions(
        values.GetValueOrDefault("username") ?? throw new ArgumentException("Missing --username."),
        values.GetValueOrDefault("email") ?? throw new ArgumentException("Missing --email."),
        values.GetValueOrDefault("password") ?? throw new ArgumentException("Missing --password."));
}

static async Task ApplyDatabaseMigrationsAsync(WebApplication app, ILogger startupLogger)
{
    if (string.Equals(app.Configuration["Database:Provider"], "InMemory", StringComparison.OrdinalIgnoreCase))
    {
        startupLogger.LogInformation(
            "SQL migrations skipped because the in-memory database provider is configured.");
        return;
    }

    startupLogger.LogInformation("SQL migrations execution starting.");

    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<ProgramXDbContext>();

    try
    {
        await db.Database.MigrateAsync();
        startupLogger.LogInformation("SQL migrations execution succeeded.");
    }
    catch (Exception exception)
    {
        startupLogger.LogError(exception, "SQL migrations execution failed.");
        throw;
    }
}

static async Task BootstrapAdminAsync(WebApplication app, BootstrapOptions options)
{
    using var scope = app.Services.CreateScope();
    var bootstrap = scope.ServiceProvider.GetRequiredService<IAdministratorBootstrapService>();
    var result = await bootstrap.CreateAsync(options.Username, options.Email, options.Password, CancellationToken.None);
    if (result == BootstrapResult.AlreadyExists)
    {
        throw new InvalidOperationException("The first-administrator bootstrap operation is unavailable because an account already exists.");
    }
    if (result == BootstrapResult.InvalidInput)
    {
        throw new ArgumentException("The bootstrap account details are invalid or the password does not meet the organization requirements.");
    }
    if (result != BootstrapResult.Created)
    {
        throw new InvalidOperationException("The administrator bootstrap operation requires a relational database.");
    }
    Console.WriteLine($"Created the first administrator account '{options.Username}'.");
}

internal sealed record BootstrapOptions(string Username, string Email, string Password);
