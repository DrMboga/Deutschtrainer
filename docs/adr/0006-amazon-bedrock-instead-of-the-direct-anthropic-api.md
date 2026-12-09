# ADR-0006: Amazon Bedrock instead of the direct Anthropic API

- **Status:** Accepted
- **Date:** 2026-12-09

## Context
Both offer Claude Haiku. AIP-C01 is Bedrock-centric.

## Decision
Call Claude through Bedrock (Converse API, Batch Inference, Prompt Management, Guardrails, Knowledge Bases).

## Consequences
IAM-based auth (no API key to manage), billing on the AWS invoice, direct exam practice. Model availability depends on the region.

## Alternatives
The Anthropic API directly (simpler SDK, but no IAM and no Bedrock features to practise).
