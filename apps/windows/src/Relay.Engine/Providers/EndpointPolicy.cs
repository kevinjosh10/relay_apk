namespace Relay.Engine.Providers;

/// <summary>
/// One rule for every outbound provider call (reasoning and speech): the address must be HTTPS
/// unless it points at this computer, and nothing leaves this computer unless the user turned on
/// "Allow cloud providers" (ADR-0002, offline-first).
/// </summary>
public static class EndpointPolicy
{
    public static bool TryResolve(string? raw, bool allowCloud, out Uri? baseUri, out string reason)
    {
        if (!Uri.TryCreate((raw ?? string.Empty).TrimEnd('/'), UriKind.Absolute, out baseUri)
            || (baseUri.Scheme != Uri.UriSchemeHttps && baseUri.Scheme != Uri.UriSchemeHttp))
        {
            reason = "Enter a full address starting with https://.";
            baseUri = null;
            return false;
        }
        bool local = baseUri.IsLoopback;
        // Plain http only to this computer or a private address on the user's own network (a PC
        // running FreeLLMAPI, say); anything on the internet must be https.
        if (baseUri.Scheme == Uri.UriSchemeHttp && !local && !IsPrivateLan(baseUri.Host))
        {
            reason = "Only https:// addresses are allowed, except for this computer or your own local network.";
            baseUri = null;
            return false;
        }
        if (!local && !allowCloud)
        {
            reason = "Cloud providers are off. Turn on “Allow cloud providers” in API setup to use one.";
            baseUri = null;
            return false;
        }
        reason = string.Empty;
        return true;
    }

    /// <summary>Literal RFC 1918 / link-local IPv4 addresses only (no names, so no DNS lookups here).</summary>
    public static bool IsPrivateLan(string host)
    {
        string[] parts = host.Split('.');
        if (parts.Length != 4 || !parts.All(p => int.TryParse(p, out int n) && n is >= 0 and <= 255 && p.Length <= 3))
        {
            return false;
        }
        int[] n = parts.Select(int.Parse).ToArray();
        return n[0] == 10 || (n[0] == 172 && n[1] is >= 16 and <= 31) || (n[0] == 192 && n[1] == 168) || (n[0] == 169 && n[1] == 254);
    }

    public static Uri Combine(Uri baseUri, string path) => new($"{baseUri.AbsoluteUri.TrimEnd('/')}/{path}");
}
