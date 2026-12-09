# ADR-0007: Pre-generate exercises nightly

- **Status:** Accepted
- **Date:** 2026-12-09

## Context
Review must feel instant, including from Telegram; LLM latency and cost should stay off the hot path.

## Decision
Step Functions generates and judges exercises for the next 24 h; reviews read them from DynamoDB. Template sentences are the fallback.

## Consequences
Fast reviews, batch discounts, and quality checks before I see a sentence. Exercises cannot react to answers within the same day, which is acceptable.

## Alternatives
On-demand generation (slow, no time to judge, higher cost).
