using MailSentry.Core.Abstractions;
using MailSentry.Core.Enums;
using MailSentry.Core.Models;

namespace MailSentry.Risk.Services;

public sealed class EmailRiskAnalyzer : IEmailRiskAnalyzer
{
    public RiskAssessment Analyze(EmailValidationResult result)
    {
        var score = 0;
        var reasons = new List<string>();

        if (result.SyntaxStatus == ValidationStatus.Invalid)
        {
            score += 100;
            reasons.Add("Invalid syntax.");
        }

        if (result.DomainStatus == ValidationStatus.Invalid)
        {
            score += 60;
            reasons.Add("Domain syntax or resolution is invalid.");
        }

        if (result.IsDisposable)
        {
            score += 45;
            reasons.Add("The domain is in the disposable-domain dataset.");
        }

        if (result.MxStatus == ValidationStatus.Invalid)
        {
            score += 50;
            reasons.Add("The domain does not have usable mail infrastructure.");
        }

        if (result.MxStatus == ValidationStatus.Valid &&
            result.DnsStatus == ValidationStatus.Valid)
        {
            score = Math.Min(score, 35);
        }

        if (result.IsRoleBased)
        {
            reasons.Add("The address uses a role-based local-part.");
        }

        if (result.IsFreeProvider)
        {
            reasons.Add("The address belongs to a free email provider.");
        }

        if (result.IsCatchAll)
        {
            score += 10;
            reasons.Add("Catch-all evidence adds mailbox-level uncertainty.");
        }

        if (result.SmtpStatus == SmtpStatus.TemporaryFailure ||
            result.SmtpStatus == SmtpStatus.Unknown ||
            result.SmtpStatus == SmtpStatus.Unsupported)
        {
            reasons.Add("SMTP evidence is inconclusive and does not increase the risk score.");
        }

        score = Math.Clamp(score, 0, 100);
        var level = score switch
        {
            >= 80 => RiskLevel.Critical,
            >= 60 => RiskLevel.High,
            >= 30 => RiskLevel.Medium,
            > 0 => RiskLevel.Low,
            _ => RiskLevel.None
        };

        return new RiskAssessment(score, level, reasons);
    }
}
