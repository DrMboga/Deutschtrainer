# ADR-0008: Deterministic grammar checking from static tables

- **Status:** Accepted
- **Date:** 2026-12-09

## Context
Conjugations, articles and endings have exactly one correct answer, known in advance.

## Decision
Check answers against versioned static tables in code. The LLM only produces the sentence around the gap, and the judge verifies that the expected answer matches the tables.

## Consequences
Zero LLM cost per answer, no hallucinated corrections, fully unit-testable.

## Alternatives
LLM grading of every answer (cost, latency, occasional wrong verdicts).
