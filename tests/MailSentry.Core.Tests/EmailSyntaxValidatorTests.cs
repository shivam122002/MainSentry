using MailSentry.Core.Enums;
using MailSentry.Core.Options;
using MailSentry.EmailValidator.Services;

namespace MailSentry.Core.Tests;

public sealed class EmailSyntaxValidatorTests
{
    [Theory]
    [InlineData("person@example.com")]
    [InlineData("first.last+tag@example.co.uk")]
    [InlineData("user@bücher.de")]
    public void ValidEmailsPass(string email)
    {
        var validator = new EmailSyntaxValidator(new MailSentryOptions());

        var result = validator.Validate(email);

        Assert.Equal(ValidationStatus.Valid, result.Status);
        Assert.NotNull(result.Parts);
    }

    [Theory]
    [InlineData("")]
    [InlineData("missing-at.example.com")]
    [InlineData("@example.com")]
    [InlineData("person@")]
    [InlineData("person@@example.com")]
    [InlineData(".person@example.com")]
    [InlineData("person..tag@example.com")]
    [InlineData("person@-example.com")]
    [InlineData("person@example..com")]
    [InlineData("person@exam ple.com")]
    public void InvalidEmailsFail(string email)
    {
        var validator = new EmailSyntaxValidator(new MailSentryOptions());

        var result = validator.Validate(email);

        Assert.Equal(ValidationStatus.Invalid, result.Status);
        Assert.NotEmpty(result.Errors);
    }
}
