using Microsoft.Extensions.Options;
using MicroMobility.Web.Models;

namespace MicroMobility.Web.Services;

/// <summary>Фонова перевірка строку дії бронювань (UC-06): прострочені бронювання переходять у «expired», транспорт звільняється.</summary>
public class BookingExpiryService : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<BookingExpiryService> _log;
    private readonly AppSettings _cfg;

    public BookingExpiryService(IServiceScopeFactory scopes, ILogger<BookingExpiryService> log, IOptions<AppSettings> cfg)
    { _scopes = scopes; _log = log; _cfg = cfg.Value; }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopes.CreateScope();
                var n = await scope.ServiceProvider.GetRequiredService<BookingService>().ExpireDueAsync();
                if (n > 0) _log.LogInformation("Прострочено бронювань: {Count}", n);
            }
            catch (Exception ex) { _log.LogWarning(ex, "Помилка фонової перевірки бронювань"); }
            await Task.Delay(TimeSpan.FromSeconds(Math.Max(5, _cfg.ExpirySweepSeconds)), stoppingToken);
        }
    }
}
