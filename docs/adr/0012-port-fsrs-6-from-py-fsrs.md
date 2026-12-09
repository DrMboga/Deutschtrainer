# ADR-0012: Port FSRS-6 from py-fsrs into Domain

- **Status:** Accepted
- **Date:** 2026-12-09

## Context
Every skill is scheduled with FSRS. The preferred option was a well-maintained .NET library, with a port as the fallback. A survey in December 2026 found three community NuGet packages:

| Package | Basis | Notes |
|---|---|---|
| `FsrsSharp` 5.1.3 | py-fsrs 5.1.3 (older model) | Part of a personal monorepo; ~900 downloads |
| `FSRS.Core` 1.0.7 | "py-fsrs", version not stated | 8 stars; depends on DI abstractions; ~10K downloads |
| `Fsrs.Sharp` 2.0.0 | FSRS-6, 21 weights; checked against py-fsrs 6.3.2 output | 1 star, 7 commits; no optimizer |

All three have a single maintainer and little use. The open-spaced-repetition organisation publishes no .NET implementation. The reference implementation, `py-fsrs`, is at v6.3.x and implements FSRS-6 with 21 parameters. The scheduler is small (a few hundred lines of pure math).

## Decision
Port the py-fsrs 6.x scheduler (FSRS-6, 21 default parameters) into `Deutschtrainer.Domain`, with no external dependency. Pin the source version in a comment. Check the port in two ways:
1. Port the py-fsrs unit tests (`tests/test_basic.py`) that cover the scheduler.
2. Generate golden vectors by running the pinned py-fsrs version on fixed review sequences. Commit them as JSON under `tests/`, and assert that the C# port reproduces the intervals, stability and difficulty values within a small tolerance.

The parameter optimizer is out of scope; the default parameters are used.

## Consequences
- No third-party dependency in Domain, the scheduler stays fully under test, and it counts toward the ≥ 90% coverage target.
- Upstream changes must be tracked by hand; the pinned version makes that explicit.
- The golden-vector script needs Python with py-fsrs only when the vectors are regenerated, not in normal CI.

## Alternatives
- **Use `Fsrs.Sharp`:** the closest match (FSRS-6), but it has a single maintainer and almost no users. Keep it as a cross-check rather than a dependency.
- **Use `FsrsSharp` or `FSRS.Core`:** both are based on an older or unspecified model version.
- **Bind the Rust `fsrs` crate:** it is authoritative, but needs native ARM64 Linux binaries in Lambda and FFI for a few hundred lines of math.
