using MailSentry.Core.Enums;
using MailSentry.Core.Options;
using MailSentry.Smtp.Services;

namespace MailSentry.Smtp.Tests;

public sealed class SmtpModuleTests
{
    [Fact]
    public async Task SmtpProbeIsDisabledByDefault()
    {
        var verifier = new SmtpVerifier(new MailSentryOptions());

        var result = await verifier.VerifyAsync(
            "person@example.com",
            ["mx.example.com"]);

        Assert.Equal(SmtpStatus.Unsupported, result.Status);
        Assert.Equal(MailboxStatus.Unknown, result.MailboxStatus);
    }

    [Fact]
    public async Task CatchAllProbeIsUnknownWhenDisabled()
    {
        var detector = new CatchAllDetector(new MailSentryOptions());

        var result = await detector.DetectAsync(
            "example.com",
            ["mx.example.com"]);

        Assert.Equal(MailSentry.Core.Models.CatchAllStatus.Unknown, result);
    }
}
