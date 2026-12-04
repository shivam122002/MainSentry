using MailSentry.Core.Abstractions;
using MailSentry.Core.Options;

namespace MailSentry.Disposable.Services;

public sealed class DisposableEmailDetector : IDisposableEmailDetector
{
    private readonly HashSet<string> _domains;
    public string DatasetVersion { get; } = "2026-12-04";

    public DisposableEmailDetector(MailSentryOptions options)
    {
        var bundled = new[]
        {
            "10minutemail.com",
            "guerrillamail.com",
            "mailinator.com",
            "tempmail.com",
            "throwawaymail.com",
            "yopmail.com"
        };

        _domains = new HashSet<string>(
            bundled.Concat(options.CustomDisposableDomains),
            StringComparer.OrdinalIgnoreCase);
    }

    public bool IsDisposable(string domain)
    {
        var current = domain.TrimEnd('.').ToLowerInvariant();
        return _domains.Any(disposable =>
            current.Equals(disposable, StringComparison.OrdinalIgnoreCase) ||
            current.EndsWith("." + disposable, StringComparison.OrdinalIgnoreCase));
    }
}

public sealed class FreeEmailProviderDetector : IFreeEmailProviderDetector
{
    private readonly Dictionary<string, string> _providers;

    public FreeEmailProviderDetector(MailSentryOptions options)
    {
        var defaults = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["gmail.com"] = "Gmail",
            ["googlemail.com"] = "Gmail",
            ["yahoo.com"] = "Yahoo",
            ["yahoo.co.uk"] = "Yahoo",
            ["outlook.com"] = "Microsoft Outlook",
            ["hotmail.com"] = "Microsoft Hotmail",
            ["live.com"] = "Microsoft Live",
            ["icloud.com"] = "Apple iCloud",
            ["me.com"] = "Apple iCloud",
            ["proton.me"] = "Proton Mail",
            ["protonmail.com"] = "Proton Mail"
        };

        var combined = new Dictionary<string, string>(defaults, StringComparer.OrdinalIgnoreCase);
        foreach (var provider in options.CustomFreeProviders)
        {
            combined[provider.Key] = provider.Value;
        }

        _providers = combined;
    }

    public bool TryGetProvider(string domain, out string? providerName)
    {
        return _providers.TryGetValue(domain.TrimEnd('.'), out providerName);
    }
}

public sealed class RoleBasedEmailDetector : IRoleBasedEmailDetector
{
    private readonly HashSet<string> _prefixes;

    public RoleBasedEmailDetector(MailSentryOptions options)
    {
        var defaults = new[]
        {
            "admin", "support", "info", "sales", "contact", "billing",
            "webmaster", "noreply", "postmaster", "hostmaster", "security"
        };

        _prefixes = new HashSet<string>(
            defaults.Concat(options.CustomRoleBasedPrefixes),
            StringComparer.OrdinalIgnoreCase);
    }

    public bool IsRoleBased(string localPart)
    {
        var prefix = localPart.Split('+', '.', '_', '-')[0];
        return _prefixes.Contains(prefix);
    }
}

public sealed class TypoDetector : ITypoDetector
{
    private static readonly Dictionary<string, string> Suggestions =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["gmial.com"] = "gmail.com",
            ["gmai.com"] = "gmail.com",
            ["gmal.com"] = "gmail.com",
            ["yaho.com"] = "yahoo.com",
            ["yahooo.com"] = "yahoo.com",
            ["hotmial.com"] = "hotmail.com",
            ["outlok.com"] = "outlook.com"
        };

    public string? Suggest(string domain)
    {
        return Suggestions.TryGetValue(domain.TrimEnd('.'), out var suggestion)
            ? suggestion
            : null;
    }
}
