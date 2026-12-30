namespace PilatesStudio.Web.Extensions;

/// <summary>
/// Dịch vụ giữ ấm server (Keep-Alive): tự động ping /api/health mỗi 14 phút 30 giây (870 giây)
/// khi chạy trên môi trường deploy (Render.com) để hạn chế tình trạng ngủ đông (cold start).
/// </summary>
public sealed class RenderKeepAliveService : BackgroundService
{
    private static readonly TimeSpan PingInterval = TimeSpan.FromMinutes(14) + TimeSpan.FromSeconds(30);
    private readonly IConfiguration _config;
    private readonly ILogger<RenderKeepAliveService> _logger;

    public RenderKeepAliveService(IConfiguration config, ILogger<RenderKeepAliveService> logger)
    {
        _config = config;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var baseUrl = (_config["KeepAlive:PingUrl"]
            ?? Environment.GetEnvironmentVariable("RENDER_EXTERNAL_URL")
            ?? "").Trim().TrimEnd('/');

        if (string.IsNullOrWhiteSpace(baseUrl) || !Uri.TryCreate(baseUrl, UriKind.Absolute, out _))
        {
            return;
        }

        var healthUrl = $"{baseUrl}/api/health";
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        using var timer = new PeriodicTimer(PingInterval);

        _logger.LogInformation("[KeepAlive] Đã bật lịch ping giữ ấm {Url} mỗi 14 phút 30 giây.", healthUrl);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (!await timer.WaitForNextTickAsync(stoppingToken))
                    break;

                using var response = await http.GetAsync(healthUrl, stoppingToken);
                _logger.LogDebug("[KeepAlive] Ping {Url} -> {StatusCode}", healthUrl, (int)response.StatusCode);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning("[KeepAlive] Ping thất bại tạm thời: {Message}", ex.Message);
            }
        }
    }
}

