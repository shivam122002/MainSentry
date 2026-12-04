# MailSentry - Complete Manual Testing Guide

This guide explains how to test MailSentry manually on Windows with PowerShell.
The guide covers the complete solution build, automated tests, console testing,
real DNS testing, SMTP safety, expected results, and troubleshooting.

## 1. Testing Environment

Requirements:

- Windows with PowerShell
- .NET 10 SDK
- Internet access for DNS tests
- Port 25 outbound access only if SMTP testing is intentionally enabled
- A domain you own or control for SMTP testing

Verify the SDK:

```powershell
dotnet --version
```

Expected: a .NET 10 SDK version.

Open the project:

```powershell
cd "C:\Users\shiva\OneDrive\Desktop\Projects\VIBE-CODING\MainSentry"
```

## 2. Solution Structure

Important projects:

| Project | Purpose |
|---|---|
| `MailSentry.Core` | Contracts, models, enums, and options |
| `MailSentry.EmailValidator` | Public orchestration and dependency injection |
| `MailSentry.Dns` | Domain, DNS, MX, SPF, and DMARC validation |
| `MailSentry.Disposable` | Disposable, free-provider, role, and typo intelligence |
| `MailSentry.Smtp` | Opt-in SMTP evidence probing |
| `MailSentry.Risk` | Advisory risk scoring |

## 3. Restore and Build

Restore dependencies:

```powershell
dotnet restore MailSentry.sln
```

Build Release:

```powershell
dotnet build MailSentry.sln --configuration Release
```

Pass criteria:

- `Build succeeded`
- `0 Warning(s)`
- `0 Error(s)`

If restore or build fails, do not continue to manual tests. Read the first build
error, fix it, and rebuild before testing again.

## 4. Run Automated Tests

Run the complete test suite:

```powershell
dotnet test MailSentry.sln --configuration Release
```

Run individual test projects:

```powershell
dotnet test tests\MailSentry.Core.Tests --configuration Release
dotnet test tests\MailSentry.EmailValidator.Tests --configuration Release
dotnet test tests\MailSentry.Dns.Tests --configuration Release
dotnet test tests\MailSentry.Smtp.Tests --configuration Release
dotnet test tests\MailSentry.IntegrationTests --configuration Release
```

Pass criteria:

- Core, EmailValidator, DNS, and SMTP tests pass.
- Integration tests have no tests unless live integration tests are explicitly added.
- SMTP tests must not connect to real mail servers.

Useful test filters:

```powershell
dotnet test tests\MailSentry.Core.Tests --filter "FullyQualifiedName~EmailSyntaxValidatorTests"
dotnet test tests\MailSentry.EmailValidator.Tests --filter "FullyQualifiedName~MailSentryValidatorTests"
dotnet test tests\MailSentry.Dns.Tests --filter "FullyQualifiedName~DnsModuleTests"
dotnet test tests\MailSentry.Smtp.Tests --filter "FullyQualifiedName~SmtpModuleTests"
```

## 5. Create a Manual Console Test Project

Create the sample under the MainSentry workspace:

```powershell
cd "C:\Users\shiva\OneDrive\Desktop\Projects\VIBE-CODING\MainSentry"
dotnet new console -n MailSentryManualTest -o samples\MailSentryManualTest
dotnet add samples\MailSentryManualTest\MailSentryManualTest.csproj reference src\MailSentry.Core\MailSentry.Core.csproj
dotnet add samples\MailSentryManualTest\MailSentryManualTest.csproj reference src\MailSentry.EmailValidator\MailSentry.EmailValidator.csproj
dotnet add samples\MailSentryManualTest\MailSentryManualTest.csproj reference src\MailSentry.Dns\MailSentry.Dns.csproj
dotnet add samples\MailSentryManualTest\MailSentryManualTest.csproj reference src\MailSentry.Smtp\MailSentry.Smtp.csproj
dotnet add samples\MailSentryManualTest\MailSentryManualTest.csproj reference src\MailSentry.Disposable\MailSentry.Disposable.csproj
dotnet add samples\MailSentryManualTest\MailSentryManualTest.csproj reference src\MailSentry.Risk\MailSentry.Risk.csproj
dotnet add samples\MailSentryManualTest\MailSentryManualTest.csproj package Microsoft.Extensions.DependencyInjection
dotnet add samples\MailSentryManualTest\MailSentryManualTest.csproj package Microsoft.Extensions.Options
```

Add the console project to the solution:

```powershell
dotnet sln MailSentry.sln add samples\MailSentryManualTest\MailSentryManualTest.csproj
```

Replace `samples\MailSentryManualTest\Program.cs` with:

```csharp
using Microsoft.Extensions.DependencyInjection;
using MailSentry.Core.Abstractions;
using MailSentry.EmailValidator.DependencyInjection;

var services = new ServiceCollection();

services.AddMailSentry(options =>
{
    // Safe local/network checks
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

    // Keep both disabled during normal manual testing
    options.EnableSmtpCheck = false;
    options.EnableCatchAllCheck = false;

    options.NetworkTimeoutMilliseconds = 5000;
    options.MaximumBulkSize = 100;
    options.BulkConcurrency = 5;
});

using var provider = services.BuildServiceProvider();
var validator = provider.GetRequiredService<IEmailValidator>();

var addresses = args.Length > 0
    ? args
    : new[]
    {
        "person@gmail.com",
        "support@example.com",
        "person@",
        "gmial@yahoo.com",
        "mail@mailinator.com"
    };

foreach (var address in addresses)
{
    try
    {
        var result = await validator.ValidateAsync(address);

        Console.WriteLine();
        Console.WriteLine($"Email:                 {result.Email}");
        Console.WriteLine($"Normalized:            {result.NormalizedEmail ?? "None"}");
        Console.WriteLine($"Overall:               {result.OverallStatus}");
        Console.WriteLine($"Syntax:                {result.SyntaxStatus}");
        Console.WriteLine($"Domain:                {result.DomainStatus}");
        Console.WriteLine($"DNS:                   {result.DnsStatus}");
        Console.WriteLine($"MX:                    {result.MxStatus}");
        Console.WriteLine($"SMTP:                  {result.SmtpStatus}");
        Console.WriteLine($"Mailbox:               {result.MailboxStatus}");
        Console.WriteLine($"Disposable:            {result.IsDisposable}");
        Console.WriteLine($"Free provider:         {result.ProviderName ?? "No"}");
        Console.WriteLine($"Role based:            {result.IsRoleBased}");
        Console.WriteLine($"Catch-all:             {result.IsCatchAll}");
        Console.WriteLine($"SPF:                   {result.HasSpf}");
        Console.WriteLine($"DMARC:                 {result.HasDmarc}");
        Console.WriteLine($"Suggested domain:      {result.SuggestedDomain ?? "None"}");
        Console.WriteLine($"Risk:                  {result.RiskScore}/100 ({result.RiskLevel})");
        Console.WriteLine($"Duration:              {result.ValidationDuration.TotalMilliseconds:F0} ms");
        Console.WriteLine("Check details:");

        foreach (var check in result.IndividualCheckResults)
        {
            Console.WriteLine(
                $"  {check.Name}: {check.Status} - {check.Summary ?? "No summary"}");
        }
    }
    catch (OperationCanceledException)
    {
        Console.WriteLine($"Cancelled: {address}");
    }
    catch (Exception exception)
    {
        Console.WriteLine($"Unexpected test error: {exception.GetType().Name}");
    }
}
```

Run the console project:

```powershell
dotnet run --project samples\MailSentryManualTest\MailSentryManualTest.csproj
```

Run custom addresses:

```powershell
dotnet run --project samples\MailSentryManualTest\MailSentryManualTest.csproj -- `
  "person@gmail.com" `
  "support@example.com" `
  "person@" `
  "gmial@yahoo.com" `
  "mail@mailinator.com"
```

PowerShell continuation uses the backtick at the end of each line.

## 6. Syntax Test Cases

Run these addresses and compare them with the expected status:

| Address | Expected syntax status | Notes |
|---|---|---|
| `person@example.com` | Valid | Basic valid address |
| `first.last+tag@example.co.uk` | Valid | Plus and subdomain accepted |
| `person@` | Invalid | Missing domain |
| `@example.com` | Invalid | Missing local part |
| `person@@example.com` | Invalid | Multiple `@` |
| `.person@example.com` | Invalid | Local part starts with a dot |
| `person..tag@example.com` | Invalid | Consecutive dots |
| `person@-example.com` | Invalid | Label starts with a hyphen |
| `person@example..com` | Invalid | Empty domain label |
| `person@exam ple.com` | Invalid | Space in domain |

Use:

```powershell
dotnet run --project samples\MailSentryManualTest\MailSentryManualTest.csproj -- `
  "person@example.com" `
  "person@" `
  "@example.com" `
  "person@@example.com" `
  ".person@example.com" `
  "person..tag@example.com" `
  "person@-example.com" `
  "person@example..com"
```

## 7. Internationalized Domain Test

Use a supported IDN address:

```powershell
dotnet run --project samples\MailSentryManualTest\MailSentryManualTest.csproj -- "user@bücher.de"
```

The result should show the normalized Punycode or ASCII domain in
`NormalizedEmail`. The original email must remain unchanged in `Email`.

Do not add DNS or SMTP tests for random internationalized domains unless the
network and DNS resolver support IDNA correctly.

## 8. DNS and MX Test Cases

Test with a domain you trust:

```powershell
dotnet run --project samples\MailSentryManualTest\MailSentryManualTest.csproj -- "person@google.com"
```

Expected:

- Domain status is usually `Valid`.
- DNS status should be `Valid` or `TemporaryFailure`.
- MX status should normally be `Valid`.
- SPF/DMARC may vary for a domain.

Record the exact result and network conditions. DNS caching or split DNS can
produce different output for different machines.

Test a clearly non-existent domain:

```powershell
dotnet run --project samples\MailSentryManualTest\MailSentryManualTest.csproj -- "person@domain-that-should-not-exist-123456789.example"
```

Interpretation:

- `TemporaryFailure` means the lookup timed out or failed, not that the domain exists.
- `Unknown` means there was insufficient evidence.
- `Invalid` or domain failure should not be invented from an unrelated DNS timeout.

## 9. Disposable and Free Provider Tests

Current bundled disposable examples:

```powershell
dotnet run --project samples\MailSentryManualTest\MailSentryManualTest.csproj -- `
  "person@mailinator.com" `
  "person@yopmail.com" `
  "person@10minutemail.com"
```

Expected: `Disposable = true`.

Free-provider examples:

```powershell
dotnet run --project samples\MailSentryManualTest\MailSentryManualTest.csproj -- `
  "person@gmail.com" `
  "person@yahoo.com" `
  "person@outlook.com" `
  "person@proton.me" `
  "person@icloud.com"
```

Expected: `ProviderName` should contain the provider name and
`Free provider = true`.

## 10. Role-Based and Typo Tests

Role-based examples:

```powershell
dotnet run --project samples\MailSentryManualTest\MailSentryManualTest.csproj -- `
  "support@example.com" `
  "billing@example.com" `
  "noreply@example.com" `
  "alex@example.com"
```

Expected:

- `support`, `billing`, and `noreply` should be role-based.
- `alex` should not be role-based.
- Role-based status does not automatically mean invalid.

Typo examples:

```powershell
dotnet run --project samples\MailSentryManualTest\MailSentryManualTest.csproj -- `
  "person@gmial.com" `
  "person@gmai.com" `
  "person@yaho.com" `
  "person@outlok.com"
```

Expected: `SuggestedDomain` contains the corrected domain.
The original address must remain unchanged.

## 11. SPF and DMARC Tests

Run domains that you own or trust:

```powershell
dotnet run --project samples\MailSentryManualTest\MailSentryManualTest.csproj -- "person@google.com"
```

Read:

- `SPF`
- `DMARC`
- Individual `SPF` check summary
- Individual `DMARC` check summary

Interpretation:

- `SPF = true` means an SPF TXT record was found.
- `DMARC = true` means a DMARC record was found.
- `No record found` is not evidence that DNS is unavailable.
- Multiple SPF records or missing DMARC policy should appear as invalid or missing evidence.

## 12. Bulk Validation Test

To test bulk behavior manually, extend `Program.cs` or add a temporary block:

```csharp
var bulkResults = await validator.ValidateBulkAsync(
    new[]
    {
        "person@gmail.com",
        "support@example.com",
        "invalid@",
        "person@mailinator.com"
    });

foreach (var result in bulkResults)
{
    Console.WriteLine(
        $"{result.Email} | {result.OverallStatus} | {result.RiskScore}");
}
```

Test oversized bulk requests:

```csharp
await validator.ValidateBulkAsync(
    Enumerable.Range(1, 101).Select(index => $"person{index}@example.com"));
```

With the default `MaximumBulkSize = 100`, this should throw
`ArgumentOutOfRangeException`.

## 13. Cancellation Test

Add this temporary block to the console app:

```csharp
using var source = new CancellationTokenSource();
await source.CancelAsync();

try
{
    await validator.ValidateAsync("person@example.com", source.Token);
}
catch (OperationCanceledException)
{
    Console.WriteLine("Cancellation was propagated successfully.");
}
```

Pass criterion: `OperationCanceledException` is received.

## 14. SMTP Safety Test

SMTP is disabled by default.

Before enabling SMTP:

- Use only a domain you own or are authorized to test.
- Keep probe volume low.
- Do not test real third-party recipient lists.
- Do not enable catch-all probing.
- Do not add random recipient enumeration.
- Do not add `DATA`, message content, OTPs, or verification emails.

Enable SMTP temporarily:

```csharp
options.EnableSmtpCheck = true;
options.SmtpSenderAddress = "noreply@yourdomain.com";
options.SmtpConnectionTimeoutMilliseconds = 5000;
options.MaximumMxHosts = 2;
options.AllowPrivateNetworkDnsTargets = false;
```

Use a domain you control:

```powershell
dotnet run --project samples\MailSentryManualTest\MailSentryManualTest.csproj -- "test@yourdomain.com"
```

Expected SMTP classifications:

| SMTP status | Meaning |
|---|---|
| `Accepted` | Server accepted the recipient probe as evidence |
| `Rejected` | A permanent recipient response was returned |
| `TemporaryFailure` | Greylisting or temporary server policy occurred |
| `ConnectionFailed` | Connection, greeting, or timeout failed |
| `Unsupported` | Server or policy did not permit usable probing |
| `Unknown` | Insufficient evidence |

Important:

- `250` is not proof of mailbox ownership.
- `550` is not always definitive.
- Catch-all domains may accept arbitrary recipients.
- A sender may receive server policy responses rather than mailbox evidence.
- MailSentry does not send emails or issue `DATA`.

## 15. Private Network Protection Test

The SMTP component is configured with:

```csharp
options.AllowPrivateNetworkDnsTargets = false;
```

This is the secure default. It should block loopback, private ranges, and
link-local targets. Do not enable `AllowPrivateNetworkDnsTargets` unless the
application explicitly has authorization for private network testing.

Never use the library against:

- Internal mail servers without authorization
- Public MX servers for bulk recipient enumeration
- Random recipient lists
- Cloud metadata or private service endpoints
- Port-scanning ranges

## 16. Catch-All Test

Catch-all probing remains unknown/unsupported and disabled by default:

```csharp
options.EnableCatchAllCheck = false;
```

When disabled, `Catch-all = false` or `Unknown` is acceptable.

Do not interpret one successful SMTP recipient response as catch-all evidence.
The current implementation intentionally does not perform catch-all probing
without explicitly extended opt-in logic.

## 17. Risk Score Manual Test

Test:

```powershell
dotnet run --project samples\MailSentryManualTest\MailSentryManualTest.csproj -- `
  "invalid@" `
  "person@mailinator.com" `
  "person@gmail.com" `
  "support@example.com"
```

Interpretation:

- Invalid syntax produces a critical score.
- Disposable domains increase the score.
- Role-based addresses are informational.
- Free providers are informational.
- Inconclusive SMTP evidence does not increase the score.
- The score is advisory and not a calibrated probability of delivery.

See [EmailRiskAnalyzer](</C:/Users/shiva/OneDrive/Desktop/Projects/VIBE-CODING/MainSentry/src/MailSentry.Risk/Services/EmailRiskAnalyzer.cs>) for the implemented rules.

## 18. Manual Test Record Template

Record each test:

| Field | Value |
|---|---|
| Date/time | |
| Tester | |
| Operating system | |
| .NET SDK | |
| Email/domain tested | |
| Network environment | |
| Enabled checks | |
| Overall status | |
| Syntax status | |
| Domain status | |
| DNS status | |
| MX status | |
| SPF/DMARC status | |
| SMTP status | |
| Risk score | |
| Expected result | |
| Actual result | |
| Pass/fail | |
| Notes | |

Example:

| Field | Value |
|---|---|
| Email tested | `person@gmail.com` |
| DNS status | Valid |
| MX status | Valid |
| Disposable | False |
| Free provider | Gmail |
| SPF/DMARC | Domain-dependent |
| SMTP enabled | False |
| Risk | Informational / low |
| Result | Pass |

## 19. Troubleshooting

### `dotnet` is not recognized

Install or repair the .NET 10 SDK, reopen PowerShell, and run:

```powershell
dotnet --info
```

### Build fails with analyzer errors

Run:

```powershell
dotnet build MailSentry.sln --configuration Release --no-incremental
```

Fix source or test errors. Do not disable analyzers simply to hide the issue.

### DNS lookup returns `TemporaryFailure`

Possible causes:

- Internet/DNS unavailable
- Firewall or VPN blocking UDP/TCP DNS
- Resolver timeout
- Corporate DNS filtering
- DNS split-horizon behavior

Try another network and rerun. Do not interpret timeout as non-existent domain.

### MX lookup returns no MX hosts

This can mean:

- The domain has no MX records
- Address fallback is used
- The DNS lookup is incomplete or timed out
- The domain has a null MX record

Check the individual result summary.

### Package restore fails

Clear local NuGet cache only if package corruption is suspected:

```powershell
dotnet nuget locals all --clear
dotnet restore MailSentry.sln
```

### SMTP returns `ConnectionFailed`

Possible causes:

- Port 25 blocked
- MX host unreachable
- Firewall/VPN restrictions
- Private-network protection
- SMTP timeout
- Hosting provider blocks outbound SMTP

Do not repeatedly retry the same server.

### SMTP returns `Accepted`

Treat it as evidence only. Do not claim mailbox existence or use it for proof of ownership.

## 20. Final Manual Pass Checklist

- [ ] .NET 10 SDK verified
- [ ] Solution restores successfully
- [ ] Release build has no warnings or errors
- [ ] Automated tests pass
- [ ] Valid and invalid syntax cases tested
- [ ] Internationalized domain tested
- [ ] DNS and MX tested
- [ ] Disposable dataset tested
- [ ] Free-provider dataset tested
- [ ] Role-based detection tested
- [ ] Typo suggestions tested
- [ ] SPF/DMARC tested
- [ ] Bulk limits tested
- [ ] Cancellation tested
- [ ] SMTP remains disabled unless explicitly authorized
- [ ] Private-network protection remains enabled
- [ ] No test sent email or issued `DATA`
- [ ] Test results were recorded
