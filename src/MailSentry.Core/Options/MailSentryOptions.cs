namespace MailSentry.Core.Options;

public sealed class MailSentryOptions
{
    public bool EnableSyntaxCheck { get; set; } = true;
    public bool EnableDomainCheck { get; set; } = true;
    public bool EnableDnsCheck { get; set; } = true;
    public bool EnableMxCheck { get; set; } = true;
    public bool EnableSmtpCheck { get; set; }
    public bool EnableDisposableCheck { get; set; } = true;
    public bool EnableFreeProviderCheck { get; set; } = true;
    public bool EnableRoleBasedCheck { get; set; } = true;
    public bool EnableCatchAllCheck { get; set; }
    public bool EnableSpfCheck { get; set; } = true;
    public bool EnableDmarcCheck { get; set; } = true;
    public bool EnableTypoCheck { get; set; } = true;
    public bool EnablePiiSafeLogging { get; set; } = true;

    public int MaximumBulkSize { get; set; } = 100;
    public int BulkConcurrency { get; set; } = 5;
    public int NetworkTimeoutMilliseconds { get; set; } = 5_000;
    public int MaximumEmailLength { get; set; } = 254;
    public int MaximumMxHosts { get; set; } = 10;

    public string SmtpSenderAddress { get; set; } = "mail-sentry@localhost";
    public int SmtpConnectionTimeoutMilliseconds { get; set; } = 5_000;
    public bool AllowPrivateNetworkDnsTargets { get; set; }
    public IReadOnlyCollection<string> CustomDisposableDomains { get; set; } =
        Array.Empty<string>();
    public IReadOnlyDictionary<string, string> CustomFreeProviders { get; set; } =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyCollection<string> CustomRoleBasedPrefixes { get; set; } =
        Array.Empty<string>();
}
