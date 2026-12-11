# Deutschtrainer

**Drill German grammar and vocabulary until they are automatic.**

Deutschtrainer is my personal spaced-repetition trainer for German. It drills conjugations, the case table, and vocabulary that I collect from texts I actually read. Each review uses a freshly generated sentence, so I practise the form rather than memorising one card. I use it from my iPhone and desktop browser as a PWA, and through a Telegram bot that sends short quizzes during the day.


> Status: 🚧 early development (Phase 0, Foundations). See [Roadmap](#roadmap).

## Features

- **Grammar drills.** Präsens and Präteritum of the modal verbs and of haben, sein and werden, plus möchten; articles, adjective endings and prepositions with their cases. Answers are typed, and speed counts.
- **Vocabulary from my own texts.** Words are added with their article, plural, government and the sentence I met them in. Four card types per word: RU→DE, DE→RU, gender, and in context.
- **Fresh sentences every review.** Claude on Amazon Bedrock generates a new exercise for each skill overnight, and a second model checks the grammar before I see it.
- **Spaced repetition with FSRS.** Every conjugation form, case cell and word is scheduled separately. The rating comes from correctness and response time; I never press "Good" or "Again".
- **Telegram bot.** Scheduled micro-quizzes with one-tap answers, `/add` for new words, a daily summary.
- **Text capture.** Paste a paragraph or photograph a textbook page, then tap the unknown words.

## Architecture

```mermaid
flowchart TB
  subgraph Clients
    PWA[PWA · iPhone / desktop]
    TG[Telegram]
  end
  PWA --> CF[CloudFront + S3]
  PWA --> COG[Cognito]
  PWA --> APIGW[API Gateway]
  TG --> APIGW
  APIGW --> API[Lambda · API .NET 10]
  APIGW --> ING[Lambda · bot ingress]
  ING --> SQS[SQS] --> WRK[Lambda · bot worker]
  SCH[EventBridge Scheduler] --> PUSH[Lambda · quiz push]
  SCH --> SFN[Step Functions · nightly generation]
  API --> DDB[(DynamoDB)]
  WRK --> DDB
  PUSH --> DDB
  SFN --> DDB
  API --> BR[Bedrock · Claude]
  WRK --> BR
  SFN --> BR
  API --> S3[(S3 · texts)]
```

Everything is serverless and event-driven: nothing runs while I'm not practising. The full design, request flows and decision records are in [`docs/SPEC.md`](docs/SPEC.md).

## Tech stack

| Area | Technology |
|---|---|
| Backend | .NET 10, ASP.NET Core Minimal API on AWS Lambda (ARM64) |
| Data | DynamoDB (single-table), S3 |
| GenAI | Amazon Bedrock: Claude, Prompt Management, Knowledge Bases (S3 Vectors), Guardrails |
| Async | SQS, EventBridge Scheduler, Step Functions |
| Auth | Amazon Cognito |
| Frontend | React, Vite, TypeScript, PWA |
| Bot | Telegram Bot API (webhook) |
| Infrastructure | AWS CDK (C#) |
| CI/CD | GitHub Actions with OIDC, CodeDeploy canary releases |
| Observability | Powertools for AWS Lambda, CloudWatch, X-Ray |

## Repository layout

```
src/        .NET solution: Domain, Application, Infrastructure, Api, Bot, Jobs
infra/      AWS CDK app (C#)
web/        React PWA
tests/      unit, integration, infrastructure, e2e, golden-set evaluation
docs/       SPEC.md, architecture decision records (adr/)
```

## Getting started

### Prerequisites
- .NET 10 SDK
- Node.js 22+ (current LTS is fine)
- Docker Desktop with the WSL 2 backend, running (integration tests use Testcontainers and DynamoDB Local)
- AWS CLI v2 and AWS CDK v2 (`npm i -g aws-cdk`)
- GitHub CLI (`gh`)
- Reference dev machine: Windows 11, developing Windows-native (see ADR-0014). On Windows: `winget install OpenJS.NodeJS.LTS Amazon.AWSCLI GitHub.cli`

### Run locally
```bash
dotnet build
dotnet test
dotnet run --project src/Deutschtrainer.Api      # API against DynamoDB Local

cd web && npm ci && npm run dev                 # PWA
```

### Deploy
Deployments go through GitHub Actions: a merge to `main` deploys `dev`, and a release tag deploys `prod` after manual approval. For a first-time setup of an AWS account (CDK bootstrap, OIDC role, budget alert), see `infra/README.md` (coming in Phase 0).

## Roadmap

- [ ] **0. Foundations:** solution skeleton, CDK, CI/CD with OIDC, budget alert
- [ ] **1. Grammar core:** FSRS, conjugation and case tables, review API, minimal PWA
- [ ] **2. Vocabulary + auth:** Cognito, CloudFront, word cards, enrichment via Bedrock
- [ ] **3. Telegram:** webhook → SQS → worker, scheduled quizzes
- [ ] **4. GenAI core:** nightly generation with Step Functions, LLM-as-judge, evaluation in CI
- [ ] **5. Texts + RAG:** text and photo capture, Knowledge Base
- [ ] **6. Agent + guardrails:** tutor agent in Telegram, Guardrails

## Cost

The app is designed to stay within AWS always-free limits wherever possible (Lambda, DynamoDB, CloudFront). The target is under $3/month including LLM calls. There is deliberately no NAT Gateway, RDS or OpenSearch.

## License

MIT
