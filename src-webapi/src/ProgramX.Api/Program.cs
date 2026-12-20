using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using ProgramX.Contract;
using ProgramX.Data;
using ProgramX.Domain;
using ProgramX.Model;
using ProgramX.Platform.Feeds;
using ProgramX.Platform.Osm;
using ProgramX.Platform.Osm.Model;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using ProgramX.Api;
using Microsoft.AspNetCore.DataProtection;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .ConfigureApiBehaviorOptions(options =>
    {
        options.InvalidModelStateResponseFactory = context =>
            ScoutsErrorMapper.Validation(context.HttpContext, "The request is invalid.");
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
        options.UseSqlServer(connectionString);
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
builder.Services.AddScoped<IOsmCredentialStore, OsmCredentialStore>();

// The key ring protects the OSM secrets stored in SQL, so it must live outside the database and survive restarts.
var dataProtection = builder.Services.AddDataProtection().SetApplicationName("ProgramX");
var keyDirectory = builder.Configuration["DataProtection:KeyDirectory"];
if (!string.IsNullOrWhiteSpace(keyDirectory))
{
    dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keyDirectory));
}

builder.Services.AddOsmIntegration(builder.Configuration);

builder.Services.Configure<FeedsOptions>(builder.Configuration.GetSection(FeedsOptions.SectionName));
builder.Services.AddHttpClient(FeedService.HttpClientName, client => client.Timeout = Timeout.InfiniteTimeSpan)
    .RemoveAllLoggers();
builder.Services.AddTransient<IFeedService, FeedService>();

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    // Azure Container Apps ingress is the only path to the container, so its forwarded headers are trusted.
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(RateLimitPolicies.Scouts, context =>
        RateLimitPartition.GetFixedWindowLimiter(
            // The address is used in memory only as a partition key; it is never logged.
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = builder.Configuration.GetValue("RateLimiting:Scouts:PermitLimit", 120),
                Window = TimeSpan.FromSeconds(builder.Configuration.GetValue("RateLimiting:Scouts:WindowSeconds", 60)),
                QueueLimit = 0
            }));
    options.OnRejected = async (context, cancellationToken) =>
    {
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            context.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        await context.HttpContext.Response.WriteAsJsonAsync(new ErrorEnvelope(new ErrorDetails(
            ProgramXConstants.ErrorCodes.RateLimited, "Too many requests. Please try again later.", context.HttpContext.CorrelationDetails())), cancellationToken);
    };
});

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
            .AllowAnyMethod()
            .WithExposedHeaders("Retry-After", ProgramXConstants.CorrelationIdHeader));
});

var app = builder.Build();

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

app.UseForwardedHeaders();
app.UseMiddleware<RequestMetadataMiddleware>();

app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        var feature = context.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>();
        var correlationId = context.GetCorrelationId();
        // Only the exception type and stack trace are recorded: messages can carry URLs or personal data.
        ExceptionLog.Unhandled(
            context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("ProgramX.Api.Errors"),
            feature?.Error.GetType().Name ?? "Unknown",
            (feature?.Endpoint as RouteEndpoint)?.RoutePattern.RawText ?? "unmatched",
            correlationId,
            feature?.Error.StackTrace);
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new ErrorEnvelope(
            new ErrorDetails(ProgramXConstants.ErrorCodes.InternalError, "An unexpected error occurred.", new { correlationId })));
    });
});

app.UseCors();
app.UseHttpsRedirection();
app.UseRateLimiter();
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
