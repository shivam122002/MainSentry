# Technical Limitations and Security Risks

## Mailbox Existence

SMTP recipient probing is not a guarantee of mailbox ownership. Server policies,
spam controls, catch-all domains, greylisting, anti-abuse proxies, and temporary
configuration can make responses unreliable. MailSentry will present SMTP evidence,
not proof.

## DNS Reliability

DNS can return false NXDOMAIN, timeout, SERVFAIL, split-horizon results, cached results,
or transient network failures. These states will remain distinct and transient failures
must not be converted to a permanent nonexistent-domain result.

## Internationalized Domains

Internationalized domain support is best-effort and depends on framework IDNA behavior.
The supplied email is not silently rewritten. Normalization is reported separately.

## SMTP Abuse and Safety

Recipient probing can be treated as abusive enumeration. SMTP probing is disabled by
default, limited to explicit opt-in, and subject to bounded concurrency, timeouts,
single-connection cleanup, sender identity configuration, and no DATA or message content.
No bypass, evasion, verification-email, OTP, or aggressive retry behavior is permitted.

## Catch-All Detection

The library will not claim catch-all status after one accepted probe. Catch-all probing
is opt-in, low-volume, rate-limited, and most useful as an inconclusive/unknown result
for ordinary validation.

## Data Privacy

Email addresses are personal data in many jurisdictions. The library does not persist
addresses unless the consuming application chooses to do so. Logs should mask addresses
and default to PII-safe behavior.

## Network and Resource Controls

The library must not become a port scanner or network enumeration tool. Implementations
will limit host resolution, MX host count, connection count, total duration, bulk
concurrency, input length, and retry count. Unsafe or private destination policy must
be configurable and documented for deployment environments.

## Dataset Licensing

Only permissively licensed or locally authored datasets should be bundled initially.
Public data synchronization is optional and must include source/license information.
Users remain responsible for how a consumer deploys and updates a dataset.
