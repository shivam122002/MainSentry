using System.Globalization;
using MailSentry.Core.Abstractions;
using MailSentry.Core.Enums;
using MailSentry.Core.Models;
using MailSentry.Core.Options;

namespace MailSentry.EmailValidator.Services;

public sealed class EmailSyntaxValidator : IEmailSyntaxValidator
{
    private readonly MailSentryOptions _options;

    public EmailSyntaxValidator(MailSentryOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options;
    }

    public SyntaxValidationResult Validate(string email)
    {
        if (email is null)
        {
            return Failure("Email is required.");
        }

        if (email.Length == 0)
        {
            return Failure("Email is empty.");
        }

        if (email.Length > _options.MaximumEmailLength)
        {
            return Failure($"Email exceeds the maximum length of {_options.MaximumEmailLength} characters.");
        }

        if (email.Any(char.IsControl))
        {
            return Failure("Email contains control characters.");
        }

        var atCount = email.Count(static character => character == '@');
        if (atCount != 1)
        {
            return atCount == 0
                ? Failure("Email is missing '@'.")
                : Failure("Email contains more than one '@'.");
        }

        var separator = email.IndexOf('@');
        var localPart = email[..separator];
        var domain = email[(separator + 1)..];

        if (localPart.Length == 0)
        {
            return Failure("Email is missing a local part.");
        }

        if (domain.Length == 0)
        {
            return Failure("Email is missing a domain.");
        }

        if (localPart.Length > 64)
        {
            return Failure("The local part exceeds 64 characters.");
        }

        if (!IsValidLocalPart(localPart))
        {
            return Failure("The local part contains invalid syntax.");
        }

        if (!TryNormalizeDomain(domain, out var normalizedDomain, out var domainError))
        {
            return Failure(domainError);
        }

        var normalizedEmail = $"{localPart}@{normalizedDomain}";
        var parts = new EmailParts(email, normalizedEmail, localPart, normalizedDomain);
        return new SyntaxValidationResult(
            ValidationStatus.Valid,
            parts,
            Array.Empty<string>(),
            Array.Empty<string>());
    }

    private static bool IsValidLocalPart(string localPart)
    {
        if (localPart.StartsWith('.') ||
            localPart.EndsWith('.') ||
            localPart.Contains("..", StringComparison.Ordinal))
        {
            return false;
        }

        foreach (var character in localPart)
        {
            var valid =
                char.IsAsciiLetterOrDigit(character) ||
                "!#$%&'*+-/=?^_`{|}~.".Contains(character);
            if (!valid)
            {
                return false;
            }
        }

        return true;
    }

    private static bool TryNormalizeDomain(
        string domain,
        out string normalizedDomain,
        out string error)
    {
        normalizedDomain = string.Empty;
        error = string.Empty;

        if (domain.Length > 253)
        {
            error = "The domain exceeds 253 characters.";
            return false;
        }

        try
        {
            var idn = new IdnMapping
            {
                UseStd3AsciiRules = true
            };
            var asciiDomain = idn.GetAscii(domain).TrimEnd('.').ToLowerInvariant();

            if (asciiDomain.Length == 0)
            {
                error = "The domain is empty.";
                return false;
            }

            var labels = asciiDomain.Split('.');
            if (labels.Any(static label =>
                    label.Length == 0 ||
                    label.Length > 63 ||
                    label.StartsWith('-') ||
                    label.EndsWith('-')))
            {
                error = "The domain contains an invalid DNS label.";
                return false;
            }

            foreach (var character in asciiDomain)
            {
                if (!(char.IsAsciiLetterOrDigit(character) || character == '-' || character == '.'))
                {
                    error = "The domain contains invalid characters.";
                    return false;
                }
            }

            normalizedDomain = asciiDomain;
            return true;
        }
        catch (ArgumentException)
        {
            error = "The internationalized domain name is invalid.";
            return false;
        }
    }

    private static SyntaxValidationResult Failure(string error)
    {
        return new SyntaxValidationResult(
            ValidationStatus.Invalid,
            null,
            new[] { error },
            Array.Empty<string>());
    }
}
