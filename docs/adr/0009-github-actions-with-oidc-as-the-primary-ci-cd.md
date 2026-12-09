# ADR-0009: GitHub Actions with OIDC as the primary CI/CD

- **Status:** Accepted
- **Date:** 2026-12-09

## Context
Most companies use GitHub with GitHub Actions; the DVA exam also covers CodePipeline, CodeBuild and CodeDeploy.

## Decision
GitHub Actions with an OIDC role per environment for build, test and deploy. CodeDeploy handles Lambda canary deployments. CodePipeline is built once as a learning variant.

## Consequences
Industry-standard flow without long-lived keys, plus exposure to the AWS-native tools.

## Alternatives
CodePipeline only; GitHub Actions with access keys (rejected for security).
