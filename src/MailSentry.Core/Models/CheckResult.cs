using MailSentry.Core.Enums;

namespace MailSentry.Core.Models;

public sealed record CheckResult(
    string Name,
    CheckStatus Status,
    string? Summary = null,
    IReadOnlyDictionary<string, string>? Data = null,
    IReadOnlyList<string>? Errors = null,
    IReadOnlyList<string>? Warnings = null);
