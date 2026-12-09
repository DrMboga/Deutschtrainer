# ADR-0001: Serverless AWS instead of the home Ubuntu server

- **Status:** Accepted
- **Date:** 2026-12-09

## Context
The app was first planned for a home server reachable only on LAN Wi-Fi. A second goal is hands-on AWS practice for DVA and AIP-C01.

## Decision
Build on AWS serverless (Lambda, API Gateway, DynamoDB, S3, CloudFront).

## Consequences
Access from anywhere and real AWS experience. The app is now public, so proper auth (Cognito) is required. Costs stay near zero only if the cost traps are avoided.

## Alternatives
Home server with Docker (simpler, private, no cloud learning); EC2 or Lightsail (always-on cost, less serverless practice).
