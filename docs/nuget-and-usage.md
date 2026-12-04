# NuGet Package and Complete Usage Guide

This guide covers installing MailSentry, using every implemented validation feature,
understanding results, creating and testing the NuGet package locally, and publishing
releases safely.

## 1. Package information

- Package ID: `MailSentry.EmailValidator`
- Current version: `0.1.0-alpha.1`
- Target framework: `net10.0`
- License: MIT
- Package shape: one developer-facing package containing the Core, EmailValidator,
  DNS, SMTP, Disposable, and Risk assemblies
- SMTP probing: disabled by default

The package ID was checked against NuGet.org and had no published versions at the
time of the check. Check the package page again before publishing because package
names can be claimed by someone else.

The project does not yet have a configured public source repository URL. Add the real
repository URL to package metadata once the repository is created; do not publish a
made-up repository URL.

## 2. Install from NuGet.org

Once the package is published:

```powershell
dotnet add package MailSentry.EmailValidator --version 0.1.0-alpha.1
```

Or add to a `.csproj`:

```xml
<ItemGroup>
  <PackageReference Include="MailSentry.EmailValidator" Version="0.1.0-alpha.1" />
</ItemGroup>
```

Restore:

```powershell
dotnet restore
```

The package has the MailSentry implementation assemblies bundled. NuGet will also
restore its external dependencies, including DnsClient and Microsoft.Extensions
dependency-injection/options libraries.

## 3. Dependency injection

### ASP.NET Core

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

    // Secure by default: do not probe SMTP or run catch-all checks automatically.
    options.EnableSmtpCheck = false;
    options.EnableCatchAllCheck = false;

    options.NetworkTimeoutMilliseconds = 5000;
    options.MaximumBulkSize = 100;
    options.BulkConcurrency = 5;
    options.MaximumMxHosts = 10;
});

var app = builder.Build();

app.MapPost("/email-validation", async (
    EmailRequest request,
    IEmailValidator emailValidator,
    CancellationToken cancellationToken) =>
{
    var result = await emailValidator.ValidateAsync(
        request.Email,
        cancellationToken);

    return Results.Ok(result);
});

app.Run();

public sealed record EmailRequest(string Email);
```

The returned report contains personal data (`Email`). Apply your application's
authorization, privacy, and retention policies before returning or persisting it.

### Console, Worker, MVC, and other apps

Register with any `IServiceCollection`:

```csharp
services.AddMailSentry(options =>
{
    options.EnableDnsCheck = true;
    options.EnableSmtpCheck = false;
});
```

Then resolve `IEmailValidator` using the host's dependency-injection container.
MailSentry does not require ASP.NET Core, a database, credentials, or an account.

## 4. Validate one email

```csharp
EmailValidationResult report = await emailValidator.ValidateAsync(
    "person@example.com",
    cancellationToken);

Console.WriteLine($"Status: {report.OverallStatus}");
Console.WriteLine($"Syntax: {report.SyntaxStatus}");
Console.WriteLine($"Domain: {report.DomainStatus}");
Console.WriteLine($"DNS: {report.DnsStatus}");
Console.WriteLine($"MX: {report.MxStatus}");
Console.WriteLine($"SPF present: {report.HasSpf}");
Console.WriteLine($"DMARC present: {report.HasDmarc}");
Console.WriteLine($"Risk: {report.RiskScore} ({report.RiskLevel})");
```

Syntax validation always runs as an input-safety prerequisite. Network checks should
not be attempted for malformed input.

## 5. Bulk validation

```csharp
IReadOnlyList<EmailValidationResult> reports =
    await emailValidator.ValidateBulkAsync(
        new[]
        {
            "person@example.com",
            "support@company.example",
            "person@mailinator.com"
        },
        cancellationToken);
```

`MaximumBulkSize` caps the number of inputs and `BulkConcurrency` caps simultaneous
validation operations. When the request exceeds the cap, MailSentry throws
`ArgumentOutOfRangeException` instead of silently dropping addresses.

Bulk validation can trigger network requests when DNS or MX checks are enabled. Keep
the concurrency and maximum size appropriately low for your application.

## 6. Options reference

| Option | Default | Description |
|---|---:|---|
| `EnableSyntaxCheck` | `true` | Configuration flag; syntax is still required as a safe parsing prerequisite |
| `EnableDomainCheck` | `true` | Validate normalized DNS label syntax |
| `EnableDnsCheck` | `true` | Query A, AAAA, MX, TXT, and NS records |
| `EnableMxCheck` | `true` | Query MX and identify null-MX domains |
| `EnableSmtpCheck` | `false` | Allow SMTP handshake and RCPT TO evidence probe |
| `EnableDisposableCheck` | `true` | Compare the domain to bundled/custom disposable lists |
| `EnableFreeProviderCheck` | `true` | Compare against bundled/custom free provider list |
| `EnableRoleBasedCheck` | `true` | Detect common generic mailbox prefixes |
| `EnableCatchAllCheck` | `false` | Catch-all detection remains conservative and may return unknown/unsupported |
| `EnableSpfCheck` | `true` | Look for SPF TXT record and basic structure |
| `EnableDmarcCheck` | `true` | Look for DMARC TXT record and basic structure |
| `EnableTypoCheck` | `true` | Suggest corrections from a small explicit mapping |
| `EnablePiiSafeLogging` | `true` | Reserved logging privacy preference; no logging implementation currently emits addresses |
| `MaximumBulkSize` | `100` | Hard maximum per bulk call |
| `BulkConcurrency` | `5` | Maximum concurrent validations; maximum accepted setting is 20 |
| `NetworkTimeoutMilliseconds` | `5000` | DNS timeout |
| `MaximumEmailLength` | `254` | Syntax validator input length cap |
| `MaximumMxHosts` | `10` | Maximum MX hosts considered |
| `SmtpSenderAddress` | `mail-sentry@localhost` | SMTP envelope sender identity for optional probe |
| `SmtpConnectionTimeoutMilliseconds` | `5000` | SMTP connection/interaction timeout |
| `AllowPrivateNetworkDnsTargets` | `false` | Whether SMTP may connect to private or link-local targets |
| `CustomDisposableDomains` | empty | Additional disposable domains |
| `CustomFreeProviders` | empty | Domain-to-display-name provider definitions |
| `CustomRoleBasedPrefixes` | empty | Additional role mailbox prefixes |

Important: `EnablePiiSafeLogging` is currently a configuration placeholder. The
library does not currently have a logging implementation. Applications should not
log full email addresses unless required and authorized.

## 7. Custom datasets

```csharp
builder.Services.AddMailSentry(options =>
{
    options.CustomDisposableDomains =
    [
        "temporary.example"
    ];

    options.CustomFreeProviders =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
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

The included disposable/free-provider lists are intentionally small. They are not
automatically updated, are not exhaustive, and should not be treated as authoritative.
No external dataset synchronization is currently implemented.

## 8. Interpret statuses carefully

### Overall status

- `Valid`: enabled checks returned enough positive evidence for the current rules.
- `Invalid`: syntax/domain/MX evidence identified a clear invalid condition.
- `Risky`: detected a risk signal such as disposable usage.
- `Unknown`: there is not enough reliable evidence.

### Network results

- `TemporaryFailure` means timeout or transient DNS/network trouble, not domain absence.
- `Unknown` means no sufficient evidence or a check did not establish the fact.
- `MxStatus = Invalid` includes a null MX, which explicitly means the domain does not
  receive email.
- DNS/MX records show domain infrastructure, not an individual mailbox.

### Mailbox results

- `LikelyDeliverable` is only evidence from an SMTP acceptance response.
- `Rejected` reflects an SMTP response that looked like a permanent rejection.
- `Unknown` is the appropriate result when policies, timeouts, greylisting, or server
  behavior prevent a reliable conclusion.

Mailbox existence and inbox ownership are never guaranteed.

### Individual check results

Inspect `IndividualCheckResults` for each check's name, status, summary, diagnostics,
and warnings:

```csharp
foreach (var check in report.IndividualCheckResults)
{
    Console.WriteLine($"{check.Name}: {check.Status}");
    Console.WriteLine(check.Summary);

    foreach (var warning in check.Warnings ?? Array.Empty<string>())
    {
        Console.WriteLine($"Warning: {warning}");
    }
}
```

## 9. Safety limits and SMTP

SMTP recipient probing is disabled by default. When explicitly enabled, it may send
EHLO/HELO, MAIL FROM, and RCPT TO commands to a domain's MX host. It must not issue
DATA or transmit message content. Use only a domain and target you own or are
authorized to test.

- A `250` is not proof of mailbox existence.
- A `550` can reflect policy rather than a nonexistent mailbox.
- Greylisting, catch-all, anti-abuse policy, and provider filtering produce ambiguity.
- Do not use the library for mailbox enumeration, large recipient lists, or aggressive
  repeated probing.
- Catch-all detection is intentionally conservative and does not infer a catch-all
  from a single accepted recipient.
- `AllowPrivateNetworkDnsTargets` should remain `false` unless the network owner has
  explicitly approved such checks.

SMTP traffic may be blocked by local providers or firewalls. Network tests should be
limited to explicitly authorized environments.

## 10. Create the NuGet package locally

From the repository root in PowerShell:

```powershell
dotnet restore MailSentry.sln
dotnet build MailSentry.sln --configuration Release
dotnet test MailSentry.sln --configuration Release --no-build
dotnet pack src\MailSentry.EmailValidator\MailSentry.EmailValidator.csproj `
  --configuration Release `
  --output artifacts\packages `
  -p:IncludeSymbols=true `
  -p:SymbolPackageFormat=snupkg
```

Expected package:

```text
artifacts\packages\MailSentry.EmailValidator.0.1.0-alpha.1.nupkg
artifacts\packages\MailSentry.EmailValidator.0.1.0-alpha.1.snupkg
```

The `.nupkg` is a ZIP archive. Inspect it without installing tools:

```powershell
Copy-Item artifacts\packages\MailSentry.EmailValidator.0.1.0-alpha.1.nupkg `
  artifacts\packages\MailSentry.EmailValidator.0.1.0-alpha.1.zip
Expand-Archive `
  artifacts\packages\MailSentry.EmailValidator.0.1.0-alpha.1.zip `
  artifacts\packages\inspection `
  -Force
Get-ChildItem artifacts\packages\inspection\lib\net10.0
Get-Content artifacts\packages\inspection\README.md
```

Verify that all six MailSentry assemblies and the README are present. Package
dependencies such as DnsClient and Microsoft.Extensions should be declared in the
`.nuspec` and restored by NuGet, rather than bundled as copied third-party DLLs.

## 11. Test the package from a local NuGet feed

The repo includes a small package consumer at
`samples\MailSentryPackageSmokeTest`. Its `NuGet.Config` uses the generated local
package folder and nuget.org for external dependencies. After packing, run:

```powershell
dotnet run --project samples\MailSentryPackageSmokeTest\MailSentryPackageSmokeTest.csproj
```

Expected output:

```text
person@example.com: Valid
```

This proves the package works as a package reference rather than only as a source
project reference. The package must already exist in `artifacts\packages`.

To make a different consumer project under this repository, remember that the root
`Directory.Packages.props` turns on Central Package Management. Either add the package
version to that file or set `ManagePackageVersionsCentrally` to `false` in the
independent consumer project before using a version directly in `PackageReference`.

Alternatively, create the consumer outside the repository root so it does not inherit
the root package-version settings.

The smoke-test source is [Program.cs](../samples/MailSentryPackageSmokeTest/Program.cs).

## 12. Publish to NuGet.org

Publishing is a public and effectively irreversible action for a package version.
Before publishing:

1. Review the API, README, license, privacy disclosures, SMTP behavior, and package
   contents.
2. Create and configure the public source repository.
3. Add its actual URL to `RepositoryUrl` and `RepositoryType` package metadata.
4. Run all Release build and test commands.
5. Test the `.nupkg` from a local feed in a clean consumer app.
6. Create/verify your NuGet.org account and package ownership.
7. Generate a NuGet API key with the minimum required package-push scope and expiration.
8. Never commit the key or paste it into source code/chat.

For manual push, the preferred option is the gated GitHub Actions workflow below.
If you publish locally, securely prompt for the API key without putting it in the
command itself:

```powershell
$secureKey = Read-Host "NuGet API key" -AsSecureString
$keyPointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secureKey)
try {
    $env:NUGET_API_KEY = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($keyPointer)

    dotnet nuget push artifacts\packages\MailSentry.EmailValidator.0.1.0-alpha.1.nupkg `
      --api-key $env:NUGET_API_KEY `
      --source https://api.nuget.org/v3/index.json
    if ($LASTEXITCODE -ne 0) { throw "NuGet package push failed." }

    dotnet nuget push artifacts\packages\MailSentry.EmailValidator.0.1.0-alpha.1.snupkg `
      --api-key $env:NUGET_API_KEY `
      --source https://api.nuget.org/v3/index.json
    if ($LASTEXITCODE -ne 0) { throw "NuGet symbol package push failed." }
}
finally {
    Remove-Item Env:\NUGET_API_KEY -ErrorAction SilentlyContinue
    [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($keyPointer)
}
```

Do not pass the secret as a literal in a saved script, project file, workflow YAML,
or command history. Treat the process environment as sensitive while the push runs.

## 13. Release workflow

The repository includes a release workflow at
`.github/workflows/nuget.yml`. Configure a repository secret named
`NUGET_API_KEY`, then push an explicit version tag such as `v0.1.0-alpha.1`.
The workflow builds, tests, packs, and pushes only for version-tag events. Publishing
fails closed if the secret is not configured.

Use a unique, increasing package version for each NuGet upload; NuGet versions cannot
be overwritten after publication. Ensure the tag version matches the intended
SemVer version.

## 14. Current implementation limitations

This package is an alpha:

- It targets .NET 10 only.
- DNS resolver selection and DNS caching are not yet configurable.
- DNS/SPF/DMARC parsing is basic and not a complete standards conformance validator.
- Built-in provider datasets are intentionally small and not synchronized.
- Syntax supports a conservative address subset; quoted local parts are unsupported.
- Catch-all detection is not implemented as active recipient probing.
- SMTP behavior varies by server and may be blocked; no inbox ownership claim is made.
- Logging, persistence, HTTP APIs, and cloud services are not provided.
- Live network behavior varies by operating system, DNS resolver, and firewall.

Do not use the alpha package as the only fraud, identity, or account-security control.
