# ADR-0005: S3 Vectors instead of OpenSearch Serverless for the Knowledge Base

- **Status:** Accepted
- **Date:** 2026-12-09

## Context
RAG over a small personal corpus (hundreds of texts at most).

## Decision
Bedrock Knowledge Base backed by S3 Vectors.

## Consequences
Pay-per-use, practically free at this scale. Fewer query features than OpenSearch, which is acceptable here.

## Alternatives
OpenSearch Serverless (high minimum monthly cost even when idle); Aurora pgvector (hourly cost).
