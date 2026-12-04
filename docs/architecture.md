# MailSentry Architecture Proposal

## 1. Purpose

MailSentry is a modular .NET email intelligence library for developers. It provides
syntax, domain, DNS, MX, provider classification, SPF/DMARC, optional SMTP evidence,
catch-all evidence, typo suggestions, and configurable risk assessment without
sending email or claiming definitive mailbox ownership.

## 2. Proposed Solution Structure

```text
MainSentry/
  src/
    MailSentry.Core/
    MailSentry.EmailValidator/
    MailSentry.Dns/
    MailSentry.Smtp/
    MailSentry.Disposable/
    MailSentry.Risk/
  tests/
    MailSentry.Core.Tests/
    MailSentry.EmailValidator.Tests/
    MailSentry.Dns.Tests/
    MailSentry.Smtp.Tests/
    MailSentry.IntegrationTests/
  samples/
    MailSentry.ConsoleSample/
    MailSentry.AspNetCoreSample/
  docs/
  .github/workflows/
  Directory.Build.props
  Directory.Packages.props
  MailSentry.sln
  README.md
  LICENSE
  .gitignore
```

The folder name `MainSentry` is the workspace container. Public project, namespace,
assembly, and package names remain `MailSentry.*`.

## 3. Package Dependency Direction

```text
MailSentry.EmailValidator
  -> MailSentry.Core
  -> MailSentry.Dns
  -> MailSentry.Smtp
  -> MailSentry.Disposable
  -> MailSentry.Risk

MailSentry.Dns -> MailSentry.Core
MailSentry.Smtp -> MailSentry.Core
MailSentry.Disposable -> MailSentry.Core
MailSentry.Risk -> MailSentry.Core
MailSentry.Core -> no infrastructure or optional module
```

The orchestration package owns composition and the public dependency-injection
experience. Infrastructure implementations depend inward on core abstractions.

## 4. Core Contracts

Core types will include:

- `IEmailValidator` as the public validation entry point.
- `IEmailSyntaxValidator`
- `IDomainValidator`
- `IDnsValidator`
- `IMxRecordValidator`
- `ISmtpVerifier`
- `IDisposableEmailDetector`
- `IFreeEmailProviderDetector`
- `IRoleBasedEmailDetector`
- `ICatchAllDetector`
- `ISpfValidator`
- `IDmarcValidator`
- `IEmailRiskAnalyzer`
- `IEmailTypoDetector`

The core will contain enums, models, options, result types, exceptions, and contracts.
It must not reference DnsClient, networking implementations, persistence, or
application frameworks.

## 5. Validation Flow

1. Validate input size and syntax.
2. Parse a local-part/domain pair without rewriting the supplied address.
3. Run independent local checks.
4. If enabled, query DNS and MX infrastructure.
5. Evaluate provider, role, typo, SPF, DMARC, and risk signals.
6. Run SMTP evidence checks only when explicitly enabled and after domain/MX checks.
7. Aggregate individual checks into the result and calculate a documented risk score.
8. Return `Unknown` or `Inconclusive` when evidence is unavailable.

The first implementation will prefer deterministic data and real DNS. SMTP recipient
probing remains opt-in and disabled by default.

## 6. Result and Status Model

The public result will separate:

- Overall status: `Valid`, `Invalid`, `Risky`, or `Unknown`.
- Syntax status and domain/DNS/MX statuses.
- SMTP status: `Accepted`, `Rejected`, `TemporaryFailure`, `ConnectionFailed`,
  `Unsupported`, or `Unknown`.
- Mailbox status: `LikelyDeliverable`, `Rejected`, or `Unknown`.
- Individual check details, warnings, errors, timestamps, and duration.

SMTP `250` responses are evidence only and are not definitive mailbox ownership.
No overall status will claim a mailbox exists solely from SMTP behavior.

## 7. Configuration

`MailSentryOptions` will control enabled checks, bulk concurrency, network timeouts,
DNS resolver selection, DNS/Syntax caches, SMTP probing, sender identity, catch-all
probing, and PII-safe logging.

The main package will expose:

```csharp
builder.Services.AddMailSentry(options =>
{
    options.EnableSyntaxCheck = true;
    options.EnableDomainCheck = true;
    options.EnableDnsCheck = true;
    options.EnableMxCheck = true;
    options.EnableSmtpCheck = false;
    options.EnableDisposableCheck = true;
    options.EnableRoleBasedCheck = true;
    options.EnableSpfCheck = true;
    options.EnableDmarcCheck = true;
});
```

## 8. DNS and Network Design

- Use DnsClient for DNS resolution.
- Separate resolver, lookup, and result mapping concerns.
- Cache successful DNS results with configurable TTL policies.
- Never cache transient failures as permanent failures.
- Apply a maximum input length and address/domain lengths.
- Enforce total operation timeout and per-protocol timeout.
- Validate resolved MX hosts before connecting.
- Refuse or explicitly guard unsafe destinations, especially private/link-local
  addresses, where environment policy requires it.
- Limit bulk concurrency and SMTP connection attempts.
- Use cancellation and bounded retry policies for transient failures.

## 9. SMTP Safety

SMTP verification is evidence-oriented, opt-in, and never sends email content.
The implementation will use EHLO/HELO, MAIL FROM, and optionally RCPT TO. It will
never issue DATA, QR/VRFY commands, random recipient bursts, or bypass controls.
Responses are interpreted as:

- `Accepted`: server policy or mailbox accepted recipient probe.
- `Rejected`: server explicitly rejected recipient or connection context.
- `TemporaryFailure`: temporary policy/availability response.
- `ConnectionFailed`: transport or handshake failure.
- `Unsupported`: server/policy did not support verification.
- `Unknown`: context did not permit a reliable classification.

Catch-all checks require an additional opt-in policy and strict rate/burst limits.
A random or purpose-built non-recipient probe must not be used for mailbox
classification. A domain's catch-all status remains `Unknown` unless enough
consistent evidence exists.

## 10. Caching and Bulk Processing

- DNS and provider datasets should use thread-safe caches.
- Bulk validation uses a bounded worker queue with configurable concurrency.
- Duplicate addresses in one bulk request may share in-flight validation work.
- SMTP and catch-all operations are excluded from broad parallelism unless explicitly
 enabled and limited.
- Cancellation is cooperative and propagated through all async operations.

## 11. Dataset Design

Disposable and free-provider datasets use exact and, where explicitly configured,
subdomain matching. Bundled datasets include metadata for source, version, and license.
Custom datasets are injectable and replace or augment the default provider set.
Optional synchronization must be opt-in and require a source license compatible with
the library. Synchronization must not be required for basic validation.

## 12. Risk Scoring

The initial score is additive and advisory:

- Invalid syntax: high or critical penalty.
- Nonexistent domain: critical penalty.
- Disposable domain: high penalty.
- Missing MX infrastructure: high penalty.
- Role-based address: small informational penalty or neutral.
- Free provider: neutral/informational.
- SMTP inconclusive: no risky score by itself.
- Catch-all: uncertainty signal, not decisive invalidity.

Risk rules are interfaces or delegates, allowing replacement or customization.
The score is not a calibrated probability.

## 13. Error and Logging Policy

Network exceptions are mapped to status-specific results and diagnostics.
Exceptions are not exposed with raw input or secrets. Email addresses are masked or
hashed in logs unless PII-safe logging is explicitly disabled by the consumer.
Cancellation remains distinguishable from timeout or network failure.

## 14. Testability

Unit tests mock DNS and SMTP abstractions and use no live mailbox probing.
Integration tests are opt-in and live-network tagged. A fake DNS/Smtp setup can
exercise orchestration deterministically. The solution will not require databases or
external APIs for core tests.

## 15. Target Framework and NuGet Policy

The initial baseline is .NET 10. Multi-targeting .NET 8 and .NET 10 may be added
where DnsClient and package dependencies remain compatible. Public package APIs will
avoid framework-specific application dependencies. Main package metadata and release
configuration belong in shared build props.
