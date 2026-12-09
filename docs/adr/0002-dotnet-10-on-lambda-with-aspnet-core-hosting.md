# ADR-0002: .NET 10 on Lambda with ASP.NET Core hosting

- **Status:** Accepted
- **Date:** 2026-12-09

## Context
.NET is my primary stack. Lambda supports .NET 10 as a managed runtime.

## Decision
Use ASP.NET Core Minimal API through `Amazon.Lambda.AspNetCoreServer.Hosting` for the API. Use plain Lambda handlers for the bot and jobs. Run on ARM64.

## Consequences
The same code runs locally and in Lambda. The cold start is the main risk; mitigations are memory sizing, SnapStart and Native AOT.

## Alternatives
One Lambda per endpoint (more cold starts, more boilerplate); a container on ECS Fargate (always-on cost).
