using System.Security.Claims;
using EmployeeTracking.Application.Interfaces;
using EmployeeTracking.Domain.Enums;
using EmployeeTracking.Infrastructure.Identity;
using EmployeeTracking.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EmployeeTracking.API.Middleware
{
    public class ImpersonationMiddleware
    {
        public const string HeaderName = "X-Impersonate-User";
        private readonly RequestDelegate _next;

        public ImpersonationMiddleware(RequestDelegate next) => _next = next;

        public async Task InvokeAsync(
            HttpContext ctx,
            UserManager<ApplicationUser> users,
            AppDbContext db,
            ITenantContext tenant)
        {
            if (ctx.User.Identity?.IsAuthenticated != true
                || ctx.Request.Path.StartsWithSegments("/api/auth")
                || !ctx.Request.Headers.TryGetValue(HeaderName, out var header)
                || string.IsNullOrWhiteSpace(header))
            {
                await _next(ctx);
                return;
            }

            if (!ctx.User.IsInRole("SuperAdmin"))
            {
                await Write(ctx, StatusCodes.Status403Forbidden, "Forbidden",
                    "Only a super admin can open a support session.");
                return;
            }

            var targetId = header.ToString().Trim();
            ApplicationUser? target;
            IList<string> roles;
            string fullName;
            string companyName;
            using (tenant.BeginBypass())
            {
                target = await users.FindByIdAsync(targetId);
                if (target is null || target.AccountStatus == AccountStatus.Deleted)
                {
                    await Write(ctx, StatusCodes.Status404NotFound, "Resource not found",
                        "That account was not found.");
                    return;
                }

                roles = await users.GetRolesAsync(target);
                if (roles.Contains("SuperAdmin"))
                {
                    await Write(ctx, StatusCodes.Status403Forbidden, "Forbidden",
                        "A super admin account cannot be opened as a support session.");
                    return;
                }

                if (target.CompanyId is not Guid companyId)
                {
                    await Write(ctx, StatusCodes.Status422UnprocessableEntity, "Business rule violation",
                        "That account is not assigned to a company.");
                    return;
                }

                var company = await db.Companies.FirstOrDefaultAsync(c => c.Id == companyId, ctx.RequestAborted);
                if (company is null)
                {
                    await Write(ctx, StatusCodes.Status404NotFound, "Resource not found",
                        "That company was not found.");
                    return;
                }

                companyName = company.Name;
                var employee = target.EmployeeId != Guid.Empty
                    ? await db.Employees.FirstOrDefaultAsync(e => e.Id == target.EmployeeId, ctx.RequestAborted)
                    : await db.Employees.FirstOrDefaultAsync(e => e.Email == target.Email, ctx.RequestAborted);
                fullName = employee?.FullName ?? target.Email ?? target.Id;
            }

            var impersonatorId = ctx.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, target.Id),
                new(ClaimTypes.Name, fullName),
                new("fullName", fullName),
                new(ClaimTypes.Email, target.Email ?? ""),
                new("employeeId", target.EmployeeId.ToString()),
                new("companyId", target.CompanyId!.Value.ToString()),
                new("impersonating", "true"),
                new("impersonatorId", impersonatorId),
                new("impersonatedCompany", companyName),
                new("readOnly", "true")
            };
            foreach (var role in roles)
                claims.Add(new Claim(ClaimTypes.Role, role));

            ctx.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Impersonation"));
            await _next(ctx);
        }

        private static async Task Write(HttpContext ctx, int status, string title, string detail)
        {
            ctx.Response.StatusCode = status;
            ctx.Response.ContentType = "application/problem+json";
            await ctx.Response.WriteAsJsonAsync(new { status, title, detail });
        }
    }

    public class ReadOnlyImpersonationMiddleware
    {
        private readonly RequestDelegate _next;

        public ReadOnlyImpersonationMiddleware(RequestDelegate next) => _next = next;

        public async Task InvokeAsync(HttpContext ctx)
        {
            if (ctx.User.HasClaim("impersonating", "true") && IsWrite(ctx.Request))
            {
                ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                ctx.Response.ContentType = "application/problem+json";
                await ctx.Response.WriteAsJsonAsync(new
                {
                    status = StatusCodes.Status403Forbidden,
                    title = "Read-only support session",
                    detail = "This support session is read-only. Changes cannot be saved."
                });
                return;
            }

            await _next(ctx);
        }

        private static bool IsWrite(HttpRequest request)
        {
            if (HttpMethods.IsGet(request.Method)
                || HttpMethods.IsHead(request.Method)
                || HttpMethods.IsOptions(request.Method))
                return false;

            if (HttpMethods.IsPost(request.Method)
                && (request.Path.StartsWithSegments("/api/auth/refresh")
                    || request.Path.StartsWithSegments("/api/auth/logout")))
                return false;

            return true;
        }
    }
}
