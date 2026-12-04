using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MailSentry.Core.Abstractions;
using MailSentry.Core.Enums;
using MailSentry.Core.Options;
using MailSentry.EmailValidator.DependencyInjection;
using MailSentry.EmailValidator.Services;

namespace MailSentry.EmailValidator.Tests;

public sealed class MailSentryValidatorTests
{
    private static readonly string[] BulkEmails =
    [
        "valid@example.com",
        "invalid@",
        "other@example.org"
    ];

    private static readonly string[] OversizedBulkEmails =
    [
        "one@example.com",
        "two@example.com",
        "three@example.com"
    ];

    [Fact]
    public async Task DependencyInjectionResolvesPrimaryValidator()
    {
        var services = new ServiceCollection();
        services.AddMailSentry(options =>
        {
            options.EnableDnsCheck = false;
            options.EnableMxCheck = false;
            options.EnableSpfCheck = false;
            options.EnableDmarcCheck = false;
        });
        using var provider = services.BuildServiceProvider();

        var validator = provider.GetRequiredService<IEmailValidator>();
        var result = await validator.ValidateAsync("person@example.com");

        Assert.NotNull(result);
        Assert.Equal(ValidationStatus.Valid, result.SyntaxStatus);
        Assert.Equal(ValidationStatus.Valid, result.DomainStatus);
    }

    [Fact]
    public async Task InvalidAddressDoesNotRemainValid()
    {
        var options = Options.Create(new MailSentryOptions());
        var syntax = new EmailSyntaxValidator(options.Value);
        var validator = new MailSentryValidator(syntax, options);

        var result = await validator.ValidateAsync("person@");

        Assert.Equal(OverallStatus.Invalid, result.OverallStatus);
        Assert.Equal(ValidationStatus.Invalid, result.SyntaxStatus);
        Assert.Equal(RiskLevel.Critical, result.RiskLevel);
    }

    [Fact]
    public async Task BulkValidationUsesControlledConcurrency()
    {
        var options = Options.Create(new MailSentryOptions
        {
            MaximumBulkSize = 10,
            BulkConcurrency = 2
        });
        var validator = new MailSentryValidator(
            new EmailSyntaxValidator(options.Value),
            options);

        var results = await validator.ValidateBulkAsync(
            BulkEmails);

        Assert.Equal(3, results.Count);
        Assert.Contains(results, result => result.SyntaxStatus == ValidationStatus.Valid);
        Assert.Contains(results, result => result.SyntaxStatus == ValidationStatus.Invalid);
    }

    [Fact]
    public void InvalidConfigurationIsRejected()
    {
        var services = new ServiceCollection();

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            services.AddMailSentry(options => options.BulkConcurrency = 0));
    }

    [Fact]
    public async Task BulkValidationRejectsOversizedRequests()
    {
        var options = Options.Create(new MailSentryOptions
        {
            MaximumBulkSize = 2
        });
        var validator = new MailSentryValidator(
            new EmailSyntaxValidator(options.Value),
            options);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => validator.ValidateBulkAsync(
                OversizedBulkEmails));
    }

    [Fact]
    public async Task CancellationIsPropagated()
    {
        var options = Options.Create(new MailSentryOptions());
        var validator = new MailSentryValidator(
            new EmailSyntaxValidator(options.Value),
            options);
        using var source = new CancellationTokenSource();
        await source.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => validator.ValidateAsync("person@example.com", source.Token));
    }
}
