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
        if (baseUri.Scheme == Uri.UriSchemeHttp && !local)
        {
            reason = "Only https:// addresses are allowed, except for this computer.";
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

    public static Uri Combine(Uri baseUri, string path) => new($"{baseUri.AbsoluteUri.TrimEnd('/')}/{path}");
}
