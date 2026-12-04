namespace MailSentry.Core.Models;

public sealed record EmailParts(
    string OriginalEmail,
    string NormalizedEmail,
    string LocalPart,
    string Domain);
