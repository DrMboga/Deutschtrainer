# ADR-0003: DynamoDB single-table instead of RDS/Aurora

- **Status:** Accepted
- **Date:** 2026-12-09

## Context
Single user, simple access patterns (due queue, CRUD by user), near-zero budget.

## Decision
One DynamoDB table in on-demand mode, with a GSI for the due queue.

## Consequences
Free within the always-free limits; good practice in key design. Ad-hoc analytics are harder; export to S3 and query with Athena if ever needed.

## Alternatives
Aurora Serverless v2 or RDS (hourly cost, needs a VPC and possibly NAT); SQLite on EFS (awkward with Lambda).
