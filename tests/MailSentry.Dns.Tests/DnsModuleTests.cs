using MailSentry.Core.Enums;
using MailSentry.Dns.Services;

namespace MailSentry.Dns.Tests;

public sealed class DnsModuleTests
{
    [Theory]
    [InlineData("example.com", ValidationStatus.Valid)]
    [InlineData("mail.example.co.uk", ValidationStatus.Valid)]
    [InlineData("-example.com", ValidationStatus.Invalid)]
    [InlineData("example..com", ValidationStatus.Invalid)]
    [InlineData("localhost", ValidationStatus.Invalid)]
    public void DomainValidationClassifiesSyntax(
        string domain,
        ValidationStatus expected)
    {
        var validator = new DomainValidator();

        Assert.Equal(expected, validator.Validate(domain));
    }
}
