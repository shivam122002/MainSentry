using MailSentry.Core.Enums;
using MailSentry.Core.Models;
using MailSentry.Core.Options;
using MailSentry.Disposable.Services;
using MailSentry.Risk.Services;

namespace MailSentry.Core.Tests;

public sealed class EmailIntelligenceTests
{
    [Fact]
    public void DisposableDetectionSupportsSubdomainsAndCustomDomains()
    {
        var options = new MailSentryOptions
        {
            CustomDisposableDomains = ["custom-trash.example"]
        };
        var detector = new DisposableEmailDetector(options);

        Assert.True(detector.IsDisposable("mail.mailinator.com"));
        Assert.True(detector.IsDisposable("custom-trash.example"));
        Assert.False(detector.IsDisposable("example.com"));
    }

    [Fact]
    public void FreeProviderAndRoleDetectionUseMaintainableDatasets()
    {
        var options = new MailSentryOptions();
        var providers = new FreeEmailProviderDetector(options);
        var roles = new RoleBasedEmailDetector(options);
        var typos = new TypoDetector();

        Assert.True(providers.TryGetProvider("gmail.com", out var provider));
        Assert.Equal("Gmail", provider);
        Assert.True(roles.IsRoleBased("support"));
        Assert.False(roles.IsRoleBased("alex"));
        Assert.Equal("gmail.com", typos.Suggest("gmial.com"));
    }

    [Fact]
    public void RiskAnalyzerDoesNotTreatSmtpInconclusiveAsRisky()
    {
        var analyzer = new EmailRiskAnalyzer();
        var result = new EmailValidationResult
        {
            Email = "person@example.com",
            SyntaxStatus = ValidationStatus.Valid,
            DomainStatus = ValidationStatus.Valid,
            DnsStatus = ValidationStatus.Valid,
            MxStatus = ValidationStatus.Valid,
            SmtpStatus = SmtpStatus.Unknown
        };

        var assessment = analyzer.Analyze(result);

        Assert.True(assessment.Score < 30);
        Assert.Contains(
            assessment.Reasons,
            reason => reason.Contains("inconclusive", StringComparison.OrdinalIgnoreCase));
    }
}
