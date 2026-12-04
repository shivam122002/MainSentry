using MailSentry.Core.Enums;

namespace MailSentry.Core.Models;

public sealed record DnsLookupStatus(
    bool Queried,
    CheckStatus Status,
    IReadOnlyList<string> Values,
    string? Error = null);

public sealed record DnsValidationResult(
    ValidationStatus Status,
    DnsLookupStatus A,
    DnsLookupStatus Aaaa,
    DnsLookupStatus Mx,
    DnsLookupStatus Txt,
    DnsLookupStatus Ns,
    IReadOnlyList<string> Warnings);

public sealed record MxHost(string Host, int Priority);

public sealed record MxValidationResult(
    ValidationStatus Status,
    IReadOnlyList<MxHost> Hosts,
    bool IsNullMx,
    bool AaaaFallbackChecked,
    string? Summary);

public sealed record SmtpVerificationResult(
    SmtpStatus Status,
    MailboxStatus MailboxStatus,
    string? Summary,
    IReadOnlyList<string> Warnings);

public enum CatchAllStatus
{
    Unknown,
    Yes,
    No,
    Unsupported
}

public sealed record AuthenticationRecordResult(
    ValidationStatus Status,
    bool RecordFound,
    IReadOnlyList<string> Records,
    bool IsMalformed,
    string? Summary);

public sealed record RiskAssessment(
    int Score,
    RiskLevel Level,
    IReadOnlyList<string> Reasons);
