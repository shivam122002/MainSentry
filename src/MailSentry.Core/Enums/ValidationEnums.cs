namespace MailSentry.Core.Enums;

public enum OverallStatus
{
    Unknown,
    Valid,
    Invalid,
    Risky
}

public enum ValidationStatus
{
    Unknown,
    Valid,
    Invalid,
    TemporaryFailure,
    Unsupported
}

public enum CheckStatus
{
    NotRun,
    Passed,
    Failed,
    Unknown,
    TemporaryFailure
}

public enum SmtpStatus
{
    Unknown,
    Accepted,
    Rejected,
    TemporaryFailure,
    ConnectionFailed,
    Unsupported
}

public enum MailboxStatus
{
    Unknown,
    LikelyDeliverable,
    Rejected
}

public enum RiskLevel
{
    None,
    Low,
    Medium,
    High,
    Critical
}
