namespace FluentBitwarden.Ui.Infrastructure.Extensions;

/// <summary>
/// Splits a login URI value into the text before the host, the host itself, and the text after it,
/// preserving the user's exact text so that the three parts always concatenate to the original value.
/// </summary>
public static class LoginUriDisplay
{
    private const string SchemeSeparator = "://";

    public static string GetLeading(string value)
    {
        var (start, _) = FindHost(value);
        return start < 0 ? value : value[..start];
    }

    public static string GetHost(string value)
    {
        var (start, length) = FindHost(value);
        return start < 0 ? string.Empty : value.Substring(start, length);
    }

    public static string GetTrailing(string value)
    {
        var (start, length) = FindHost(value);
        return start < 0 ? string.Empty : value[(start + length)..];
    }

    private static readonly (int Start, int Length) NotFound = (-1, 0);

    private static (int Start, int Length) FindHost(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return NotFound;

        if (!TryGetWebUri(value, out var uri) || uri.Host.Length == 0)
            return NotFound;

        int searchStart = 0;
        int schemeIndex = value.IndexOf(SchemeSeparator, StringComparison.Ordinal);
        if (schemeIndex >= 0)
            searchStart = schemeIndex + SchemeSeparator.Length;

        int authorityEnd = value.IndexOf('/', searchStart);
        if (authorityEnd < 0)
            authorityEnd = value.Length;

        if (authorityEnd > searchStart)
        {
            int userInfoEnd = value.LastIndexOf('@', authorityEnd - 1, authorityEnd - searchStart);
            if (userInfoEnd >= 0)
                searchStart = userInfoEnd + 1;
        }

        int hostIndex = value.IndexOf(uri.Host, searchStart, StringComparison.OrdinalIgnoreCase);
        return hostIndex < 0 ? NotFound : (hostIndex, uri.Host.Length);
    }

    /// <summary>
    /// Single source of truth for whether a login URI value is a web address. Accepts explicit http/https URIs
    /// and scheme-less hosts (optionally with a port); rejects other schemes such as <c>mailto:</c> or <c>androidapp://</c>.
    /// </summary>
    public static bool TryGetWebUri(string value, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Uri? uri)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            uri = null;
            return false;
        }

        if (Uri.TryCreate(value, UriKind.Absolute, out uri) && IsWebScheme(uri))
            return true;

        if (!value.Contains(SchemeSeparator, StringComparison.Ordinal) &&
            IsSchemeLessHostCandidate(value) &&
            Uri.TryCreate("https://" + value, UriKind.Absolute, out uri) &&
            IsWebScheme(uri) &&
            uri.Host.Length > 0)
        {
            return true;
        }

        uri = null;
        return false;
    }

    // Without a "://", a ':' is only part of a web address when it introduces a port (host.com:8443/path).
    // Anything else, such as mailto:foo@bar.com, is a non-web scheme. Only the authority (before the first
    // '/', '?' or '#') is inspected, so a ':' in the path or query does not disqualify the value.
    private static bool IsSchemeLessHostCandidate(string value)
    {
        int authorityEnd = value.AsSpan().IndexOfAny('/', '?', '#');
        if (authorityEnd < 0)
            authorityEnd = value.Length;

        int colon = value.IndexOf(':', 0, authorityEnd);
        if (colon < 0)
            return true;

        int digitsEnd = colon + 1;
        while (digitsEnd < value.Length && char.IsAsciiDigit(value[digitsEnd]))
            digitsEnd++;

        if (digitsEnd == colon + 1)
            return false;

        return digitsEnd == value.Length || value[digitsEnd] is '/' or '?' or '#';
    }

    private static bool IsWebScheme(Uri uri) =>
        string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);
}
