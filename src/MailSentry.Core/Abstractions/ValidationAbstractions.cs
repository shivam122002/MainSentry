using MailSentry.Core.Models;
using MailSentry.Core.Enums;

namespace MailSentry.Core.Abstractions;

public interface IEmailSyntaxValidator
{
    SyntaxValidationResult Validate(string email);
}

public interface IEmailValidator
{
    Task<EmailValidationResult> ValidateAsync(
        string email,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<EmailValidationResult>> ValidateBulkAsync(
        IEnumerable<string> emails,
        CancellationToken cancellationToken = default);
}

public interface IDomainValidator
{
    ValidationStatus Validate(string domain);
}

public interface IDnsValidator
{
    Task<DnsValidationResult> ValidateAsync(
        string domain,
        CancellationToken cancellationToken = default);
}

public interface IMxRecordValidator
{
    Task<MxValidationResult> ValidateAsync(
        string domain,
        CancellationToken cancellationToken = default);
}

public interface ISmtpVerifier
{
    Task<SmtpVerificationResult> VerifyAsync(
        string email,
        IReadOnlyList<string> mxHosts,
        CancellationToken cancellationToken = default);
}

public interface ICatchAllDetector
{
    Task<CatchAllStatus> DetectAsync(
        string domain,
        IReadOnlyList<string> mxHosts,
        CancellationToken cancellationToken = default);
}

public interface IDisposableEmailDetector
{
    bool IsDisposable(string domain);
}

public interface IFreeEmailProviderDetector
{
    bool TryGetProvider(string domain, out string? providerName);
}

public interface IRoleBasedEmailDetector
{
    bool IsRoleBased(string localPart);
}

public interface ITypoDetector
{
    string? Suggest(string domain);
}

public interface ISpfValidator
{
    Task<AuthenticationRecordResult> ValidateAsync(
        string domain,
        CancellationToken cancellationToken = default);
}

public interface IDmarcValidator
{
    Task<AuthenticationRecordResult> ValidateAsync(
        string domain,
        CancellationToken cancellationToken = default);
}

public interface IEmailRiskAnalyzer
{
    RiskAssessment Analyze(EmailValidationResult result);
}
