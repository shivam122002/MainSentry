using MailSentry.Core.Abstractions;
using MailSentry.EmailValidator.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;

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

Console.WriteLine($"{result.Email}: {result.SyntaxStatus}");
