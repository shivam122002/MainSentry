using System.Net;
using DnsClient;
using DnsClient.Protocol;
using MailSentry.Core.Abstractions;
using MailSentry.Core.Enums;
using MailSentry.Core.Models;
using MailSentry.Core.Options;

namespace MailSentry.Dns.Services;

public sealed class DomainValidator : IDomainValidator
{
    public ValidationStatus Validate(string domain)
    {
        if (string.IsNullOrWhiteSpace(domain) || domain.Length > 253)
        {
            return ValidationStatus.Invalid;
        }

        var labels = domain.Split('.');
        if (labels.Length < 2)
        {
            return ValidationStatus.Invalid;
        }

        foreach (var label in labels)
        {
            if (label.Length is 0 or > 63 ||
                label.StartsWith('-') ||
                label.EndsWith('-') ||
                label.Any(static character =>
                    !char.IsAsciiLetterOrDigit(character) && character != '-'))
            {
                return ValidationStatus.Invalid;
            }
        }

        return ValidationStatus.Valid;
    }
}

public sealed class DnsValidator : IDnsValidator
{
    private static readonly string[] TransientWarning =
        ["A DNS lookup returned a transient or timeout state."];

    private readonly LookupClient _client;
    private readonly MailSentryOptions _options;

    public DnsValidator(MailSentryOptions options)
    {
        _options = options;
        _client = new LookupClient();
    }

    public async Task<DnsValidationResult> ValidateAsync(
        string domain,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var a = await QueryAsync(domain, QueryType.A, cancellationToken).ConfigureAwait(false);
        var aaaa = await QueryAsync(domain, QueryType.AAAA, cancellationToken).ConfigureAwait(false);
        var mx = await QueryAsync(domain, QueryType.MX, cancellationToken).ConfigureAwait(false);
        var txt = await QueryAsync(domain, QueryType.TXT, cancellationToken).ConfigureAwait(false);
        var ns = await QueryAsync(domain, QueryType.NS, cancellationToken).ConfigureAwait(false);

        var hasDnsFailure = new[] { a, aaaa, mx, txt, ns }
            .Any(static result => result.Status == CheckStatus.TemporaryFailure);
        var hasRecords = new[] { a, aaaa, mx, txt, ns }
            .Any(static result => result.Values.Count > 0);

        var status = hasDnsFailure
            ? ValidationStatus.TemporaryFailure
            : hasRecords
                ? ValidationStatus.Valid
                : ValidationStatus.Unknown;

        return new DnsValidationResult(
            status,
            a,
            aaaa,
            mx,
            txt,
            ns,
            status == ValidationStatus.TemporaryFailure
                ? TransientWarning
                : Array.Empty<string>());
    }

    private async Task<DnsLookupStatus> QueryAsync(
        string domain,
        QueryType queryType,
        CancellationToken cancellationToken)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(_options.NetworkTimeoutMilliseconds);
            var response = await _client.QueryAsync(domain, queryType, cancellationToken: timeout.Token)
                .ConfigureAwait(false);

            if (response.HasError)
            {
                var temporary = response.Header.ResponseCode is
                    DnsHeaderResponseCode.ServerFailure or
                    DnsHeaderResponseCode.NotImplemented;
                return new DnsLookupStatus(
                    true,
                    temporary ? CheckStatus.TemporaryFailure : CheckStatus.Failed,
                    Array.Empty<string>(),
                    response.ErrorMessage);
            }

            var values = response.Answers
                .Select(static record => record switch
                {
                    ARecord a => a.Address.ToString(),
                    AaaaRecord aaaa => aaaa.Address.ToString(),
                    MxRecord mx => $"{mx.Exchange.Value.TrimEnd('.')}:{mx.Preference}",
                    TxtRecord txt => string.Join(" ", txt.Text),
                    NsRecord ns => ns.NSDName.Value.TrimEnd('.'),
                    _ => record.ToString()
                })
                .Where(static value => !string.IsNullOrWhiteSpace(value))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            return new DnsLookupStatus(
                true,
                values.Length == 0 ? CheckStatus.Unknown : CheckStatus.Passed,
                values);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new DnsLookupStatus(
                true,
                CheckStatus.TemporaryFailure,
                Array.Empty<string>(),
                "DNS lookup timed out.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            return new DnsLookupStatus(
                true,
                CheckStatus.TemporaryFailure,
                Array.Empty<string>(),
                "DNS lookup failed.");
        }
    }
}

public sealed class MxRecordValidator : IMxRecordValidator
{
    private readonly LookupClient _client = new();
    private readonly MailSentryOptions _options;

    public MxRecordValidator(MailSentryOptions options)
    {
        _options = options;
    }

    public async Task<MxValidationResult> ValidateAsync(
        string domain,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_options.NetworkTimeoutMilliseconds);

        try
        {
            var response = await _client.QueryAsync(domain, QueryType.MX, cancellationToken: timeout.Token)
                .ConfigureAwait(false);

            if (response.HasError)
            {
                return new MxValidationResult(
                    ValidationStatus.TemporaryFailure,
                    Array.Empty<MxHost>(),
                    false,
                    false,
                    response.ErrorMessage);
            }

            var mxRecords = response.Answers.MxRecords().ToArray();
            if (mxRecords.Length == 1 &&
                mxRecords[0].Exchange.Value == ".")
            {
                return new MxValidationResult(
                    ValidationStatus.Invalid,
                    Array.Empty<MxHost>(),
                    true,
                    false,
                    "The domain publishes a null MX record and explicitly does not accept email.");
            }

            var hosts = mxRecords
                .Select(static record => new MxHost(
                    record.Exchange.Value.TrimEnd('.'),
                    record.Preference))
                .Where(static host => !string.IsNullOrWhiteSpace(host.Host))
                .OrderBy(static host => host.Priority)
                .Take(_options.MaximumMxHosts)
                .ToArray();

            if (hosts.Length == 0)
            {
                return new MxValidationResult(
                    ValidationStatus.Unknown,
                    Array.Empty<MxHost>(),
                    false,
                    false,
                    "No MX records were returned. Address fallback may need separate verification.");
            }

            return new MxValidationResult(
                ValidationStatus.Valid,
                hosts,
                false,
                false,
                "MX infrastructure is configured.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new MxValidationResult(
                ValidationStatus.TemporaryFailure,
                Array.Empty<MxHost>(),
                false,
                false,
                "MX lookup timed out.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            return new MxValidationResult(
                ValidationStatus.TemporaryFailure,
                Array.Empty<MxHost>(),
                false,
                false,
                "MX lookup failed.");
        }
    }
}

public sealed class SpfValidator : ISpfValidator
{
    private readonly LookupClient _client = new();
    private readonly MailSentryOptions _options;

    public SpfValidator(MailSentryOptions options)
    {
        _options = options;
    }

    public async Task<AuthenticationRecordResult> ValidateAsync(
        string domain,
        CancellationToken cancellationToken = default)
    {
        var response = await QueryTxtAsync(domain, cancellationToken).ConfigureAwait(false);
        var records = response
            .Where(static text => text.StartsWith("v=spf1", StringComparison.OrdinalIgnoreCase))
            .ToArray();

        if (records.Length == 0)
        {
            return new AuthenticationRecordResult(
                ValidationStatus.Unknown,
                false,
                Array.Empty<string>(),
                false,
                "No SPF record was found.");
        }

        if (records.Length > 1)
        {
            return new AuthenticationRecordResult(
                ValidationStatus.Invalid,
                true,
                records,
                true,
                "Multiple SPF records were found.");
        }

        var malformed = records[0].Split(' ', StringSplitOptions.RemoveEmptyEntries).Length < 2;
        return new AuthenticationRecordResult(
            malformed ? ValidationStatus.Invalid : ValidationStatus.Valid,
            true,
            records,
            malformed,
            malformed ? "The SPF record appears malformed." : "One SPF record was found.");
    }

    private async Task<IReadOnlyList<string>> QueryTxtAsync(
        string domain,
        CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_options.NetworkTimeoutMilliseconds);
        try
        {
            var response = await _client.QueryAsync(domain, QueryType.TXT, cancellationToken: timeout.Token)
                .ConfigureAwait(false);
            if (response.HasError)
            {
                return Array.Empty<string>();
            }

            return response.Answers.TxtRecords()
                .SelectMany(static record => record.Text)
                .ToArray();
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Array.Empty<string>();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            return Array.Empty<string>();
        }
    }
}

public sealed class DmarcValidator : IDmarcValidator
{
    private readonly LookupClient _client = new();
    private readonly MailSentryOptions _options;

    public DmarcValidator(MailSentryOptions options)
    {
        _options = options;
    }

    public async Task<AuthenticationRecordResult> ValidateAsync(
        string domain,
        CancellationToken cancellationToken = default)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_options.NetworkTimeoutMilliseconds);
        try
        {
            var dmarcDomain = "_dmarc." + domain;
            var response = await _client.QueryAsync(dmarcDomain, QueryType.TXT, cancellationToken: timeout.Token)
                .ConfigureAwait(false);
            if (response.HasError)
            {
                return new AuthenticationRecordResult(
                    ValidationStatus.Unknown,
                    false,
                    Array.Empty<string>(),
                    false,
                    response.ErrorMessage);
            }

            var records = response.Answers.TxtRecords()
                .SelectMany(static record => record.Text)
                .Where(static text => text.StartsWith("v=DMARC1", StringComparison.OrdinalIgnoreCase))
                .ToArray();

            if (records.Length == 0)
            {
                return new AuthenticationRecordResult(
                    ValidationStatus.Unknown,
                    false,
                    Array.Empty<string>(),
                    false,
                    "No DMARC record was found.");
            }

            var malformed = records.Length > 1 ||
                !records[0].Contains("p=", StringComparison.OrdinalIgnoreCase);
            return new AuthenticationRecordResult(
                malformed ? ValidationStatus.Invalid : ValidationStatus.Valid,
                true,
                records,
                malformed,
                malformed
                    ? "The DMARC configuration is missing a policy or is duplicated."
                    : "One DMARC record was found.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new AuthenticationRecordResult(
                ValidationStatus.TemporaryFailure,
                false,
                Array.Empty<string>(),
                false,
                "DMARC lookup timed out.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            return new AuthenticationRecordResult(
                ValidationStatus.TemporaryFailure,
                false,
                Array.Empty<string>(),
                false,
                "DMARC lookup failed.");
        }
    }
}
