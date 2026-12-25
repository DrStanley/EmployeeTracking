using EmployeeTracking.Application.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace EmployeeTracking.Infrastructure.BackgroundJobs
{
    public class AutoClockOutJob : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<AutoClockOutJob> _logger;

        public AutoClockOutJob(IServiceScopeFactory scopeFactory, ILogger<AutoClockOutJob> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    await TenantJob.ForEachCompanyAsync(scope.ServiceProvider, async token =>
                    {
                        var service = scope.ServiceProvider.GetRequiredService<IAutoClockOutService>();
                        await service.CloseAllDueAsync(token);
                    }, ct);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogError(ex, "Auto clock-out failed.");
                }

                await Task.Delay(TimeSpan.FromMinutes(1), ct);
            }
        }
    }
}
