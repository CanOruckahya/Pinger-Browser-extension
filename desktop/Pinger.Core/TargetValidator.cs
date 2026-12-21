using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace Pinger.Core;

public static partial class TargetValidator
{
    private const int MaxTargetLength = 253;
    private const int MaxPortCount = 32;

    public static readonly IReadOnlyList<int> DefaultPorts = [80, 443, 22, 3389, 8080];

    [GeneratedRegex(@"^(?:(?:25[0-5]|2[0-4]\d|1?\d?\d)\.){3}(?:25[0-5]|2[0-4]\d|1?\d?\d)$")]
    private static partial Regex Ipv4Regex();

    [GeneratedRegex(@"^[A-Za-z0-9\-.:]+$")]
    private static partial Regex AllowedTargetCharsRegex();

    [GeneratedRegex(@"^[A-Za-z0-9](?:[A-Za-z0-9\-]{0,61}[A-Za-z0-9])?(?:\.[A-Za-z0-9](?:[A-Za-z0-9\-]{0,61}[A-Za-z0-9])?)*$")]
    private static partial Regex HostnameRegex();

    [GeneratedRegex(@"^\[([^\]]+)\](?::\d{1,5})?$")]
    private static partial Regex BracketedIpv6Regex();

    public static string? NormalizeTarget(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        string text = raw.Trim();
        text = text.TrimStart('"', '\'', '`', '(', '{', '<');
        text = text.TrimEnd('"', '\'', '`', ')', '}', '>', ',', ';');

        if (text.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            text = text["https://".Length..];
        }
        else if (text.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
        {
            text = text["http://".Length..];
        }

        int sepIdx = text.IndexOfAny(['/', '?', '#']);
        if (sepIdx >= 0)
        {
            text = text[..sepIdx];
        }

        text = text.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        Match bracketMatch = BracketedIpv6Regex().Match(text);
        if (bracketMatch.Success)
        {
            text = bracketMatch.Groups[1].Value;
        }
        else
        {
            text = text.TrimStart('[').TrimEnd(']');
            if (text.Contains(':'))
            {
                int firstColon = text.IndexOf(':');
                int lastColon = text.LastIndexOf(':');
                if (firstColon == lastColon)
                {
                    string hostPart = text[..firstColon];
                    string portPart = text[(firstColon + 1)..];
                    if (int.TryParse(portPart, out int portNum) && portNum is >= 1 and <= 65535 &&
                        (Ipv4Regex().IsMatch(hostPart) || HostnameRegex().IsMatch(hostPart)))
                    {
                        text = hostPart;
                    }
                }
            }
        }

        text = text.Trim();
        return string.IsNullOrEmpty(text) ? null : text;
    }

    public static string? ValidateTarget(string? raw)
    {
        string? normalized = NormalizeTarget(raw);
        if (string.IsNullOrEmpty(normalized) || normalized.Length > MaxTargetLength)
        {
            return null;
        }

        if (!AllowedTargetCharsRegex().IsMatch(normalized))
        {
            return null;
        }

        if (Ipv4Regex().IsMatch(normalized))
        {
            return normalized;
        }

        if (normalized.Contains(':') &&
            IPAddress.TryParse(normalized, out IPAddress? ip) &&
            ip.AddressFamily == AddressFamily.InterNetworkV6)
        {
            return normalized;
        }

        if (HostnameRegex().IsMatch(normalized))
        {
            bool hasAlpha = normalized.Any(char.IsLetter);
            if (hasAlpha)
            {
                return normalized;
            }
        }

        return null;
    }

    public static IReadOnlyList<int> ParsePorts(string? rawPorts)
    {
        if (string.IsNullOrWhiteSpace(rawPorts))
        {
            return DefaultPorts;
        }

        string[] tokens = rawPorts.Split(
            [' ', '\t', '\r', '\n', ',', ';'],
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var seen = new HashSet<int>();
        var ports = new List<int>();

        foreach (string token in tokens)
        {
            if (int.TryParse(token, out int port) && port is >= 1 and <= 65535 && seen.Add(port))
            {
                ports.Add(port);
                if (ports.Count >= MaxPortCount)
                {
                    break;
                }
            }
        }

        return ports;
    }
}
