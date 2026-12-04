using MailSentry.Core.Enums;

namespace MailSentry.Core.Models;

public sealed record SyntaxValidationResult(
    ValidationStatus Status,
    EmailParts? Parts,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> Warnings);
