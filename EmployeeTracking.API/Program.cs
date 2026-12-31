using EmployeeTracking.API.Extensions;
using EmployeeTracking.API.Middleware;
using EmployeeTracking.API.Tenancy;
using EmployeeTracking.Application.Behaviours;
using EmployeeTracking.Application.Interfaces;
using EmployeeTracking.Domain.Entities;
using EmployeeTracking.Infrastructure.BackgroundJobs;
using EmployeeTracking.Infrastructure.Identity;
using EmployeeTracking.Domain.Interfaces.Repositories;
using EmployeeTracking.Infrastructure.Persistence;
using EmployeeTracking.Infrastructure.Persistence.Repositories;
using EmployeeTracking.Infrastructure.ScreenCapture;
using EmployeeTracking.Infrastructure.Services;
using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Resend;
using System.IdentityModel.Tokens.Jwt;
using System.Text;
using System.Threading.RateLimiting;

JwtSecurityTokenHandler.DefaultInboundClaimTypeMap.Clear();
JwtSecurityTokenHandler.DefaultOutboundClaimTypeMap.Clear();
JwtSecurityTokenHandler.DefaultMapInboundClaims = false;

var builder = WebApplication.CreateBuilder(args);

// ── Database
var connectionString = builder.Configuration
    .GetConnectionString("Default")
    ?? throw new InvalidOperationException(
        "Database connection string 'Default' is missing.");
_= string.IsNullOrWhiteSpace(connectionString)
    ? throw new InvalidOperationException(
        "Database connection string 'Default' is empty.")
    : connectionString;
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(connectionString, sql =>
    {
        sql.MigrationsAssembly(
            "EmployeeTracking.Infrastructure");

        sql.EnableRetryOnFailure(
            maxRetryCount: 10,
            maxRetryDelay: TimeSpan.FromSeconds(30),
            errorNumbersToAdd: null);
    }));
// ── Identity
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(opts =>
{
    opts.Password.RequireDigit = true;
    opts.Password.RequiredLength = 8;
    opts.Password.RequireUppercase = true;
    opts.Password.RequireNonAlphanumeric = true;

    // Lock account after 5 failed attempts for 5 minutes
    opts.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
    opts.Lockout.MaxFailedAccessAttempts = 5;
    opts.Lockout.AllowedForNewUsers = true;
})
.AddEntityFrameworkStores<AppDbContext>()
.AddDefaultTokenProviders();

// ── JWT Authentication 
var jwtKey = builder.Configuration["Jwt:Key"];
if (string.IsNullOrWhiteSpace(jwtKey) || jwtKey.Length < 32)
    throw new InvalidOperationException("Jwt:Key is missing. Set it with user secrets or environment variables.");
builder.Services.AddAuthentication(opts =>
{
    opts.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    opts.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(opts =>
{
    opts.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = builder.Configuration["Jwt:Issuer"],
        ValidAudience = builder.Configuration["Jwt:Audience"],
        IssuerSigningKey = new SymmetricSecurityKey(
                                       Encoding.UTF8.GetBytes(jwtKey!)),
        // Prevent clock skew from rejecting valid tokens
        ClockSkew = TimeSpan.Zero
    };

    opts.Events = new JwtBearerEvents
    {
        OnChallenge = async ctx =>
        {
            ctx.HandleResponse();

            var problem = new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Unauthorized",
                Detail = string.IsNullOrWhiteSpace(ctx.ErrorDescription)
                    ? "A valid JWT token is required to access this endpoint."
                    : ctx.ErrorDescription
            };

            ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            ctx.Response.ContentType = "application/problem+json";

            await ctx.Response.WriteAsJsonAsync(problem);
        },

        OnForbidden = async ctx =>
        {
            var problem = new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "Access denied",
                Detail = "You do not have permission to access this endpoint."
            };

            ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
            ctx.Response.ContentType = "application/problem+json";

            await ctx.Response.WriteAsJsonAsync(problem);
        }
    };
});


builder.Services.AddRateLimiter(opts =>
{
    opts.AddPolicy("auth", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 8,
                Window = TimeSpan.FromMinutes(1),
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 0
            }));

    opts.AddPolicy("api", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 120,
                Window = TimeSpan.FromMinutes(1),
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 2
            }));

    opts.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
});

// ── MediatR + Validation Pipeline 
builder.Services.AddMediatR(cfg =>
{
    cfg.RegisterServicesFromAssembly(
        typeof(EmployeeTracking.Application.AssemblyReference).Assembly);
    cfg.RegisterServicesFromAssembly(
        typeof(EmployeeTracking.Infrastructure.InfrastructureAssemblyReference).Assembly);
});


builder.Services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehaviour<,>));
builder.Services.AddValidatorsFromAssembly(
    typeof(EmployeeTracking.Application.AssemblyReference).Assembly);
// CORS
builder.Services.AddCors(opts =>
{
    opts.AddPolicy("AllowFrontend", policy =>
    {
        policy
            .WithOrigins(
                builder.Configuration.GetSection("AllowedOrigins")
                    .Get<string[]>() ?? Array.Empty<string>())
            .AllowAnyMethod()
            .AllowAnyHeader()
            .AllowCredentials();
    });
});

// AutoMapper
//builder.Services.AddAutoMapper(
//    typeof(EmployeeTracking.Application.AssemblyReference).Assembly);
builder.Services.AddAutoMapper(cfg => { },
    typeof(EmployeeTracking.Application.AssemblyReference).Assembly);


// ── Custom Services ───
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ITenantContext, HttpTenantContext>();
builder.Services.AddScoped<ICompanyRepository, CompanyRepository>();
builder.Services.AddScoped<IJwtTokenService, JwtTokenService>();
builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
builder.Services.AddScoped<ITimeEntryFactory, TimeEntryFactory>();
builder.Services.AddScoped<ITimesheetCalculationService, TimesheetCalculationService>();
builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, ForbiddenResponseHandler>();
builder.Services.AddScoped<IOvertimeStrategy, StandardOvertimeStrategy>();

// Notification service
builder.Services.AddScoped<INotificationService, NotificationService>();

// Resend email client
builder.Services.AddOptions();
builder.Services.AddHttpClient<ResendClient>();
builder.Services.Configure<ResendClientOptions>(opts =>
    opts.ApiToken = builder.Configuration["Resend:ApiKey"]!);
builder.Services.AddTransient<IResend, ResendClient>();

// Email services
builder.Services.AddScreenCapture(builder.Configuration);
builder.Services.AddScoped<IEmailService, ResendEmailService>();
builder.Services.AddScoped<IEmailNotificationService, EmailNotificationService>();

// Background jobs
builder.Services.AddScoped<IAutoClockOutService, AutoClockOutService>();
builder.Services.AddScoped<IAgentAttestationService, AgentAttestationService>();
builder.Services.AddScoped<IAgentWatchdogService, AgentWatchdogService>();
builder.Services.AddHostedService<AutoClockOutJob>();
builder.Services.AddHostedService<AgentWatchdogJob>();
builder.Services.AddHostedService<MissedPunchJob>();
builder.Services.AddHostedService<PTOAccrualJob>();
builder.Services.AddHostedService<OvertimeAlertJob>();
builder.Services.AddHostedService<TokenCleanupJob>();
builder.Services.AddHostedService<ScreenAnalysisWorker>();

// Swagger
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Employee Tracking API",
        Version = "v1",
        Description = "Enterprise employee time tracking — clock-in/out, timesheets, PTO, and payroll."
    });

    // Include XML comments from API project
    var apiXml = Path.Combine(AppContext.BaseDirectory,
        "EmployeeTracking.API.xml");
    if (File.Exists(apiXml))
        c.IncludeXmlComments(apiXml);

    // Include XML comments from Application project (DTOs)
    var appXml = Path.Combine(AppContext.BaseDirectory,
        "EmployeeTracking.Application.xml");
    if (File.Exists(appXml))
        c.IncludeXmlComments(appXml);

    // Show enum names + values instead of raw numbers
    c.SchemaFilter<EnumSchemaFilter>();

    // JWT Bearer auth button
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter your JWT token. Example: Bearer eyJhbGci..."
    });

    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id   = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

builder.Services.AddControllers();
builder.Services.AddAuthorization();

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor
        | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto;
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});

var app = builder.Build();
app.UseForwardedHeaders();
app.UseRateLimiter();
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseMiddleware<ExceptionHandlingMiddleware>();
app.UseHsts();
app.UseHttpsRedirection();
app.UseRouting();
app.UseCors("AllowFrontend");
app.UseAuthentication();
app.UseMiddleware<ImpersonationMiddleware>();
app.UseMiddleware<ReadOnlyImpersonationMiddleware>();
app.UseMiddleware<AccountStatusMiddleware>();
app.UseAuthorization();
app.MapControllers().RequireRateLimiting("api");
const string apiRunningPage = """
<!DOCTYPE html>
<html lang="en">
<head>
  <meta charset="utf-8">
  <meta name="viewport" content="width=device-width, initial-scale=1">
  <title>EmpTrack API</title>
  <style>
    body { margin: 0; min-height: 100vh; display: grid; place-items: center;
           font-family: Segoe UI, sans-serif; background: #111; color: #f3f4f6; }
    p { font-size: 1.25rem; }
  </style>
</head>
<body>
  <p>EmpTrack API is running.</p>
</body>
</html>
""";
app.MapGet("/", () => Results.Content(apiRunningPage, "text/html; charset=utf-8"))
    .AllowAnonymous()
    .DisableRateLimiting();
app.MapGet("/api", () => Results.Content(apiRunningPage, "text/html; charset=utf-8"))
    .AllowAnonymous()
    .DisableRateLimiting();

// A dead database used to throw here and Azure answered with HTTP 500.30,
// which looks the same as an app crash. Fail the check quickly, keep the API up,
// and let requests report a database error instead.
try
{
    if (!await DatabaseIsReachableAsync(app))
    {
        app.Logger.LogError(
            "Database unavailable at startup. The API will keep running and report a database error on requests.");
    }
    else
    {
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.MigrateAsync();

            var roleManager = scope.ServiceProvider
                .GetRequiredService<RoleManager<IdentityRole>>();

            foreach (var role in new[] { "Employee", "Manager", "Admin", "SuperAdmin" })
            {
                if (!await roleManager.RoleExistsAsync(role))
                    await roleManager.CreateAsync(new IdentityRole(role));
            }

            await SeedTenantDataAsync(app);
        }

        if (app.Environment.IsDevelopment())
            await SeedDevelopmentDataAsync(app);
    }
}
catch (Exception ex)
{
    app.Logger.LogError(ex, "Startup database setup failed. The API will keep running.");
}

app.Run();

static async Task<bool> DatabaseIsReachableAsync(WebApplication app)
{
    var connectionString = app.Configuration.GetConnectionString("Default");
    if (string.IsNullOrWhiteSpace(connectionString))
        return false;

    var options = new DbContextOptionsBuilder<AppDbContext>()
        .UseSqlServer(connectionString)
        .Options;

    try
    {
        await using var db = new AppDbContext(options);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        return await db.Database.CanConnectAsync(timeout.Token);
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "Database connectivity check failed.");
        return false;
    }
}

static async Task SeedTenantDataAsync(WebApplication app)
{
    using var scope = app.Services.CreateScope();
    var tenant = scope.ServiceProvider.GetRequiredService<ITenantContext>();
    using var bypass = tenant.BeginBypass();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    if (!await db.Companies.AnyAsync(c => c.Id == Company.DemoId))
    {
        db.Companies.Add(Company.CreateDemo());
        await db.SaveChangesAsync();
    }

    var demoId = Company.DemoId;
    var tenancyStarted = new DateTimeOffset(2026, 12, 25, 5, 59, 37, TimeSpan.Zero);
    await db.Database.ExecuteSqlInterpolatedAsync(
        $"UPDATE Employees SET CompanyId = {demoId} WHERE CreatedAt < {tenancyStarted} AND CompanyId <> {demoId}");
    await db.Database.ExecuteSqlInterpolatedAsync(
        $"UPDATE AspNetUsers SET CompanyId = {demoId} WHERE CompanyId IS NULL AND Id NOT IN (SELECT ur.UserId FROM AspNetUserRoles ur INNER JOIN AspNetRoles r ON r.Id = ur.RoleId WHERE r.Name = {"SuperAdmin"})");
    await db.Database.ExecuteSqlInterpolatedAsync($@"
UPDATE u SET u.CompanyId = {demoId}
FROM AspNetUsers u
INNER JOIN Employees e ON e.Id = u.EmployeeId
WHERE e.CreatedAt < {tenancyStarted}
AND u.Id NOT IN (SELECT ur.UserId FROM AspNetUserRoles ur INNER JOIN AspNetRoles r ON r.Id = ur.RoleId WHERE r.Name = {"SuperAdmin"})");
    await db.Database.ExecuteSqlInterpolatedAsync($@"
UPDATE u SET u.CompanyId = e.CompanyId
FROM AspNetUsers u
INNER JOIN Employees e ON e.Id = u.EmployeeId
WHERE e.CompanyId <> '00000000-0000-0000-0000-000000000000'
AND (u.CompanyId IS NULL OR u.CompanyId <> e.CompanyId)
AND u.Id NOT IN (SELECT ur.UserId FROM AspNetUserRoles ur INNER JOIN AspNetRoles r ON r.Id = ur.RoleId WHERE r.Name = {"SuperAdmin"})");

    foreach (var table in new[]
    {
        "AgentClockChallenges", "AgentPresences", "AppUsageSessions", "BreakEntries", "Notifications",
        "PayrollReports", "PTOBalances", "PTORequests", "ScreenAnalysisJobs", "ScreenCaptureFrames",
        "ScreenReviews", "TimeEntries", "Timesheets"
    })
    {
        await db.Database.ExecuteSqlRawAsync(
            $"UPDATE t SET t.CompanyId = '{demoId}' FROM [{table}] t INNER JOIN Employees e ON e.Id = t.EmployeeId WHERE e.CreatedAt < '2026-12-25T05:59:37+00:00' AND t.CompanyId <> '{demoId}'");
    }

    foreach (var table in new[]
    {
        "Employees", "Departments", "Shifts", "TimeEntries", "BreakEntries", "Timesheets", "TimesheetLines",
        "ApprovalActions", "PTORequests", "PTOBalances", "OvertimeRules", "AttendancePolicies", "PayPeriods",
        "PayrollReports", "Notifications", "AuditLogs", "Holidays", "RefreshTokens", "AppUsageSessions",
        "ScreenCaptureConfigs", "ScreenReviews", "ScreenCaptureFrames", "ScreenAnalysisJobs", "AgentPresences",
        "AgentClockChallenges", "Companies"
    })
    {
        if (table == "Companies")
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE Companies SET CompanyId = Id WHERE CompanyId = {Guid.Empty} OR CompanyId IS NULL");
        else
            await db.Database.ExecuteSqlRawAsync($"UPDATE [{table}] SET CompanyId = '{demoId}' WHERE CompanyId = '{Guid.Empty}' OR CompanyId IS NULL");
    }

    var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
    var email = app.Configuration["SuperAdmin:Email"];
    var password = app.Configuration["SuperAdmin:Password"];
    if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        return;

    var superAdmin = await userManager.FindByEmailAsync(email);
    if (superAdmin is null)
    {
        superAdmin = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            EmployeeId = Guid.Empty,
            CompanyId = null
        };
        var created = await userManager.CreateAsync(superAdmin, password);
        if (!created.Succeeded)
        {
            app.Logger.LogError("Could not create the super admin account: {Errors}",
                string.Join(", ", created.Errors.Select(e => e.Description)));
            return;
        }
    }

    if (!await userManager.IsInRoleAsync(superAdmin, "SuperAdmin"))
        await userManager.AddToRoleAsync(superAdmin, "SuperAdmin");
}

static async Task SeedDevelopmentDataAsync(WebApplication app)
{
    using (var scope = app.Services.CreateScope())
    {
        var tenant = scope.ServiceProvider.GetRequiredService<ITenantContext>();
        using var companyScope = tenant.UseCompany(Company.DemoId);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        if (!db.Departments.Any())
        {
            db.Departments.Add(Department.Create("General", "Default department"));
            await db.SaveChangesAsync();
        }

        if (!db.AttendancePolicies.Any())
        {
            db.AttendancePolicies.Add(AttendancePolicy.CreateDefault("Standard Policy"));
            await db.SaveChangesAsync();
        }
        if (!db.PayPeriods.Any())
        {
            var now = DateOnly.FromDateTime(DateTime.Now);
            var start = new DateOnly(now.Year, now.Month, 1);
            var end = start.AddMonths(1).AddDays(-1);

            db.PayPeriods.Add(PayPeriod.Create(
                $"{start:MMMM yyyy}", start, end));

            await db.SaveChangesAsync();
        }
        if (!db.PTOBalances.Any())
        {
            var employees = db.Employees.ToList();
            var today = DateOnly.FromDateTime(DateTime.Today);
            foreach (var emp in employees)
            {
                var balance = PTOBalance.CreateForYear(
                    emp.Id, EmployeeTracking.Domain.Time.PTOPeriod.YearFor(emp.EffectiveHireDate, today));
                balance.Accrue(80m); // seed with 80 hours (2 weeks)
                db.PTOBalances.Add(balance);
            }
            await db.SaveChangesAsync();
        }

    }
}
