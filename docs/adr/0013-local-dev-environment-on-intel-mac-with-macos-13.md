# ADR-0013: Local development on an Intel Mac with macOS 13; CI does the rest

- **Status:** Superseded by [ADR-0014](0014-local-dev-environment-on-windows-11-with-docker-desktop.md)
- **Date:** 2026-12-09

## Context
The main development machine is a MacBook Pro (15-inch, Late 2013): a quad-core Intel i7 (x86_64), 16 GB RAM, running macOS 13 Ventura through OpenCore Legacy Patcher. It is stable, and the owner wants to keep it on Ventura rather than risk an upgrade to macOS 15.

Constraints that follow:
- The .NET 10 SDK officially supports macOS 15, 26 and 27 only. macOS 13 is not on the list, although the SDK is expected to run.
- Docker Desktop does not support macOS 13.
- Lambdas target ARM64, and the Mac is x64.
- Playwright ships no WebKit build for macOS 13.

## Decision
- Stay on macOS 13. Install the .NET 10 SDK anyway and treat local .NET as best effort.
- Run the Docker engine with **Colima** (Lima VM), not Docker Desktop. Testcontainers and DynamoDB Local run there.
- Build Lambdas for `linux-arm64` as framework-dependent (JIT) packages, which cross-publish from x64 without emulation.
- Anything this machine cannot do natively runs in **GitHub Actions**: Native AOT `linux-arm64` builds (on `ubuntu-24.04-arm` runners) and Playwright WebKit e2e tests. Local e2e uses Chromium, and Safari is tested on the real iPhone.
- GitHub Actions on Linux is the reference environment. If a local result differs from CI, CI wins.

## Consequences
- No OS upgrade risk on the main machine.
- A .NET SDK bug that only shows up on macOS 13 won't be fixed upstream. The fallback is to work in a Linux dev container on Colima, or to rely on CI.
- Native AOT, if ever needed for cold starts (see ADR-0002), can only be tested in CI or on AWS.

## Alternatives
- **Upgrade to macOS 15 via OCLP:** .NET would be officially supported, but there is a risk of graphics or Wi-Fi regressions on 2013 hardware.
- **Develop entirely in a Linux VM or dev container:** fully supported .NET, but slower file I/O and a heavier setup on 16 GB RAM.
- **GitHub Codespaces or a cloud IDE:** independent of the machine, but costs money beyond the free hours and needs a network connection.
