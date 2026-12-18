using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Pinger.Core;

public static class NetworkDiagnosticsEngine
{
    public static async Task RunPingAsync(
        string target,
        int count,
        int timeoutMs,
        int intervalMs,
        Action<string, LogLevel> onLine,
        Action<PingSample> onSample,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(target);
        ArgumentNullException.ThrowIfNull(onLine);
        ArgumentNullException.ThrowIfNull(onSample);

        int seq = 0;
        using var ping = new Ping();

        while (!ct.IsCancellationRequested && (count <= 0 || seq < count))
        {
            seq++;
            PingSample sample;
            string line;
            LogLevel level;

            try
            {
                PingReply reply = await ping
                    .SendPingAsync(target, timeoutMs)
                    .WaitAsync(ct)
                    .ConfigureAwait(false);

                if (reply.Status == IPStatus.Success)
                {
                    int rtt = (int)reply.RoundtripTime;
                    int ttl = reply.Options?.Ttl ?? 0;
                    string addr = reply.Address?.ToString() ?? target;
                    int len = reply.Buffer?.Length ?? 32;

                    line = $"Reply from {addr}: bytes={len} time={rtt}ms TTL={ttl}";
                    level = LogLevel.Ok;
                    sample = new PingSample(seq, true, rtt, ttl, addr, "Success", DateTimeOffset.Now);
                }
                else
                {
                    string statusText = reply.Status.ToString();
                    line = $"Request timed out. ({statusText})";
                    level = LogLevel.Fail;
                    sample = new PingSample(seq, false, null, null, target, statusText, DateTimeOffset.Now);
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                string detail = ex.InnerException?.Message ?? ex.Message;
                line = $"Request timed out. ({detail})";
                level = LogLevel.Fail;
                sample = new PingSample(seq, false, null, null, target, detail, DateTimeOffset.Now);
            }

            if (ct.IsCancellationRequested)
            {
                break;
            }

            onLine(line, level);
            onSample(sample);

            if (count <= 0 || seq < count)
            {
                try
                {
                    await Task.Delay(intervalMs, ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }

    public static async Task RunTracertAsync(
        string target,
        int maxHops,
        int timeoutMs,
        Action<string, LogLevel> onLine,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(target);
        ArgumentNullException.ThrowIfNull(onLine);

        onLine($"Tracing route to {target} (max {maxHops} hops)...", LogLevel.Info);

        using var ping = new Ping();
        byte[] buf = new byte[32];

        for (int ttl = 1; ttl <= maxHops && !ct.IsCancellationRequested; ttl++)
        {
            var opt = new PingOptions(ttl, true);
            var times = new string[3];
            string? hopAddr = null;
            bool reachedDest = false;

            for (int probe = 0; probe < 3; probe++)
            {
                if (ct.IsCancellationRequested)
                {
                    return;
                }

                try
                {
                    PingReply reply = await ping
                        .SendPingAsync(target, timeoutMs, buf, opt)
                        .WaitAsync(ct)
                        .ConfigureAwait(false);

                    if (reply.Status is IPStatus.Success or IPStatus.TtlExpired)
                    {
                        times[probe] = $"{reply.RoundtripTime} ms";
                        hopAddr = reply.Address?.ToString() ?? hopAddr;
                        if (reply.Status == IPStatus.Success)
                        {
                            reachedDest = true;
                        }
                    }
                    else
                    {
                        times[probe] = "*";
                    }
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    return;
                }
                catch
                {
                    times[probe] = "*";
                }
            }

            string hopDisplay = "*";
            if (!string.IsNullOrEmpty(hopAddr))
            {
                hopDisplay = hopAddr;
                try
                {
                    Task<IPHostEntry> dnsTask = Dns.GetHostEntryAsync(hopAddr);
                    Task completed = await Task.WhenAny(dnsTask, Task.Delay(350, ct)).ConfigureAwait(false);
                    if (completed == dnsTask && dnsTask.Status == TaskStatus.RanToCompletion)
                    {
                        string hostName = dnsTask.Result.HostName;
                        if (!string.IsNullOrEmpty(hostName) &&
                            !string.Equals(hostName, hopAddr, StringComparison.OrdinalIgnoreCase))
                        {
                            hopDisplay = $"{hostName} [{hopAddr}]";
                        }
                    }
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    return;
                }
                catch
                {
                    // Reverse PTR lookup failure should not block traceroute output
                }
            }

            string line = $"{ttl,2}  {times[0],-10} {times[1],-10} {times[2],-10}  {hopDisplay}";
            bool allTimeout = times[0] == "*" && times[1] == "*" && times[2] == "*";
            onLine(line, allTimeout ? LogLevel.Fail : LogLevel.Ok);

            if (reachedDest)
            {
                onLine("Trace complete.", LogLevel.Ok);
                return;
            }
        }
    }

    public static async Task RunPortScanAsync(
        string target,
        IReadOnlyList<int> ports,
        int timeoutMs,
        Action<string, LogLevel> onLine,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(target);
        ArgumentNullException.ThrowIfNull(ports);
        ArgumentNullException.ThrowIfNull(onLine);

        onLine($"TCP Port Scan: {target} ({ports.Count} ports, timeout {timeoutMs}ms)...", LogLevel.Info);

        int openCount = 0;
        foreach (int port in ports)
        {
            if (ct.IsCancellationRequested)
            {
                return;
            }

            var sw = Stopwatch.StartNew();
            using var tcp = new TcpClient();
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(timeoutMs);

            try
            {
                await tcp.ConnectAsync(target, port, timeoutCts.Token).ConfigureAwait(false);
                sw.Stop();
                openCount++;
                onLine($"[OPEN]    {target}:{port,-5}  ({sw.ElapsedMilliseconds}ms)", LogLevel.Ok);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
            catch (OperationCanceledException)
            {
                sw.Stop();
                onLine($"[CLOSED]  {target}:{port,-5}  (Timeout / Filtered)", LogLevel.Fail);
            }
            catch (SocketException)
            {
                sw.Stop();
                onLine($"[CLOSED]  {target}:{port,-5}  (Refused / Unreachable)", LogLevel.Fail);
            }
            catch (Exception ex)
            {
                sw.Stop();
                onLine($"[CLOSED]  {target}:{port,-5}  ({ex.Message})", LogLevel.Fail);
            }
        }

        onLine($"Port scan complete: {openCount}/{ports.Count} open.", openCount > 0 ? LogLevel.Ok : LogLevel.Warn);
    }

    public static async Task RunDnsLookupAsync(
        string target,
        Action<string, LogLevel> onLine,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(target);
        ArgumentNullException.ThrowIfNull(onLine);

        onLine($"DNS Lookup: {target}", LogLevel.Info);

        try
        {
            bool isIp = IPAddress.TryParse(target, out _);
            IPHostEntry entry = await Dns.GetHostEntryAsync(target, ct).ConfigureAwait(false);

            if (!string.IsNullOrEmpty(entry.HostName))
            {
                onLine($"HostName   : {entry.HostName}", LogLevel.Info);
            }

            if (entry.Aliases is { Length: > 0 })
            {
                onLine($"Aliases    : {string.Join(", ", entry.Aliases)}", LogLevel.Info);
            }

            IPAddress[] addresses = await Dns.GetHostAddressesAsync(target, ct).ConfigureAwait(false);
            string[] ipv4 = addresses
                .Where(a => a.AddressFamily == AddressFamily.InterNetwork)
                .Select(a => a.ToString())
                .Distinct()
                .ToArray();
            string[] ipv6 = addresses
                .Where(a => a.AddressFamily == AddressFamily.InterNetworkV6)
                .Select(a => a.ToString())
                .Distinct()
                .ToArray();

            if (ipv4.Length > 0)
            {
                onLine($"IPv4 (A)   : {string.Join(", ", ipv4)}", LogLevel.Info);
            }
            if (ipv6.Length > 0)
            {
                onLine($"IPv6 (AAAA): {string.Join(", ", ipv6)}", LogLevel.Info);
            }

            if (isIp && string.Equals(entry.HostName, target, StringComparison.OrdinalIgnoreCase))
            {
                onLine("Reverse PTR: Kayit bulunamadi", LogLevel.Warn);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return;
        }
        catch (Exception ex)
        {
            onLine($"DNS Error  : {ex.Message}", LogLevel.Fail);
        }

        onLine("DNS lookup complete.", LogLevel.Ok);
    }
}
