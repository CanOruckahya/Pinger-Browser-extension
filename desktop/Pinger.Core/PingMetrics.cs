using System.Text;

namespace Pinger.Core;

public enum LogLevel
{
    Normal,
    Ok,
    Fail,
    Info,
    Warn,
    Meta
}

public enum DiagnosticTool
{
    Ping,
    Tracert,
    Port,
    Dns
}

public enum WatchAlertKind
{
    None,
    Down,
    Recovered
}

public enum HostWatchState
{
    Unknown,
    Online,
    Offline
}

public sealed record PingSample(
    int Seq,
    bool Ok,
    int? RttMs,
    int? Ttl,
    string Address,
    string StatusText,
    DateTimeOffset Timestamp);

public sealed record PingStatsSnapshot(
    int Sent,
    int Received,
    int Lost,
    int LossPercent,
    PingSample? LastSample,
    int? MinRtt,
    int? MaxRtt,
    int? AvgRtt,
    IReadOnlyList<PingSample> Samples);

public sealed class PingStatsTracker
{
    public const int MaxStoredSamples = 30;
    public const int DownAlertThreshold = 3;

    private readonly object _sync = new();
    private readonly List<PingSample> _samples = new(MaxStoredSamples);
    private readonly List<int> _rtts = new();
    private int _sent;
    private int _received;
    private int _lost;
    private int _failCount;
    private HostWatchState _watchState = HostWatchState.Unknown;

    public int Sent
    {
        get { lock (_sync) return _sent; }
    }

    public int Received
    {
        get { lock (_sync) return _received; }
    }

    public int Lost
    {
        get { lock (_sync) return _lost; }
    }

    public int LossPercent
    {
        get { lock (_sync) return _sent > 0 ? (int)Math.Round((double)_lost / _sent * 100.0) : 0; }
    }

    public PingSample? LastSample
    {
        get { lock (_sync) return _samples.Count > 0 ? _samples[^1] : null; }
    }

    public HostWatchState WatchState
    {
        get { lock (_sync) return _watchState; }
    }

    public int? MinRtt
    {
        get { lock (_sync) return _rtts.Count > 0 ? _rtts.Min() : null; }
    }

    public int? MaxRtt
    {
        get { lock (_sync) return _rtts.Count > 0 ? _rtts.Max() : null; }
    }

    public int? AvgRtt
    {
        get { lock (_sync) return _rtts.Count > 0 ? (int)Math.Round(_rtts.Average()) : null; }
    }

    public IReadOnlyList<PingSample> Samples
    {
        get { lock (_sync) return _samples.ToArray(); }
    }

    public PingStatsSnapshot GetSnapshot()
    {
        lock (_sync)
        {
            int lossPct = _sent > 0 ? (int)Math.Round((double)_lost / _sent * 100.0) : 0;
            PingSample? last = _samples.Count > 0 ? _samples[^1] : null;
            int? min = _rtts.Count > 0 ? _rtts.Min() : null;
            int? max = _rtts.Count > 0 ? _rtts.Max() : null;
            int? avg = _rtts.Count > 0 ? (int)Math.Round(_rtts.Average()) : null;
            return new PingStatsSnapshot(
                _sent,
                _received,
                _lost,
                lossPct,
                last,
                min,
                max,
                avg,
                _samples.ToArray());
        }
    }

    public WatchAlertKind RecordSample(PingSample sample)
    {
        ArgumentNullException.ThrowIfNull(sample);

        lock (_sync)
        {
            _sent++;
            if (sample.Ok)
            {
                _received++;
                if (sample.RttMs.HasValue)
                {
                    _rtts.Add(sample.RttMs.Value);
                }
            }
            else
            {
                _lost++;
            }

            if (_samples.Count >= MaxStoredSamples)
            {
                _samples.RemoveAt(0);
            }
            _samples.Add(sample);

            if (!sample.Ok)
            {
                _failCount++;
                if (_failCount >= DownAlertThreshold)
                {
                    if (_watchState == HostWatchState.Online)
                    {
                        _watchState = HostWatchState.Offline;
                        return WatchAlertKind.Down;
                    }

                    if (_watchState == HostWatchState.Unknown)
                    {
                        _watchState = HostWatchState.Offline;
                    }
                }
                return WatchAlertKind.None;
            }

            _failCount = 0;
            if (_watchState == HostWatchState.Offline)
            {
                _watchState = HostWatchState.Online;
                return WatchAlertKind.Recovered;
            }

            _watchState = HostWatchState.Online;
            return WatchAlertKind.None;
        }
    }

    public void Reset()
    {
        lock (_sync)
        {
            _samples.Clear();
            _rtts.Clear();
            _sent = 0;
            _received = 0;
            _lost = 0;
            _failCount = 0;
            _watchState = HostWatchState.Unknown;
        }
    }

    public string BuildSummaryHeader(string target, DiagnosticTool tool)
    {
        PingStatsSnapshot snap = GetSnapshot();
        var sb = new StringBuilder();
        string toolLabel = tool switch
        {
            DiagnosticTool.Ping => "Ping",
            DiagnosticTool.Tracert => "Tracert",
            DiagnosticTool.Port => "Port Test",
            DiagnosticTool.Dns => "DNS Lookup",
            _ => "Pinger"
        };

        sb.AppendLine($"=== Pinger ({toolLabel}) — {target} ===");
        if (tool == DiagnosticTool.Ping && snap.Sent > 0)
        {
            string avgStr = snap.AvgRtt.HasValue ? $"{snap.AvgRtt.Value} ms" : "-";
            string minMaxStr = snap.MinRtt.HasValue && snap.MaxRtt.HasValue
                ? $"{snap.MinRtt.Value} / {snap.MaxRtt.Value} ms"
                : "-";
            sb.AppendLine(
                $"Gönderilen: {snap.Sent} | Alınan: {snap.Received} | Kayıp: {snap.Lost} (%{snap.LossPercent}) | Ort: {avgStr} | Min/Maks: {minMaxStr}");
        }
        return sb.ToString();
    }
}
