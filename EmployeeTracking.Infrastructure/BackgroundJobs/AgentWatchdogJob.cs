using EmployeeTracking.Application.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace EmployeeTracking.Infrastructure.BackgroundJobs
{
    public class AgentWatchdogJob : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<AgentWatchdogJob> _logger;

        public AgentWatchdogJob(IServiceScopeFactory scopeFactory, ILogger<AgentWatchdogJob> logger)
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
                        var service = scope.ServiceProvider.GetRequiredService<IAgentWatchdogService>();
                        await service.CloseMissingAgentsAsync(token);
                    }, ct);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogError(ex, "Desktop agent watchdog failed.");
                }

                await Task.Delay(TimeSpan.FromMinutes(1), ct);
            }
        }
    }
}
