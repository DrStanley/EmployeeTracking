using System.Security.Claims;
using EmployeeTracking.Application.Interfaces;
using EmployeeTracking.Domain.Enums;
using EmployeeTracking.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;

namespace EmployeeTracking.API.Middleware
{
    public class AccountStatusMiddleware
    {
        private readonly RequestDelegate _next;

        public AccountStatusMiddleware(RequestDelegate next) => _next = next;

        public async Task InvokeAsync(
            HttpContext ctx,
            UserManager<ApplicationUser> users,
            IUnitOfWork uow)
        {
            if (ctx.User.Identity?.IsAuthenticated == true && !IsLogout(ctx.Request))
            {
                var userId = ctx.User.FindFirstValue(ClaimTypes.NameIdentifier);
                var user = userId is null ? null : await users.FindByIdAsync(userId);
                if (user is null || user.AccountStatus == AccountStatus.Deleted)
                {
                    await Write(ctx, StatusCodes.Status401Unauthorized, "Unauthorized", AccountStatusMessages.Deleted);
                    return;
                }

                var employee = user.EmployeeId != Guid.Empty
                    ? await uow.Employees.GetByIdAsync(user.EmployeeId, ctx.RequestAborted)
                    : await uow.Employees.GetByEmailAsync(user.Email ?? "", ctx.RequestAborted);
                var status = await AccountSuspension.ResolveLiveAsync(
                    user, employee, users, uow, ctx.RequestAborted);

                if (status == AccountStatus.Deleted)
                {
                    await Write(ctx, StatusCodes.Status401Unauthorized, "Unauthorized", AccountStatusMessages.Deleted);
                    return;
                }

                if (status == AccountStatus.Suspended
                    && ctx.User.HasClaim("impersonating", "true") == false)
                {
                    await Write(ctx, StatusCodes.Status403Forbidden, "Account suspended", AccountStatusMessages.Suspended);
                    return;
                }
            }

            await _next(ctx);
        }

        private static bool IsLogout(HttpRequest request)
            => HttpMethods.IsPost(request.Method)
               && request.Path.StartsWithSegments("/api/auth/logout");

        private static async Task Write(HttpContext ctx, int status, string title, string detail)
        {
            ctx.Response.StatusCode = status;
            ctx.Response.ContentType = "application/problem+json";
            await ctx.Response.WriteAsJsonAsync(new
            {
                status,
                title,
                detail
            });
        }
    }
}
