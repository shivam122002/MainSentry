# Getting Started

Install `MailSentry.EmailValidator` from NuGet after its release:

```powershell
dotnet add package MailSentry.EmailValidator --version 0.1.0-alpha.1
```

## Dependency Injection

```csharp
builder.Services.AddMailSentry(options =>
{
    options.EnableSyntaxCheck = true;
    options.EnableSmtpCheck = false;
    options.BulkConcurrency = 5;
    options.MaximumBulkSize = 100;
});
```

## Single Validation

```csharp
public sealed class RegistrationService(IEmailValidator validator)
{
    public Task<EmailValidationResult> ValidateAsync(
        string email,
        CancellationToken cancellationToken)
    {
        return validator.ValidateAsync(email, cancellationToken);
    }
}
```

## Bulk Validation

```csharp
IReadOnlyList<EmailValidationResult> results =
    await validator.ValidateBulkAsync(
        addresses,
        cancellationToken);
```

Bulk validation enforces the configured maximum size and concurrency limits.

## Implemented scope

MailSentry provides syntax validation, domain/DNS/MX, basic SPF/DMARC lookup,
disposable and free-provider classification, role and typo hints, optional SMTP
evidence, bulk validation, and advisory risk scoring. See the [complete package and
usage guide](nuget-and-usage.md) for all options, limitations, and publishing details.
