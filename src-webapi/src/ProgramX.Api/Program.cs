using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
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

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplicationInsightsTelemetry();
builder.Logging.AddFilter<ApplicationInsightsLoggerProvider>(
    string.Empty,
    LogLevel.Information);

builder.Services.AddControllers(options =>
{
    options.Filters.Add<ControllerActionLoggingFilter>();
});
builder.Services.AddOpenApi();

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
builder.Services.AddSingleton<IScoutsOsmClient, FixtureScoutsOsmClient>();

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
});

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.WithOrigins(
                builder.Configuration["Frontend:Origins"]?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                ?? ["http://localhost:4200"])
            .AllowAnyHeader()
            .AllowAnyMethod());
});

var app = builder.Build();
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

app.UseCors();
app.UseHttpsRedirection();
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
    var db = scope.ServiceProvider.GetRequiredService<ProgramXDbContext>();
    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
    var userManager = scope.ServiceProvider.GetRequiredService<UserManager<Account>>();

    if (await roleManager.FindByNameAsync(ProgramXConstants.AdminRole) is null)
    {
        await roleManager.CreateAsync(new IdentityRole<Guid>
        {
            Id = Guid.NewGuid(),
            Name = ProgramXConstants.AdminRole,
            NormalizedName = ProgramXConstants.AdminRole.ToUpperInvariant()
        });
    }
    if (await roleManager.FindByNameAsync(ProgramXConstants.NormalRole) is null)
    {
        await roleManager.CreateAsync(new IdentityRole<Guid>
        {
            Id = Guid.NewGuid(),
            Name = ProgramXConstants.NormalRole,
            NormalizedName = ProgramXConstants.NormalRole.ToUpperInvariant()
        });
    }

    if (await userManager.Users.AnyAsync())
    {
        throw new InvalidOperationException("The first-administrator bootstrap operation is unavailable because an account already exists.");
    }
    if (!PasswordPolicy.IsValid(options.Password))
    {
        throw new ArgumentException("The bootstrap password must meet the organization password requirements.");
    }

    var account = new Account
    {
        Id = Guid.NewGuid(),
        UserName = options.Username,
        Email = options.Email,
        EmailConfirmed = true,
        Status = ProgramXConstants.ActiveStatus
    };
    var created = await userManager.CreateAsync(account, options.Password);
    if (!created.Succeeded)
    {
        throw new InvalidOperationException(string.Join("; ", created.Errors.Select(x => x.Description)));
    }
    await userManager.AddToRoleAsync(account, ProgramXConstants.AdminRole);

    Console.WriteLine($"Created the first administrator account '{options.Username}'.");
}

internal sealed record BootstrapOptions(string Username, string Email, string Password);
