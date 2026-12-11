# ADR-0014: Local development on Windows 11 with Docker Desktop (WSL 2); CI does the rest

- **Status:** Accepted
- **Date:** 2026-12-11
- **Supersedes:** [ADR-0013](0013-local-dev-environment-on-intel-mac-with-macos-13.md)

## Context
The main development machine changes from the MacBook Pro (Late 2013, macOS 13) to a Windows 11 Pro laptop: Intel Core i7-13700H (x86_64), 16 GB RAM. It already has the .NET 10 SDK, Docker Desktop on the WSL 2 backend, WSL 2 with Ubuntu, Git for Windows and VS Code.

Compared with ADR-0013:
- The .NET 10 SDK and Docker Desktop are officially supported on Windows 11, so no best-effort SDK and no Colima.
- Playwright ships Chromium, Firefox **and WebKit** for Windows, so WebKit e2e tests can run locally.
- The machine is still x64 while the Lambdas target ARM64. Native AOT cannot cross-compile from Windows to Linux, let alone to `linux-arm64`.
- Git for Windows defaults to `core.autocrlf=true`, which can create CRLF/LF differences against Linux CI (scripts, golden files, snapshot tests).

## Decision
- Develop **Windows-native**: the repo lives on the Windows filesystem (`C:\Users\Mike\Projects\Deutschtrainer`), and the Windows .NET SDK, Node.js LTS, AWS CLI v2, AWS CDK CLI and GitHub CLI are installed with winget/npm. VS Code is the editor.
- **Docker Desktop (WSL 2 backend)** provides the Linux engine for Testcontainers and DynamoDB Local. Docker Desktop must be running for `Category=Integration` tests.
- Lambdas are built for `linux-arm64` as **framework-dependent (JIT)** packages, which cross-publish from x64 without emulation.
- **Native AOT `linux-arm64`** builds run **only in GitHub Actions** (`ubuntu-24.04-arm`). No local AOT through QEMU emulation.
- Playwright e2e may run locally in Chromium and WebKit. Real Safari is still tested on the iPhone.
- The repo has a `.gitattributes` with `* text=auto eol=lf`, so the working tree uses LF on every OS.
- Commands in the docs are written to work in both PowerShell and Git Bash where possible. When they differ, both forms are given.
- GitHub Actions on Linux stays the reference environment. If a local result differs from CI, CI wins.
- The MacBook is retired as a development machine. It can still use the PWA in a browser.

## Consequences
- Fully supported toolchain, and integration tests run locally without workarounds.
- Docker Desktop's WSL 2 VM competes for 16 GB RAM. If memory gets tight, cap it in `%UserProfile%\.wslconfig` (for example `memory=6GB`).
- Windows paths and case-insensitive filesystem: code must use `Path.Combine` and exact casing for resource names, because Lambda runs on case-sensitive Linux. CI catches mistakes.
- Native AOT, if ever needed for cold starts (see ADR-0002), can only be tested in CI or on AWS. This is unchanged from ADR-0013.

## Alternatives
- **Develop inside WSL Ubuntu:** closest to CI, but every tool is installed twice, and the repo on `C:` is slow to reach from WSL (or it would have to move into the WSL filesystem).
- **Dev container on Docker Desktop:** reproducible, but heavier on 16 GB RAM and slower to iterate.
- **Local AOT via an arm64 container under QEMU:** possible, but takes several minutes per build. CI's native ARM runners are faster and free for public repos.
- **Keep the MacBook as a secondary machine:** rejected. Maintaining two setups (Colima plus Docker Desktop) is not worth it.
