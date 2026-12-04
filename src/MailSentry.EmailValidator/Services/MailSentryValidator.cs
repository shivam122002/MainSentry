using System.Diagnostics;
using Microsoft.Extensions.Options;
using MailSentry.Core.Abstractions;
using MailSentry.Core.Enums;
using MailSentry.Core.Models;
using MailSentry.Core.Options;

namespace MailSentry.EmailValidator.Services;

public sealed class MailSentryValidator : IEmailValidator
{
    private static readonly string[] InvalidSyntaxReasons = ["Invalid syntax."];

    private readonly IEmailSyntaxValidator _syntaxValidator;
    private readonly MailSentryOptions _options;
    private readonly IDomainValidator? _domainValidator;
    private readonly IDnsValidator? _dnsValidator;
    private readonly IMxRecordValidator? _mxValidator;
    private readonly ISmtpVerifier? _smtpVerifier;
    private readonly IDisposableEmailDetector? _disposableDetector;
    private readonly IFreeEmailProviderDetector? _freeProviderDetector;
    private readonly IRoleBasedEmailDetector? _roleBasedDetector;
    private readonly ITypoDetector? _typoDetector;
    private readonly ISpfValidator? _spfValidator;
    private readonly IDmarcValidator? _dmarcValidator;
    private readonly ICatchAllDetector? _catchAllDetector;
    private readonly IEmailRiskAnalyzer? _riskAnalyzer;

    public MailSentryValidator(
        IEmailSyntaxValidator syntaxValidator,
        IOptions<MailSentryOptions> options)
    {
        ArgumentNullException.ThrowIfNull(syntaxValidator);
        ArgumentNullException.ThrowIfNull(options);
        _syntaxValidator = syntaxValidator;
        _options = options.Value;
    }

    public MailSentryValidator(
        IEmailSyntaxValidator syntaxValidator,
        IOptions<MailSentryOptions> options,
        IDomainValidator domainValidator,
        IDnsValidator dnsValidator,
        IMxRecordValidator mxValidator,
        ISmtpVerifier smtpVerifier,
        IDisposableEmailDetector disposableDetector,
        IFreeEmailProviderDetector freeProviderDetector,
        IRoleBasedEmailDetector roleBasedDetector,
        ITypoDetector typoDetector,
        ISpfValidator spfValidator,
        IDmarcValidator dmarcValidator,
        ICatchAllDetector catchAllDetector,
        IEmailRiskAnalyzer riskAnalyzer)
        : this(syntaxValidator, options)
    {
        _domainValidator = domainValidator;
        _dnsValidator = dnsValidator;
        _mxValidator = mxValidator;
        _smtpVerifier = smtpVerifier;
        _disposableDetector = disposableDetector;
        _freeProviderDetector = freeProviderDetector;
        _roleBasedDetector = roleBasedDetector;
        _typoDetector = typoDetector;
        _spfValidator = spfValidator;
        _dmarcValidator = dmarcValidator;
        _catchAllDetector = catchAllDetector;
        _riskAnalyzer = riskAnalyzer;
    }

    public async Task<EmailValidationResult> ValidateAsync(
        string email,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(email);

        var stopwatch = Stopwatch.StartNew();
        cancellationToken.ThrowIfCancellationRequested();

        var syntax = _syntaxValidator.Validate(email);
        var parts = syntax.Parts;
        var domainStatus = parts is null
            ? ValidationStatus.Invalid
            : ValidationStatus.Unknown;
        var dnsStatus = ValidationStatus.Unknown;
        var mxStatus = ValidationStatus.Unknown;
        var smtpStatus = SmtpStatus.Unknown;
        var mailboxStatus = MailboxStatus.Unknown;
        var isDisposable = false;
        var isFreeProvider = false;
        var providerName = (string?)null;
        var isRoleBased = false;
        var isCatchAll = false;
        var hasSpf = false;
        var hasDmarc = false;
        var suggestedDomain = (string?)null;
        DnsValidationResult? dnsResult = null;
        MxValidationResult? mxResult = null;
        SmtpVerificationResult? smtpResult = null;
        AuthenticationRecordResult? spfResult = null;
        AuthenticationRecordResult? dmarcResult = null;

        if (parts is not null)
        {
            isDisposable = _options.EnableDisposableCheck &&
                _disposableDetector?.IsDisposable(parts.Domain) == true;
            isFreeProvider = _options.EnableFreeProviderCheck &&
                _freeProviderDetector?.TryGetProvider(parts.Domain, out providerName) == true;
            isRoleBased = _options.EnableRoleBasedCheck &&
                _roleBasedDetector?.IsRoleBased(parts.LocalPart) == true;
            suggestedDomain = _options.EnableTypoCheck
                ? _typoDetector?.Suggest(parts.Domain)
                : null;

            domainStatus = _options.EnableDomainCheck
                ? _domainValidator?.Validate(parts.Domain) ?? ValidationStatus.Valid
                : ValidationStatus.Unknown;

            if (_options.EnableDnsCheck && _dnsValidator is not null)
            {
                dnsResult = await _dnsValidator.ValidateAsync(parts.Domain, cancellationToken)
                    .ConfigureAwait(false);
                dnsStatus = dnsResult.Status;
            }

            if (_options.EnableMxCheck && _mxValidator is not null)
            {
                mxResult = await _mxValidator.ValidateAsync(parts.Domain, cancellationToken)
                    .ConfigureAwait(false);
                mxStatus = mxResult.IsNullMx
                    ? ValidationStatus.Invalid
                    : mxResult.Status;
            }

            if (_options.EnableSpfCheck && _spfValidator is not null)
            {
                spfResult = await _spfValidator.ValidateAsync(parts.Domain, cancellationToken)
                    .ConfigureAwait(false);
                hasSpf = spfResult.RecordFound;
            }

            if (_options.EnableDmarcCheck && _dmarcValidator is not null)
            {
                dmarcResult = await _dmarcValidator.ValidateAsync(parts.Domain, cancellationToken)
                    .ConfigureAwait(false);
                hasDmarc = dmarcResult.RecordFound;
            }

            if (_options.EnableSmtpCheck &&
                _smtpVerifier is not null &&
                mxResult is not null)
            {
                smtpResult = await _smtpVerifier.VerifyAsync(
                    email,
                    mxResult.Hosts.Select(static host => host.Host).ToArray(),
                    cancellationToken).ConfigureAwait(false);
                smtpStatus = smtpResult.Status;
                mailboxStatus = smtpResult.MailboxStatus;
            }

            if (_options.EnableCatchAllCheck &&
                _catchAllDetector is not null &&
                mxResult is not null)
            {
                var catchAllStatus = await _catchAllDetector.DetectAsync(
                    parts.Domain,
                    mxResult.Hosts.Select(static host => host.Host).ToArray(),
                    cancellationToken).ConfigureAwait(false);
                isCatchAll = catchAllStatus == CatchAllStatus.Yes;
            }
        }

        var checks = new List<CheckResult>
        {
            new(
                "Syntax",
                syntax.Status == ValidationStatus.Valid
                    ? CheckStatus.Passed
                    : CheckStatus.Failed,
                syntax.Status == ValidationStatus.Valid
                    ? "The address has valid dot-atom and domain-label syntax."
                    : "The address failed syntax validation.",
                null,
                syntax.Errors,
                syntax.Warnings)
        };

        if (dnsResult is not null)
        {
            checks.Add(new CheckResult(
                "DNS",
                dnsResult.Status == ValidationStatus.Valid
                    ? CheckStatus.Passed
                    : dnsResult.Status == ValidationStatus.TemporaryFailure
                        ? CheckStatus.TemporaryFailure
                        : CheckStatus.Unknown,
                "A, AAAA, MX, TXT, and NS lookup evidence.",
                null,
                null,
                dnsResult.Warnings));
        }

        if (mxResult is not null)
        {
            checks.Add(new CheckResult(
                "MX",
                mxStatus == ValidationStatus.Valid
                    ? CheckStatus.Passed
                    : mxStatus == ValidationStatus.Invalid
                        ? CheckStatus.Failed
                        : CheckStatus.Unknown,
                mxResult.Summary));
        }

        if (smtpResult is not null)
        {
            checks.Add(new CheckResult(
                "SMTP",
                smtpResult.Status == SmtpStatus.Accepted
                    ? CheckStatus.Passed
                    : smtpResult.Status == SmtpStatus.Rejected
                        ? CheckStatus.Failed
                        : CheckStatus.Unknown,
                smtpResult.Summary,
                null,
                null,
                smtpResult.Warnings));
        }

        if (spfResult is not null)
        {
            checks.Add(new CheckResult(
                "SPF",
                spfResult.RecordFound ? CheckStatus.Passed : CheckStatus.Unknown,
                spfResult.Summary));
        }

        if (dmarcResult is not null)
        {
            checks.Add(new CheckResult(
                "DMARC",
                dmarcResult.RecordFound ? CheckStatus.Passed : CheckStatus.Unknown,
                dmarcResult.Summary));
        }

        var provisionalResult = new EmailValidationResult
        {
            Email = email,
            NormalizedEmail = parts?.NormalizedEmail,
            OverallStatus = OverallStatus.Unknown,
            SyntaxStatus = syntax.Status,
            DomainStatus = domainStatus,
            DnsStatus = dnsStatus,
            MxStatus = mxStatus,
            SmtpStatus = smtpStatus,
            MailboxStatus = mailboxStatus,
            IsDisposable = isDisposable,
            IsFreeProvider = isFreeProvider,
            ProviderName = providerName,
            IsRoleBased = isRoleBased,
            IsCatchAll = isCatchAll,
            HasSpf = hasSpf,
            HasDmarc = hasDmarc,
            SuggestedDomain = suggestedDomain,
            IndividualCheckResults = checks,
            ValidationDuration = stopwatch.Elapsed,
            CheckedAt = DateTimeOffset.UtcNow
        };

        var risk = _riskAnalyzer?.Analyze(provisionalResult) ??
            new RiskAssessment(
                syntax.Status == ValidationStatus.Invalid ? 100 : 0,
                syntax.Status == ValidationStatus.Invalid ? RiskLevel.Critical : RiskLevel.None,
                syntax.Status == ValidationStatus.Invalid
                    ? InvalidSyntaxReasons
                    : Array.Empty<string>());

        var overallStatus = syntax.Status == ValidationStatus.Invalid ||
            domainStatus == ValidationStatus.Invalid ||
            mxStatus == ValidationStatus.Invalid
                ? OverallStatus.Invalid
                : isDisposable || risk.Level >= RiskLevel.High
                    ? OverallStatus.Risky
                    : parts is null ||
                      domainStatus == ValidationStatus.Unknown ||
                      dnsStatus == ValidationStatus.Unknown ||
                      mxStatus == ValidationStatus.Unknown
                        ? OverallStatus.Unknown
                        : OverallStatus.Valid;

        stopwatch.Stop();
        return new EmailValidationResult
        {
            Email = email,
            NormalizedEmail = syntax.Parts?.NormalizedEmail,
            OverallStatus = overallStatus,
            SyntaxStatus = syntax.Status,
            DomainStatus = domainStatus,
            DnsStatus = dnsStatus,
            MxStatus = mxStatus,
            SmtpStatus = smtpStatus,
            MailboxStatus = mailboxStatus,
            IsDisposable = isDisposable,
            IsFreeProvider = isFreeProvider,
            ProviderName = providerName,
            IsRoleBased = isRoleBased,
            IsCatchAll = isCatchAll,
            HasSpf = hasSpf,
            HasDmarc = hasDmarc,
            SuggestedDomain = suggestedDomain,
            RiskScore = risk.Score,
            RiskLevel = risk.Level,
            ValidationDuration = stopwatch.Elapsed,
            CheckedAt = DateTimeOffset.UtcNow,
            Errors = syntax.Errors,
            Warnings = syntax.Warnings,
            IndividualCheckResults = checks
        };
    }

    public async Task<IReadOnlyList<EmailValidationResult>> ValidateBulkAsync(
        IEnumerable<string> emails,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(emails);

        cancellationToken.ThrowIfCancellationRequested();

        var emailList = emails.Take(_options.MaximumBulkSize + 1).ToArray();
        if (emailList.Length > _options.MaximumBulkSize)
        {
            throw new ArgumentOutOfRangeException(
                nameof(emails),
                $"A bulk request cannot contain more than {_options.MaximumBulkSize} addresses.");
        }

        if (emailList.Length == 0)
        {
            return Array.Empty<EmailValidationResult>();
        }

        var concurrency = Math.Clamp(_options.BulkConcurrency, 1, 20);
        using var semaphore = new SemaphoreSlim(concurrency, concurrency);
        var tasks = emailList.Select(async email =>
        {
            await semaphore.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                return await ValidateAsync(email, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                semaphore.Release();
            }
        });

        return await Task.WhenAll(tasks).ConfigureAwait(false);
    }
}
