# MailSentry Phased Implementation Plan

## Phase 0 — Architecture and Planning

- Finalize package boundaries and dependency direction.
- Define core models, enums, options, and contracts.
- Document DNS, SMTP, security, privacy, and result semantics.
- Create solution and build placeholders.
- Produce phase gates and test strategy.

Exit criteria: Architecture approved; all Phase 1 work items and public API boundaries
are reviewed.

## Phase 1 — Core Foundation

- Create `MailSentry.sln` and independent projects.
- Implement shared build props and central NuGet package props.
- Implement Core models, statuses, individual check results, and options.
- Implement syntax validation for missing parts, quoted/local rules, labels, and
  internationalized domains where supported.
- Implement dependency injection and `IEmailValidator` scaffolding.
- Add core unit tests and build verification.

Exit criteria: Core package builds; syntax tests pass; orchestrator can execute local
checks and return a complete result.

## Phase 2 — DNS and Domain Intelligence

- Implement domain normalization and DNS resolver abstraction.
- Implement A, AAAA, MX, TXT, and NS lookups using DnsClient.
- Implement null-MX and MX fallback classification.
- Implement SPF and DMARC parsing.
- Implement DNS caching and timeout/cancellation behavior.
- Add deterministic DNS service tests.

Exit criteria: DNS projects build; DNS, MX, SPF, and DMARC unit tests pass without live
internet dependencies.

## Phase 3 — Email Intelligence

- Implement disposable-domain dataset, exact/subdomain lookup, custom lists, version
  metadata, and license-checked optional update hooks.
- Implement free-provider detection.
- Implement role-based detection and custom prefixes.
- Implement typo suggestions.
- Add provider/dataset unit tests.

Exit criteria: Dataset behavior and custom overrides are verified.

## Phase 4 — SMTP Intelligence

- Implement MX host ordering and SMTP connection abstraction.
- Implement controlled EHLO/HELO, MAIL FROM, optional RCPT TO, and response mapping.
- Implement timeout, greylisting, temporary/permanent rejection, and connection policy.
- Keep SMTP disabled by default.
- Implement catch-all detection only as opt-in, bounded probing.
- Add fake/protocol unit tests and no live mailbox probing.

Exit criteria: No SMTP implementation can issue DATA or send content; safety and response
classification tests pass.

## Phase 5 — Risk Assessment

- Implement advisory risk score and configurable rule interfaces.
- Aggregate individual check evidence into the overall status.
- Test syntax, domain, disposable, MX, free-provider, role, SMTP, and catch-all cases.

Exit criteria: Every overall status is explainable and no inconclusive evidence is
converted into certainty.

## Phase 6 — Bulk and Advanced Features

- Implement bounded bulk concurrency and duplicate in-flight consolidation.
- Add cache controls and DNS/Smtp resource cleanup.
- Verify cancellation and transient-failure behavior.
- Complete public API XML documentation.

Exit criteria: Bulk tests pass for concurrency, cancellation, and throttling.

## Phase 7 — Testing and Quality

- Complete unit coverage for every module.
- Add integration tests behind explicit live-network opt-in.
- Add build, analyzer, package, and security checks.
- Run release-build and test suite.
- Review abusive-network and PII risks.

Exit criteria: Unit suite passes; integration tests are isolated; package and analyzer
checks pass.

## Phase 8 — NuGet Release Preparation

- Finalize package metadata, README, release notes, and source-link configuration.
- Add console and ASP.NET Core samples.
- Add GitHub Actions restore, build, test, package, package-validation, and gated publish
  workflows.
- Generate packages and symbol packages.
- Document NuGet publishing secrets and trigger requirements.

Exit criteria: Release artifacts can be generated locally and publishing requires an
explicit release trigger and configured secret.

## Immediate Next Action

Phases 0 through 5 are complete. Proceed with Phase 6 bulk/caching improvements,
Phase 7 quality and integration isolation, and Phase 8 NuGet packaging and release
preparation.
