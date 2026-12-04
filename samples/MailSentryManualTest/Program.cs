using Microsoft.Extensions.DependencyInjection;
using MailSentry.Core.Abstractions;
using MailSentry.EmailValidator.DependencyInjection;

var services = new ServiceCollection();

services.AddMailSentry(options =>
{
    // Safe local/network checks
    options.EnableSyntaxCheck = true;
    options.EnableDomainCheck = true;
    options.EnableDnsCheck = true;
    options.EnableMxCheck = true;
    options.EnableDisposableCheck = true;
    options.EnableFreeProviderCheck = true;
    options.EnableRoleBasedCheck = true;
    options.EnableTypoCheck = true;
    options.EnableSpfCheck = true;
    options.EnableDmarcCheck = true;

    // Keep both disabled during normal manual testing
    options.EnableSmtpCheck = false;
    options.EnableCatchAllCheck = false;

    options.NetworkTimeoutMilliseconds = 5000;
    options.MaximumBulkSize = 100;
    options.BulkConcurrency = 5;
});

using var provider = services.BuildServiceProvider();
var validator = provider.GetRequiredService<IEmailValidator>();

var addresses = args.Length > 0
    ? args
    : new[]
    {
        "shivamdevkota001@yopmail.com",
        "shivam.devkota@aventragroup.com",
    };

foreach (var address in addresses)
{
    try
    {
        var result = await validator.ValidateAsync(address);

        Console.WriteLine();
        Console.WriteLine($"Email:                 {result.Email}");
        Console.WriteLine($"Normalized:            {result.NormalizedEmail ?? "None"}");
        Console.WriteLine($"Overall:               {result.OverallStatus}");
        Console.WriteLine($"Syntax:                {result.SyntaxStatus}");
        Console.WriteLine($"Domain:                {result.DomainStatus}");
        Console.WriteLine($"DNS:                   {result.DnsStatus}");
        Console.WriteLine($"MX:                    {result.MxStatus}");
        Console.WriteLine($"SMTP:                  {result.SmtpStatus}");
        Console.WriteLine($"Mailbox:               {result.MailboxStatus}");
        Console.WriteLine($"Disposable:            {result.IsDisposable}");
        Console.WriteLine($"Free provider:         {result.ProviderName ?? "No"}");
        Console.WriteLine($"Role based:            {result.IsRoleBased}");
        Console.WriteLine($"Catch-all:             {result.IsCatchAll}");
        Console.WriteLine($"SPF:                   {result.HasSpf}");
        Console.WriteLine($"DMARC:                 {result.HasDmarc}");
        Console.WriteLine($"Suggested domain:      {result.SuggestedDomain ?? "None"}");
        Console.WriteLine($"Risk:                  {result.RiskScore}/100 ({result.RiskLevel})");
        Console.WriteLine($"Duration:              {result.ValidationDuration.TotalMilliseconds:F0} ms");
        Console.WriteLine("Check details:");

        foreach (var check in result.IndividualCheckResults)
        {
            Console.WriteLine(
                $"  {check.Name}: {check.Status} - {check.Summary ?? "No summary"}");
        }
    }
    catch (OperationCanceledException)
    {
        Console.WriteLine($"Cancelled: {address}");
    }
    catch (Exception exception)
    {
        Console.WriteLine($"Unexpected test error: {exception.GetType().Name}");
    }
}