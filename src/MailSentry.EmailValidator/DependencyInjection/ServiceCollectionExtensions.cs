using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MailSentry.Core.Abstractions;
using MailSentry.Core.Options;
using MailSentry.Dns.Services;
using MailSentry.Disposable.Services;
using MailSentry.Risk.Services;
using MailSentry.Smtp.Services;

namespace MailSentry.EmailValidator.DependencyInjection;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddMailSentry(
        this IServiceCollection services,
        Action<MailSentryOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        var options = new MailSentryOptions();
        configure?.Invoke(options);
        ValidateOptions(options);

        services.AddOptions();
        services.Configure<MailSentryOptions>(configured =>
        {
            configure?.Invoke(configured);
        });
        services.TryAddSingleton<MailSentryOptions>(options);
        services.TryAddSingleton<IEmailSyntaxValidator, Services.EmailSyntaxValidator>();
        services.TryAddSingleton<IDomainValidator, DomainValidator>();
        services.TryAddSingleton<IDnsValidator, DnsValidator>();
        services.TryAddSingleton<IMxRecordValidator, MxRecordValidator>();
        services.TryAddSingleton<ISpfValidator, SpfValidator>();
        services.TryAddSingleton<IDmarcValidator, DmarcValidator>();
        services.TryAddSingleton<IDisposableEmailDetector, DisposableEmailDetector>();
        services.TryAddSingleton<IFreeEmailProviderDetector, FreeEmailProviderDetector>();
        services.TryAddSingleton<IRoleBasedEmailDetector, RoleBasedEmailDetector>();
        services.TryAddSingleton<ITypoDetector, TypoDetector>();
        services.TryAddSingleton<ISmtpVerifier, SmtpVerifier>();
        services.TryAddSingleton<ICatchAllDetector, CatchAllDetector>();
        services.TryAddSingleton<IEmailRiskAnalyzer, EmailRiskAnalyzer>();
        services.TryAddSingleton<IEmailValidator, Services.MailSentryValidator>();
        return services;
    }

    private static void ValidateOptions(MailSentryOptions options)
    {
        if (options.MaximumBulkSize is < 1 or > 10_000)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "MaximumBulkSize must be between 1 and 10000.");
        }

        if (options.BulkConcurrency is < 1 or > 20)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "BulkConcurrency must be between 1 and 20.");
        }

        if (options.NetworkTimeoutMilliseconds is < 100 or > 300_000)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "NetworkTimeoutMilliseconds must be between 100 and 300000.");
        }

        if (options.MaximumMxHosts is < 1 or > 100)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "MaximumMxHosts must be between 1 and 100.");
        }
    }
}
