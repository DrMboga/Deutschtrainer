# ADR-0010: AWS CDK in C#

- **Status:** Accepted
- **Date:** 2026-12-09

## Context
Infrastructure must be reproducible; same language as the application.

## Decision
CDK v2 in C#, cdk-nag in CI, no resources created manually in the console (except throwaway experiments).

## Consequences
Typed infrastructure and unit-testable stacks. CloudFormation limits and drift still apply.

## Alternatives
SAM (less flexible for multi-stack setups), Terraform (another language and state to manage).
