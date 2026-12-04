using System.Net;
using System.Net.Sockets;
using System.Text;
using MailSentry.Core.Abstractions;
using MailSentry.Core.Enums;
using MailSentry.Core.Models;
using MailSentry.Core.Options;

namespace MailSentry.Smtp.Services;

public sealed class SmtpVerifier : ISmtpVerifier
{
    private static readonly string[] NoWarnings = Array.Empty<string>();
    private static readonly string[] TemporaryWarning =
        ["Temporary SMTP evidence must not be interpreted as rejection."];
    private static readonly string[] AcceptedWarning =
        ["A 250 response is not proof of mailbox ownership."];
    private static readonly string[] RejectedWarning =
        ["Server policy or catch-all behavior can make rejection ambiguous."];
    private static readonly string[] DisabledWarning =
        ["EnableSmtpCheck must be explicitly enabled."];

    private readonly MailSentryOptions _options;

    public SmtpVerifier(MailSentryOptions options)
    {
        _options = options;
    }

    public async Task<SmtpVerificationResult> VerifyAsync(
        string email,
        IReadOnlyList<string> mxHosts,
        CancellationToken cancellationToken = default)
    {
        if (!_options.EnableSmtpCheck)
        {
            return new SmtpVerificationResult(
                SmtpStatus.Unsupported,
                MailboxStatus.Unknown,
                "SMTP recipient probing is disabled.",
                DisabledWarning);
        }

        if (mxHosts.Count == 0)
        {
            return new SmtpVerificationResult(
                SmtpStatus.Unsupported,
                MailboxStatus.Unknown,
                "No MX host was available for SMTP evidence.",
                Array.Empty<string>());
        }

        foreach (var host in mxHosts.Take(_options.MaximumMxHosts))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!IsAllowedHost(host))
            {
                continue;
            }

            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeout.CancelAfter(_options.SmtpConnectionTimeoutMilliseconds);
                using var client = new TcpClient();
                await client.ConnectAsync(host, 25, timeout.Token).ConfigureAwait(false);
                await using var stream = client.GetStream();
                using var reader = new StreamReader(
                    stream,
                    Encoding.ASCII,
                    false,
                    1024,
                    leaveOpen: true);
                await using var writer = new StreamWriter(
                    stream,
                    new UTF8Encoding(false),
                    1024,
                    leaveOpen: true);
                writer.NewLine = "\r\n";
                writer.AutoFlush = true;

                var greeting = await ReadResponseAsync(reader, timeout.Token).ConfigureAwait(false);
                if (!IsCode(greeting, 220))
                {
                    return new SmtpVerificationResult(
                        SmtpStatus.ConnectionFailed,
                        MailboxStatus.Unknown,
                        "The server did not return a valid SMTP greeting.",
                        Array.Empty<string>());
                }

                await writer.WriteLineAsync($"EHLO mail-sentry.local".AsMemory(), timeout.Token)
                    .ConfigureAwait(false);
                var ehlo = await ReadResponseAsync(reader, timeout.Token).ConfigureAwait(false);
                if (!IsCode(ehlo, 250))
                {
                    await writer.WriteLineAsync("HELO mail-sentry.local".AsMemory(), timeout.Token)
                        .ConfigureAwait(false);
                    ehlo = await ReadResponseAsync(reader, timeout.Token).ConfigureAwait(false);
                    if (!IsCode(ehlo, 250))
                    {
                        return new SmtpVerificationResult(
                            SmtpStatus.Unsupported,
                            MailboxStatus.Unknown,
                            "The SMTP server did not support EHLO or HELO.",
                            Array.Empty<string>());
                    }
                }

                await writer.WriteLineAsync(
                    $"MAIL FROM:<{_options.SmtpSenderAddress}>".AsMemory(),
                    timeout.Token).ConfigureAwait(false);
                var mail = await ReadResponseAsync(reader, timeout.Token).ConfigureAwait(false);
                if (IsTemporary(mail))
                {
                    return new SmtpVerificationResult(
                        SmtpStatus.TemporaryFailure,
                        MailboxStatus.Unknown,
                        "The SMTP server issued a temporary MAIL FROM failure.",
                        Array.Empty<string>());
                }

                if (!IsCode(mail, 250))
                {
                    return new SmtpVerificationResult(
                        SmtpStatus.Unsupported,
                        MailboxStatus.Unknown,
                        "The SMTP server rejected or restricted the sender handshake.",
                        Array.Empty<string>());
                }

                await writer.WriteLineAsync(
                    $"RCPT TO:<{email}>".AsMemory(),
                    timeout.Token).ConfigureAwait(false);
                var recipient = await ReadResponseAsync(reader, timeout.Token).ConfigureAwait(false);

                if (IsTemporary(recipient))
                {
                    return new SmtpVerificationResult(
                        SmtpStatus.TemporaryFailure,
                        MailboxStatus.Unknown,
                        "Greylisting or another temporary policy may have affected the probe.",
                        TemporaryWarning);
                }

                if (IsCode(recipient, 250) ||
                    IsCode(recipient, 251))
                {
                    return new SmtpVerificationResult(
                        SmtpStatus.Accepted,
                        MailboxStatus.LikelyDeliverable,
                        "The server accepted the recipient probe as SMTP evidence.",
                        AcceptedWarning);
                }

                if (IsCode(recipient, 550) ||
                    IsCode(recipient, 551) ||
                    IsCode(recipient, 552) ||
                    IsCode(recipient, 553) ||
                    IsCode(recipient, 554))
                {
                    return new SmtpVerificationResult(
                        SmtpStatus.Rejected,
                        MailboxStatus.Rejected,
                        "The server issued a permanent recipient rejection.",
                        RejectedWarning);
                }

                return new SmtpVerificationResult(
                    SmtpStatus.Unknown,
                    MailboxStatus.Unknown,
                    "The SMTP response was not sufficient for classification.",
                    Array.Empty<string>());
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return new SmtpVerificationResult(
                    SmtpStatus.ConnectionFailed,
                    MailboxStatus.Unknown,
                    "SMTP probing timed out.",
                    Array.Empty<string>());
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (SocketException)
            {
                continue;
            }
        }

        return new SmtpVerificationResult(
            SmtpStatus.ConnectionFailed,
            MailboxStatus.Unknown,
            "No MX host could be reached.",
            Array.Empty<string>());
    }

    private bool IsAllowedHost(string host)
    {
        if (_options.AllowPrivateNetworkDnsTargets)
        {
            return true;
        }

        foreach (var address in Dns.GetHostAddresses(host))
        {
            if (address.IsIPv6LinkLocal ||
                address.IsIPv6SiteLocal ||
                IPAddress.IsLoopback(address))
            {
                return false;
            }

            if (address is IPAddress v4)
            {
                var bytes = v4.GetAddressBytes();
                if (bytes[0] == 10 ||
                    (bytes[0] == 172 && bytes[1] is >= 16 and <= 31) ||
                    (bytes[0] == 192 && bytes[1] == 168) ||
                    (bytes[0] == 169 && bytes[1] == 254))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static async Task<string> ReadResponseAsync(
        StreamReader reader,
        CancellationToken cancellationToken)
    {
        var line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
        var response = line ?? string.Empty;
        while (response.Length >= 4 && response[3] == '-')
        {
            line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
            if (line is null)
            {
                break;
            }

            response += "\n" + line;
        }

        return response;
    }

    private static bool IsCode(string response, int code)
    {
        return response.StartsWith(code.ToString(System.Globalization.CultureInfo.InvariantCulture),
            StringComparison.Ordinal);
    }

    private static bool IsTemporary(string response)
    {
        return response.Length >= 3 &&
            response[..3].All(char.IsAsciiDigit) &&
            response[0] == '4';
    }
}

public sealed class CatchAllDetector : ICatchAllDetector
{
    private readonly MailSentryOptions _options;

    public CatchAllDetector(MailSentryOptions options)
    {
        _options = options;
    }

    public Task<CatchAllStatus> DetectAsync(
        string domain,
        IReadOnlyList<string> mxHosts,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_options.EnableCatchAllCheck)
        {
            return Task.FromResult(CatchAllStatus.Unknown);
        }

        return Task.FromResult(CatchAllStatus.Unsupported);
    }
}
