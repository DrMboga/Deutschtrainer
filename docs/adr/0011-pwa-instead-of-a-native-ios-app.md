# ADR-0011: PWA instead of a native iOS app

- **Status:** Accepted
- **Date:** 2026-12-09

## Context
Anki's iOS app is paid; I want Mac and iPhone access without the App Store.

## Decision
A React PWA, installable to the home screen. Telegram covers push-style interaction.

## Consequences
One codebase and free distribution. Web Push on iOS is limited, which Telegram makes irrelevant.

## Alternatives
A native SwiftUI app (App Store, more work); a Telegram-only interface (poor for long sessions and statistics).
