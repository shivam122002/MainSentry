# MailSentry

**Beyond email format validation.**

MailSentry is a .NET library that combines syntax checks with DNS, MX, SPF/DMARC,
provider, disposable-domain, role-address, typo, and optional SMTP evidence. It does
not send verification emails and does not prove inbox ownership.

> **Release status:** `0.1.0-alpha.1`. This is an early package. SMTP probing and
> network-based checks have operational limitations; read the security notes before
> enabling them in a production application.

## Install

The local package can be built with `dotnet pack`. Once published:

```powershell
dotnet add package MailSentry.EmailValidator --version 0.1.0-alpha.1
```

Or add this to your project file:

```xml
<PackageReference Include="MailSentry.EmailValidator" Version="0.1.0-alpha.1" />
```

MailSentry.EmailValidator is the single developer-facing package and includes the
MailSentry Core, DNS, SMTP, Disposable, and Risk assemblies. NuGet restores its
Microsoft.Extensions and DnsClient dependencies.

The package targets **.NET 10**.

## Quick start: ASP.NET Core

```csharp
using MailSentry.Core.Abstractions;
using MailSentry.EmailValidator.DependencyInjection;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddMailSentry(options =>
{
    options.EnableSyntaxCheck = true;
    options.EnableDomainCheck = true;
    options.EnableDnsCheck = true;
    options.EnableMxCheck = true;
    options.EnableDisposableCheck = true;
    options.EnableFreeProviderCheck = true;
    options.EnableRoleBasedCheck = true;
    options.EnableTypoCheck = true;
    options.EnableSpfCheck = true;
    options.EnableDmarcCheck = true;

    // Network probing is optional and disabled by default.
    options.EnableSmtpCheck = false;
    options.EnableCatchAllCheck = false;
});

var app = builder.Build();

app.MapGet("/validate", async (
    string email,
    IEmailValidator validator,
    CancellationToken cancellationToken) =>
{
    var result = await validator.ValidateAsync(email, cancellationToken);
    return Results.Ok(result);
});

app.Run();
```

For Console, Worker Service, MVC, and other apps, register it on the application's
`IServiceCollection` in the same way, then resolve `IEmailValidator` from dependency
injection.

## Validate one address

```csharp
EmailValidationResult result =
    await validator.ValidateAsync("person@example.com", cancellationToken);

Console.WriteLine(result.OverallStatus);
Console.WriteLine(result.SyntaxStatus);
Console.WriteLine(result.DnsStatus);
Console.WriteLine(result.MxStatus);
Console.WriteLine($"{result.RiskScore}/100 ({result.RiskLevel})");
```

## Validate a list

```csharp
IReadOnlyList<EmailValidationResult> results =
    await validator.ValidateBulkAsync(addresses, cancellationToken);
```

Bulk requests are limited by `MaximumBulkSize` and processed with a bounded
`BulkConcurrency`. Requests exceeding the configured maximum throw
`ArgumentOutOfRangeException`; they are not silently truncated.

## Configuration options

```csharp
builder.Services.AddMailSentry(options =>
{
    options.EnableSyntaxCheck = true;
    options.EnableDomainCheck = true;
    options.EnableDnsCheck = true;
    options.EnableMxCheck = true;
    options.EnableSmtpCheck = false;
    options.EnableDisposableCheck = true;
    options.EnableFreeProviderCheck = true;
    options.EnableRoleBasedCheck = true;
    options.EnableCatchAllCheck = false;
    options.EnableSpfCheck = true;
    options.EnableDmarcCheck = true;
    options.EnableTypoCheck = true;
    options.EnablePiiSafeLogging = true;

    options.MaximumBulkSize = 100;
    options.BulkConcurrency = 5;
    options.NetworkTimeoutMilliseconds = 5000;
    options.MaximumEmailLength = 254;
    options.MaximumMxHosts = 10;

    options.SmtpSenderAddress = "mail-sentry@yourdomain.example";
    options.SmtpConnectionTimeoutMilliseconds = 5000;
    options.AllowPrivateNetworkDnsTargets = false;
});
```

Use secure defaults: do not enable SMTP or catch-all checks without a clear, authorized
use case. The sender address is an SMTP protocol identity; no email is sent.

### Custom local intelligence

```csharp
builder.Services.AddMailSentry(options =>
{
    options.CustomDisposableDomains =
    [
        "throwaway.example"
    ];

    options.CustomFreeProviders = new Dictionary<string, string>(
        StringComparer.OrdinalIgnoreCase)
    {
        ["mail.example"] = "Example Mail"
    };

    options.CustomRoleBasedPrefixes =
    [
        "helpdesk",
        "team"
    ];
});
```

Custom lists are in-memory only. They are not downloaded, synchronized, or persisted.

## Understanding the result

`EmailValidationResult` contains:

| Property | Meaning |
|---|---|
| `Email` | Original input; MailSentry does not replace it |
| `NormalizedEmail` | Parsed local-part with normalized IDN/ASCII domain |
| `OverallStatus` | `Valid`, `Invalid`, `Risky`, or `Unknown` |
| `SyntaxStatus` | Local syntax result |
| `DomainStatus` | Domain label syntax status |
| `DnsStatus` | DNS lookup evidence |
| `MxStatus` | Mail exchange status; null MX is invalid for mail delivery |
| `SmtpStatus` | SMTP evidence status; usually `Unknown` when probing is disabled |
| `MailboxStatus` | `LikelyDeliverable`, `Rejected`, or `Unknown`; never proves ownership |
| `IsDisposable` | Match against the small bundled or custom domain list |
| `IsFreeProvider` / `ProviderName` | Match against known or custom providers |
| `IsRoleBased` | Generic role prefix signal; not automatically invalid |
| `IsCatchAll` | True only if detector establishes it; current detector remains conservative |
| `HasSpf` / `HasDmarc` | Whether an applicable TXT record was found |
| `SuggestedDomain` | Optional typo suggestion; input is not changed |
| `RiskScore` / `RiskLevel` | Advisory score, not a probability |
| `IndividualCheckResults` | Per-check statuses and explanations |
| `Errors` / `Warnings` | Diagnostics suitable for application decisions |

`Unknown` means there was not enough reliable evidence. It is not equivalent to valid
or invalid. Make registration policy decisions in your application and consider what
to do when DNS is temporarily unavailable.

## What each check does

- **Syntax:** validates a conservative dot-atom local part and DNS domain labels.
  Quoted local parts and obsolete RFC forms are not currently supported.
- **Domain:** checks basic ASCII/IDN-normalized DNS label structure.
- **DNS:** queries A, AAAA, MX, TXT, and NS records with a configured timeout.
- **MX:** reads MX records and null-MX information.
- **SPF / DMARC:** looks for TXT records and performs basic structure checks. This is
  not SPF authentication of a message.
- **Disposable:** checks a small built-in list and user-provided domains. This is not
  an exhaustive or automatically updated provider dataset.
- **Free provider:** recognizes a small built-in set and optional user definitions.
- **Role address:** detects common generic prefixes such as `support`, `admin`, and
  `billing`.
- **Typo:** suggests a limited set of common domain corrections. It never rewrites
  the address.
- **SMTP:** optionally connects to MX servers and interprets a recipient response.
  A server may hide its mailbox policy or accept all addresses.
- **Catch-all:** conservative and inconclusive by default; do not infer catch-all from
  one accepted recipient.
- **Risk:** deterministic advisory rules. It is not statistically calibrated.

## SMTP and privacy limitations

MailSentry never sends verification emails, OTPs, links, or message content. SMTP
probing is disabled by default. When explicitly enabled it may issue EHLO/HELO,
MAIL FROM, and RCPT TO commands, but must never issue DATA.

- A `250` response is not proof that a mailbox exists.
- A `550` response may reflect server policy rather than mailbox absence.
- Greylisting, catch-all configuration, anti-abuse rules, firewalls, and provider
  policies can make results inconclusive.
- Only test systems and addresses you own or have explicit permission to assess.
- Do not use bulk SMTP probing or mailbox enumeration.
- `AllowPrivateNetworkDnsTargets` defaults to `false`.
- Applications should avoid logging full addresses and should apply their own retention
  and privacy policy.

DNS and SMTP access depend on the machine's network and firewall configuration. DNS
timeouts and resolver failures must be treated as transient/unknown evidence, not proof
that a domain does not exist.

## Test locally

```powershell
dotnet restore MailSentry.sln
dotnet build MailSentry.sln --configuration Release
dotnet test MailSentry.sln --configuration Release
```

See the [complete manual testing guide](docs/manual-testing.md) for a runnable console
app, test cases, manual DNS checks, SMTP safety, and troubleshooting.

The package also contains the [full NuGet and usage guide](docs/nuget-and-usage.md),
[Getting Started](docs/getting-started.md), and the [changelog](CHANGELOG.md).

## Package status and publishing

The source project can build `MailSentry.EmailValidator` as a NuGet package. The current
package version is an alpha and still needs external repository details and owner review
before a public release. See [NuGet packaging and publishing](docs/nuget-and-usage.md)
for local package creation, package inspection, local feed testing, versioning, and a
secret-safe publish workflow.

Package publishing requires a NuGet.org account and API key. Do not paste the key into
source files or chat.

## License

MIT. See [LICENSE](LICENSE).
