using MailSentry.Core.Enums;

namespace MailSentry.Core.Models;

public sealed record EmailValidationResult
{
    public required string Email { get; init; }
    public string? NormalizedEmail { get; init; }
    public OverallStatus OverallStatus { get; init; } = OverallStatus.Unknown;
    public ValidationStatus SyntaxStatus { get; init; } = ValidationStatus.Unknown;
    public ValidationStatus DomainStatus { get; init; } = ValidationStatus.Unknown;
    public ValidationStatus DnsStatus { get; init; } = ValidationStatus.Unknown;
    public ValidationStatus MxStatus { get; init; } = ValidationStatus.Unknown;
    public SmtpStatus SmtpStatus { get; init; } = SmtpStatus.Unknown;
    public MailboxStatus MailboxStatus { get; init; } = MailboxStatus.Unknown;
    public bool IsDisposable { get; init; }
    public bool IsFreeProvider { get; init; }
    public string? ProviderName { get; init; }
    public bool IsRoleBased { get; init; }
    public bool IsCatchAll { get; init; }
    public bool HasSpf { get; init; }
    public bool HasDmarc { get; init; }
    public string? SuggestedDomain { get; init; }
    public int RiskScore { get; init; }
    public RiskLevel RiskLevel { get; init; } = RiskLevel.None;
    public TimeSpan ValidationDuration { get; init; }
    public DateTimeOffset CheckedAt { get; init; } = DateTimeOffset.UtcNow;
    public IReadOnlyList<string> Errors { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> Warnings { get; init; } = Array.Empty<string>();
    public IReadOnlyList<CheckResult> IndividualCheckResults { get; init; } = Array.Empty<CheckResult>();
}
