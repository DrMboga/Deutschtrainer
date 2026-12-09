# ADR-0004: Telegram webhook (API Gateway → SQS) instead of long polling

- **Status:** Accepted
- **Date:** 2026-12-09

## Context
Long polling needs an always-on process. On Lambda, a webhook is the natural fit. Telegram expects a fast 200 and retries otherwise.

## Decision
The webhook Lambda validates the secret token and allowlist, puts the update on SQS and returns immediately. A worker Lambda processes it, deduplicating by `update_id`, with a DLQ.

## Consequences
No idle compute; LLM calls never block the webhook; this is classic DVA material (SQS, DLQ, idempotency). The endpoint is public, so it must be protected by the secret token and allowlist.

## Alternatives
Long polling on a small EC2 instance or the home server (always-on); a synchronous webhook (risks timeouts and duplicate processing).
