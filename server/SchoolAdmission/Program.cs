using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;
using SchoolAdmission.Data;
using SchoolAdmission.Services;
using SchoolAdmission.Security;
using OfficeOpenXml;
using SchoolAdmission.Repos.IRepos;
using SchoolAdmission.Repos;
using Microsoft.IdentityModel.Tokens;
using Microsoft.Extensions.DependencyInjection;
using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddJsonFile(
    "appsettings.Production.Local.json",
    optional: true,
    reloadOnChange: false);
builder.WebHost.ConfigureKestrel(options =>
    options.Limits.MaxRequestBodySize = 25 * 1024 * 1024);

// Set EPPlus license context
ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

// Set QuestPDF license context (Community Edition)
QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

static string? FirstConfigured(params string?[] values) =>
    values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));

// Load secrets from deployment configuration/environment; no production
// credentials are stored in source-controlled appsettings files.
var configuredConnectionString = FirstConfigured(
    Environment.GetEnvironmentVariable("ADMISSION_DB_CONNECTION_STRING"),
    builder.Configuration.GetConnectionString("DefaultConnection"),
    builder.Environment.IsDevelopment()
        ? builder.Configuration.GetConnectionString("LocalConnection")
        : null);
var configuredJwtKeyValue = FirstConfigured(
    Environment.GetEnvironmentVariable("CAS_JWT_SIGNING_KEY"),
    Environment.GetEnvironmentVariable("ADMISSION_CAS_JWT_SIGNING_KEY"),
    builder.Configuration["CAS:Jwt:Key"],
    builder.Configuration["Jwt:Key"]);
var configurationErrors = new List<string>();
if (string.IsNullOrWhiteSpace(configuredConnectionString))
    configurationErrors.Add("ConnectionStrings:DefaultConnection");
if (string.IsNullOrWhiteSpace(configuredJwtKeyValue))
    configurationErrors.Add("CAS_JWT_SIGNING_KEY");

// Keep the host alive to serve a safe 503 diagnostic instead of IIS 500.30.
// These placeholders cannot authenticate a real token or connect to a real DB.
var connectionString = configuredConnectionString ??
    "Server=127.0.0.1,1;Database=AdmissionUnavailable;User Id=invalid;Password=invalid;TrustServerCertificate=True;Connect Timeout=1";
var jwtKeyValue = configuredJwtKeyValue ??
    Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
var jwtKey = Encoding.UTF8.GetBytes(jwtKeyValue);
var jwtIssuer = FirstConfigured(
    Environment.GetEnvironmentVariable("CAS_JWT_ISSUER"),
    builder.Configuration["CAS:Jwt:Issuer"],
    builder.Configuration["Jwt:Issuer"])
    ?? "CAS.Api";
var jwtAudience = FirstConfigured(
    Environment.GetEnvironmentVariable("CAS_JWT_AUDIENCE"),
    builder.Configuration["CAS:Jwt:Audience"],
    builder.Configuration["Jwt:Audience"])
    ?? "CAS.Clients";
var jwtKeyFingerprint = Convert.ToHexString(SHA256.HashData(jwtKey))[..12];
var admissionStaffRoles = new HashSet<string>(StringComparer.Ordinal)
{
    "SuperAdmin", "ReceptionCoordinator", "Interviewer", "Board", "StudentAffair"
};

builder.Services.AddDbContext<SchoolAdmissionDbContext>(options => options.UseSqlServer(connectionString));


builder.Services.AddScoped<IAdminRepo, AdminRepo>();
builder.Services.AddScoped(typeof(IGenericRepo<>), typeof(GenericRepo<>));
builder.Services.AddScoped<IAuthRepo, AuthRepo>();
builder.Services.AddScoped<IExamRepo, ExamRepo>();
builder.Services.AddScoped<IStudentRepo, StudentRepo>();
builder.Services.AddScoped<ISectionRepo, SectionRepo>();
builder.Services.AddScoped<AdmissionSettingsService>();
builder.Services.AddScoped<AdmissionReportPdfService>();
builder.Services.AddHttpClient<ChatbotService>();
builder.Services.AddScoped<ChatbotService>();
builder.Services.AddScoped<ApplicantSessionService>();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        var response = context.HttpContext.Response;
        response.StatusCode = StatusCodes.Status429TooManyRequests;
        response.ContentType = "application/json";

        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            response.Headers.RetryAfter = Math.Max(
                1,
                (int)Math.Ceiling(retryAfter.TotalSeconds))
                .ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        await response.WriteAsJsonAsync(new
        {
            code = "RATE_LIMITED",
            message = "Too many requests. Please wait before trying again."
        }, cancellationToken: cancellationToken);
    };
    options.AddPolicy("ApplicantVerification", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            $"{httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown"}|{httpContext.Request.Path}",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 60,
                Window = TimeSpan.FromMinutes(10),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
    options.AddPolicy("PublicApi", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 20,
                Window = TimeSpan.FromHours(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});

// Restrictive credentialed CORS for the configured first-party frontends.
var allowedOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>()
    ?.Where(origin => Uri.TryCreate(origin, UriKind.Absolute, out _))
    .Distinct(StringComparer.OrdinalIgnoreCase)
    .ToArray() ?? Array.Empty<string>();
builder.Services.AddCors(options =>
{
    options.AddPolicy("FirstPartyFrontend", policy =>
    {
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials()
              .WithExposedHeaders("Content-Disposition");
    });
});

// JWT Authentication with query token support for PDF inline preview
builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerDefaults.AuthenticationScheme;
}).AddJwtBearer(options =>
{
    // CAS currently emits numeric values for registered claims such as `sub`.
    // The built-in IdentityModel readers reject that payload before validating
    // it, so use a strict CAS-compatible validator that normalizes scalar claims.
    options.UseSecurityTokenValidators = true;
    options.SecurityTokenValidators.Clear();
    options.SecurityTokenValidators.Add(new CasJwtSecurityTokenValidator
    {
        MaximumTokenSizeInBytes = 16 * 1024
    });
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidIssuer = jwtIssuer,
        ValidAudience = jwtAudience,
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(jwtKey),
        RoleClaimType = System.Security.Claims.ClaimTypes.Role,
        NameClaimType = System.Security.Claims.ClaimTypes.Name,
        ClockSkew = TimeSpan.FromMinutes(5)
    };
    options.Events = new Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerEvents
    {
        OnTokenValidated = context =>
        {
            var principal = context.Principal;
            var businessEntityId = principal?.FindFirst("BusinessEntityId")?.Value;
            var tokenType = principal?.FindFirst("TokenType")?.Value;
            var isActive = principal?.FindFirst("IsActive")?.Value;
            var role = principal?.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value
                ?? principal?.FindFirst("role")?.Value;

            if (!string.Equals(businessEntityId, "6", StringComparison.Ordinal) ||
                !string.Equals(tokenType, "System", StringComparison.Ordinal) ||
                !string.Equals(isActive, bool.TrueString, StringComparison.OrdinalIgnoreCase) ||
                string.IsNullOrWhiteSpace(role) ||
                !admissionStaffRoles.Contains(role))
            {
                context.Fail("The CAS identity is not authorized for Admission business entity 6.");
            }
            return Task.CompletedTask;
        },
        OnAuthenticationFailed = context =>
        {
            var logger = context.HttpContext.RequestServices
                .GetRequiredService<ILoggerFactory>()
                .CreateLogger("JwtAuthentication");
            logger.LogWarning(
                context.Exception,
                "CAS JWT authentication failed for {Path}",
                context.Request.Path);
            return Task.CompletedTask;
        },
        OnMessageReceived = context =>
        {
            if (string.IsNullOrEmpty(context.Token))
            {
                var cookieName = SecurityConstants.GetStaffSessionCookieName(builder.Environment);
                if (context.Request.Cookies.TryGetValue(cookieName, out var cookieToken))
                    context.Token = cookieToken;
            }
            return Task.CompletedTask;
        }
    };
});

// Staff permissions follow the roles an administrator chooses in AdminHub.
builder.Services.AddPermissions(configuredConnectionString);
builder.Services.AddControllers();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "School Admission API", Version = "v1" });
});

var app = builder.Build();
await app.Services.GetRequiredService<SchoolAdmission.Security.AccessControl>().LoadAsync();

var startupLogger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Startup");
startupLogger.LogInformation(
    "Environment: {Environment}. CAS JWT issuer {Issuer}, audience {Audience}, key fingerprint {KeyFingerprint}. Exam and admission settings are loaded from versioned database configuration.",
    app.Environment.EnvironmentName,
    jwtIssuer,
    jwtAudience,
    jwtKeyFingerprint);
if (configurationErrors.Count > 0)
{
    startupLogger.LogCritical(
        "Admission API is unavailable because required secure configuration is missing: {MissingConfiguration}",
        string.Join(", ", configurationErrors));
}

// Middleware
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}
else
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "School Admission API V1");
        c.RoutePrefix = "swagger";
    });
}

app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Permissions-Policy"] =
        "camera=(), microphone=(), geolocation=(), payment=(), usb=()";
    context.Response.Headers["Content-Security-Policy"] =
        "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; " +
        "img-src 'self' data:; font-src 'self' data:; connect-src 'self'; " +
        "object-src 'none'; base-uri 'self'; frame-ancestors 'none'; form-action 'self'";
    if (context.Request.Path.StartsWithSegments("/api"))
    {
        context.Response.Headers["Cache-Control"] = "no-store, max-age=0";
        context.Response.Headers["Pragma"] = "no-cache";
    }
    await next();
});

app.Use(async (context, next) =>
{
    if (configurationErrors.Count > 0 && context.Request.Path.StartsWithSegments("/api"))
    {
        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        context.Response.ContentType = "application/problem+json";
        await context.Response.WriteAsJsonAsync(new
        {
            type = "https://httpstatuses.com/503",
            title = "Admission API configuration is incomplete",
            status = StatusCodes.Status503ServiceUnavailable,
            detail = "Required production secrets must be supplied by the deployment environment.",
            missingConfiguration = configurationErrors
        });
        return;
    }
    await next();
});

app.UseCors("FirstPartyFrontend");
app.UseRateLimiter();
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/uploads"))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }
    await next();
});
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.Run();
