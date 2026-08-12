using System.Reflection;

namespace CtoCSharpProxyFmu;

/// <summary>
/// Потокобезопасный снимок последнего health-отчёта (фоновый опрос Delphi/FMU).
/// </summary>
public sealed class HealthSnapshotStore
{
    private readonly object _lock = new();
    private HealthReport? _report;
    private DateTimeOffset? _checkedAtUtc;

    public void Update(HealthReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        lock (_lock)
        {
            _report = CloneReport(report, fromCache: false, checkedAt: null);
            _checkedAtUtc = DateTimeOffset.UtcNow;
        }
    }

    /// <summary>
    /// Отчёт для GET /health?cached=1. Proxy всегда status=up; kkt/fmu из снимка.
    /// </summary>
    public HealthReport GetCachedOrEmpty(Config config)
    {
        lock (_lock)
        {
            if (_report is not null && _checkedAtUtc is not null)
            {
                return CloneReport(_report, fromCache: true, checkedAt: _checkedAtUtc);
            }
        }

        return new HealthReport
        {
            Result = 1,
            Description = "OK",
            Service = "cto_csharp_proxyfmu",
            Status = "up",
            Version = GetAssemblyVersion(),
            Kkt = new KktHealth
            {
                Reachable = false,
                Status = "unknown",
                Host = config.KktHost,
                Port = config.KktPort,
                FromCache = true
            },
            Fmu = new FmuHealth
            {
                Reachable = false,
                Status = "unknown",
                Host = config.TargetHost,
                Port = config.TargetPort
            }
        };
    }

    private static HealthReport CloneReport(HealthReport source, bool fromCache, DateTimeOffset? checkedAt)
    {
        var checkedAtIso = checkedAt?.UtcDateTime.ToString("o");
        return new HealthReport
        {
            Result = source.Result,
            Description = source.Description,
            Service = source.Service,
            Status = source.Status,
            Version = source.Version,
            Kkt = new KktHealth
            {
                Reachable = source.Kkt.Reachable,
                Status = source.Kkt.Status,
                Host = source.Kkt.Host,
                Port = source.Kkt.Port,
                Version = source.Kkt.Version,
                Error = source.Kkt.Error,
                FromCache = fromCache ? true : null,
                CheckedAt = fromCache ? checkedAtIso : null
            },
            Fmu = new FmuHealth
            {
                Reachable = source.Fmu.Reachable,
                Status = source.Fmu.Status,
                Host = source.Fmu.Host,
                Port = source.Fmu.Port,
                Error = source.Fmu.Error
            }
        };
    }

    private static string GetAssemblyVersion()
    {
        return Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "0.0.0.0";
    }
}
