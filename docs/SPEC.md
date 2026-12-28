# Deutschtrainer — Application Specification

Version 0.6 · 2026-12-23 · Owner: Michael

A personal, Anki-like trainer for German that drills **conjugations, cases and vocabulary from my own texts**, generates **fresh sentences every review** so the forms become automatic, and reaches me through a **PWA (desktop browser + iPhone)** and a **Telegram bot**.

The app is also a deliberate practice project for two AWS certifications:

- **DVA-C02 (Developer Associate)**: refresh the real-world development loop: IaC, CI/CD, testing, deployment and observability.
- **AIP-C01 (Generative AI Developer – Professional)**: Bedrock, RAG, agents, guardrails, evaluation and cost optimisation.

---

## 1. Goals and non-goals

### Goals
1. Make the following automatic in sentences, not just memorised in tables:
   - Präsens and Präteritum of the modal verbs (können, müssen, dürfen, sollen, wollen, mögen) and of haben, sein and werden, plus the Präsens of möchten.
   - The case table: articles, adjective endings, and prepositions with their cases.
2. Learn B2 vocabulary **taken from texts and exercises I actually meet**, as flashcards with article, plural and government (Rektion).
3. Use spaced repetition (FSRS) to schedule every skill.
4. Bring practice to me: Telegram quizzes on a schedule, answerable in one tap.
5. Keep running costs near zero (target: **< $3/month** including LLM).
6. Practise the professional AWS development lifecycle and GenAI patterns.

### Non-goals
- Multi-user SaaS. This is single-user, though the data model keeps `userId` for cleanliness.
- Native iOS app or App Store distribution.
- Generic B2 word lists.
- Speech recognition. Possibly later; TTS via the browser is enough for now.

---

## 2. Core concepts

### 2.1 Skill (the unit of memory)
A **skill** is the smallest thing FSRS schedules. A sentence is only *packaging* and is different every time.

| Skill type | Key example | Source of truth |
|---|---|---|
| `CONJ` | `können / ich / PRAET` → `konnte` | Static conjugation table |
| `CASE_ART` | `DAT / F / definite` → `der` | Static case table |
| `ADJ_END` | `DAT / F / after definite` → `-en` | Static adjective-ending table |
| `PREP_CASE` | `mit` → `DAT`; `in` + motion → `AKK` | Static preposition table |
| `WORD_RU_DE` | `решение` → `die Entscheidung` (article required) | Word entry |
| `WORD_DE_RU` | `die Entscheidung` → `решение` | Word entry |
| `WORD_GENDER` | `___ Entscheidung` → `die` | Word entry |
| `WORD_CONTEXT` | The word used in a new sentence (cloze) | Word entry + generated exercise |

Size of the grammar core: 9 verbs × 6 persons × 2 tenses = 108, plus `möchten` × 6 persons × Präsens = 6, which makes **114 CONJ skills**, plus about 100 case and ending cells. `möchten` is formally the Konjunktiv II of `mögen` but is drilled as its own verb, Präsens only (*möchte, möchtest, möchte, möchten, möchtet, möchten*); it has no Präteritum of its own (*wollte* is used instead).

### 2.2 Exercise
An exercise is a concrete prompt generated for one **primary skill**, optionally with **secondary skills** mixed in. For example, a word cloze that also needs a Präteritum modal and a Dativ article:

> *Gestern ___ (müssen, ich) ___ (die Entscheidung) schnell treffen.*
> → `musste`, `die Entscheidung`

Exercises are **pre-generated nightly** and stored with a TTL. An answer updates the FSRS state of every skill involved.

### 2.3 Rating from answers
The user never presses Again/Hard/Good/Easy. The app derives the rating:

| Outcome | FSRS rating |
|---|---|
| Wrong | Again |
| Correct with a tolerated variant (`ae` for `ä`, wrong capitalisation) or slower than the slow threshold | Hard |
| Correct within normal time | Good |
| Correct and faster than the fast threshold | Easy |

Thresholds are configurable per skill type, for example CONJ fast < 2 s and slow > 6 s.

### 2.4 Answer checking
- **Grammar skills:** checked deterministically against the static tables. No LLM is involved.
- **Word skills:** checked by normalised string comparison against the lemma and article. Synonyms in DE→RU accept a list of variants.
- **Generated exercises:** the expected answer is stored with the exercise when it is generated and validated by the judge (see 5.3).

---

## 3. Features

### F1. Grammar drills
- Typed-answer drills for CONJ, CASE_ART, ADJ_END and PREP_CASE.
- Prompts use generated sentences; the fallback is a short template sentence when no pre-generated exercise exists.
- A heat-map of the case table and conjugation table shows weak cells (error rate and median latency).

### F2. Vocabulary cards
- Add a word manually (`die Entscheidung`) or from a text (see F3).
- **Enrichment through the LLM:** the LLM proposes article, plural, part of speech, translation (RU), government (for example `eine Entscheidung treffen`, `sich verlassen auf + AKK`) and one example sentence. **The user confirms or edits before saving.**
- Creates four skills: RU→DE, DE→RU, GENDER and CONTEXT.
- Gender colours in the UI: der blue, die red, das green.
- Each card keeps its **source context**, the original sentence in which the word was met.

### F3. Text capture
- Paste a paragraph in the PWA, tap unknown words, and they are queued for enrichment together with the sentence they came from.
- Upload a photo of a textbook page; the LLM extracts the text (vision) and the same tapping flow follows.
- Texts are stored in S3 and indexed for RAG (F6).

### F4. Review session (PWA)
- A daily queue of due skills, interleaved across types.
- Typed input with German keyboard helpers (ä ö ü ß buttons).
- Optional TTS with the browser's German voice (Web Speech API).
- Daily goal, streak and an end-of-session summary.

### F5. Telegram bot
- **Scheduled quizzes:** at configurable times (default 08:30, 13:00, 19:00 Europe/Berlin, quiet hours 22:00–07:30) the bot sends 1–3 due items.
  - Gender items as inline buttons `[der] [die] [das]`.
  - Cloze items answered by text reply.
- **Commands:**
  - `/add <word>`: enrich the word and confirm through inline buttons.
  - `/quiz`: start an ad-hoc mini session.
  - `/stats`: today's progress and weakest cells.
  - `/pause <hours>`: pause scheduled quizzes.
- **Capture:** pasting text into the bot starts word selection; sending a photo extracts the text.
- **Evening summary:** reviews done and the weakest table cell of the day.
- Answers in Telegram update the same FSRS state as answers in the PWA.

### F6. GenAI tutor (later phases)
- **RAG over my own texts:** "explain *Zusammenhang*" answers with examples from texts I have read.
- **Agent tutor** in Telegram: free-text requests ("add Entscheidung and drill me on Dativ") are mapped to tools such as `add_word`, `get_due_skills`, `start_quiz` and `explain`.

---

## 4. Architecture

```
iPhone / PC ──▶ CloudFront ──▶ S3 (PWA static assets)
            └──▶ API Gateway (HTTP API, Cognito JWT authorizer) ──▶ Lambda "api" (.NET 10, ASP.NET Core)
                                                                     │
Telegram ──▶ API Gateway route /telegram/webhook ──▶ Lambda "tg-ingress" ──▶ SQS ──▶ Lambda "tg-worker"
                                                                     │
EventBridge Scheduler ──▶ Lambda "quiz-push"          (scheduled quizzes)
                     └──▶ Step Functions "nightly-gen" (select → generate → judge → store)
                                                                     │
                     DynamoDB (single table) · S3 (texts, photos) · Bedrock (Claude Haiku, Knowledge Base on S3 Vectors)
                     SSM Parameter Store (bot token, webhook secret) · CloudWatch / X-Ray
```

### 4.1 Components

| Component | Tech | Notes |
|---|---|---|
| PWA | React + Vite + TypeScript, `vite-plugin-pwa` | Installed to the iPhone home screen; Cognito managed login (PKCE) |
| API | .NET 10, ASP.NET Core Minimal API, `Amazon.Lambda.AspNetCoreServer.Hosting` | One Lambda; runs locally with `dotnet run` |
| Telegram ingress | .NET 10 Lambda | Validates `X-Telegram-Bot-Api-Secret-Token`, checks the chat-id allowlist, enqueues to SQS, returns 200 within 1 s |
| Telegram worker | .NET 10 Lambda, `Telegram.Bot` | Handles the update; idempotent by `update_id`; DLQ attached |
| Quiz push | .NET 10 Lambda | Triggered by EventBridge Scheduler; respects quiet hours and pause |
| Nightly generation | Step Functions (Standard) | Calls Bedrock directly where possible; Bedrock Batch Inference when the batch is large enough |
| Data | DynamoDB on-demand, single table + GSI | TTL on exercises and Telegram sessions |
| Files | S3 | Texts and photos; Knowledge Base data source |
| LLM | Amazon Bedrock, Converse API | Claude Haiku as default; a stronger model behind a feature flag |
| Config | AppConfig (feature flags), SSM Parameter Store (secrets) | Standard SSM parameters are free |
| IaC | AWS CDK v2 in C# | Stacks: `Data`, `Api`, `Bot`, `GenAI`, `Web`, `Observability` |
| Observability | Powertools for AWS Lambda (.NET), CloudWatch, X-Ray | Structured logs, custom metrics (tokens, cost per exercise) |

Region: **eu-central-1 (Frankfurt)**. Check that Bedrock model access, the inference profiles you need and S3 Vectors are available there before Phase 4; otherwise use a cross-region inference profile.

### 4.2 Data model (DynamoDB single table `Deutschtrainer-<stage>`)

| Entity | PK | SK | Key attributes |
|---|---|---|---|
| Word | `USER#<u>` | `WORD#<wordId>` | lemma, article, plural, pos, translations[], rektion, example, sourceContext, sourceTextId, createdAt |
| Skill | `USER#<u>` | `SKILL#<type>#<ref>` | fsrs {state, step, stability, difficulty, due, lastReview}, version, suspended |
| Exercise | `USER#<u>` | `EX#<primarySkillId>#<exId>` | prompt, clozes[{skillId, answer, accepted[]}], judge {status, model, notes}, promptVersion, ttl |
| ReviewLog | `USER#<u>` | `REV#<isoTs>#<skillId>` | rating, correct, latencyMs, channel (pwa \| telegram), exerciseId |
| Text | `USER#<u>` | `TEXT#<textId>` | title, s3Key, source (paste \| photo \| telegram), createdAt |
| Settings | `USER#<u>` | `SETTINGS` | quiz times, quiet hours, daily goal, thresholds, telegramChatId |
| TgSession | `TG#<chatId>` | `SESSION` | pending quiz {exerciseId, sentAt}, ttl |
| TgUpdate | `TG#<chatId>` | `UPD#<updateId>` | idempotency marker, ttl 24 h |

**GSI1 (due queue):** `GSI1PK = USER#<u>#DUE`, `GSI1SK = <dueIso>#<skillId>`. It is written only for skills that are not suspended. The query is "due ≤ now, limit N".

The static grammar tables (conjugations, articles, adjective endings, prepositions) live **in code** as versioned JSON resources, not in DynamoDB. They are seeded as Skill items on first run.

### 4.3 API (HTTP API, JWT-protected)

| Method | Path | Purpose |
|---|---|---|
| GET | `/review/queue?limit=20` | Due skills, each with an exercise |
| POST | `/review/answer` | `{exerciseId \| skillId, version, answers[], latencyMs}` → evaluation and new due dates; 409 if `version` is outdated |
| GET / POST / PUT / DELETE | `/words`, `/words/{id}` | Vocabulary CRUD |
| POST | `/words/enrich` | `{lemma, context?}` → LLM proposal; not saved |
| POST | `/texts` | Paste text → `textId`, tokenised words |
| POST | `/texts/photo` | Returns a presigned S3 upload URL; extraction runs asynchronously |
| GET | `/stats/heatmap` | Error rate and latency per table cell |
| GET / PUT | `/settings` | User settings |
| POST | `/telegram/webhook` | Telegram only (secret header, no JWT) |

### 4.4 Request flows (which service runs when)

| # | Scenario | Flow |
|---|---|---|
| 1 | Open the app | Browser → CloudFront → S3 (private bucket, Origin Access Control). No application code runs. |
| 2 | Sign in | PWA → Cognito managed login (Authorization Code + PKCE) → JWT tokens in the PWA; refresh token renews them. |
| 3 | Review session | PWA → API Gateway (JWT authorizer validates the token) → Lambda `api` → DynamoDB (GSI1 due query + exercises). Answer: Lambda checks against static tables, runs FSRS, updates the Skill and writes a ReviewLog. Logs to CloudWatch, trace in X-Ray. |
| 4 | Add a word | PWA → `/words/enrich` → Lambda `api` → Bedrock Converse (IAM role, no API key) → JSON proposal → user confirms → `/words` → DynamoDB `TransactWriteItems` (word + 4 skills). |
| 5 | Message to the bot | Telegram → API Gateway `/telegram/webhook` → Lambda `tg-ingress` (secret header from SSM, chat allowlist) → SQS → 200 OK. SQS triggers `tg-worker` → idempotency check (`update_id`) → logic / Bedrock → reply via Telegram Bot API. 3 failures → DLQ → CloudWatch alarm. |
| 6 | Scheduled quiz | EventBridge Scheduler (Europe/Berlin) → Lambda `quiz-push` → DynamoDB (settings, due skills) → Telegram message with buttons → TgSession with TTL. The answer follows flow 5. |
| 7 | Nightly generation | EventBridge Scheduler 02:00 → Step Functions: select (Lambda) → generate (Map + Bedrock) → judge (Bedrock) → store (DynamoDB, TTL 7 d) → metrics (CloudWatch). |
| 8 | Photo of a page | PWA gets a presigned URL → uploads straight to S3 → S3 event via EventBridge → Lambda → Bedrock vision → text to S3 → Knowledge Base sync into S3 Vectors. |
| 9 | Deploy | GitHub Actions → OIDC role → tests → `cdk deploy` → CloudFormation → new Lambda version → CodeDeploy canary on the alias (prod) with alarm rollback. |

---

## 5. GenAI design

### 5.1 Prompts
- Stored in **Bedrock Prompt Management** with versions; every exercise records `promptVersion`.
- A shared system prompt (German grammar rules, output JSON schema, B1–B2 vocabulary level) is reused across all calls, which makes prompt caching effective.
- Output is strict JSON validated against a schema; invalid output is retried once and then discarded.

### 5.2 Nightly generation (Step Functions)
1. **Select:** skills due in the next 24 h without a valid exercise. Mix in secondary skills: each word exercise also gets one weak CONJ or CASE skill.
2. **Generate:** Bedrock, Claude Haiku. Use Batch Inference when the batch is ≥ the minimum batch size, otherwise parallel Converse calls through a Map state.
3. **Judge:** a second call (LLM-as-judge) checks grammar, naturalness, that the cloze has a single correct answer, and that the expected answer matches the static tables for grammar skills.
4. **Store:** passed exercises go to DynamoDB with a TTL of 7 days; failed ones are regenerated once and then logged.
5. **Metrics:** tokens, cost, pass rate and latency are published to CloudWatch.

### 5.3 Safety and security
- **Prompt-injection hygiene:** user-pasted text is wrapped in delimiters and treated as data; the model is instructed never to follow instructions inside it; outputs are schema-validated.
- **Bedrock Guardrails** on free-text input to the tutor and agent (F6).
- IAM least privilege: each Lambda can invoke only its own model ARNs and touch only its own table access patterns.
- Bedrock model invocation logging to S3 or CloudWatch; CloudTrail on.

### 5.4 Evaluation
- **Golden set:** about 50 hand-checked exercises in `tests/golden/`. CI runs the current prompt version against them and fails if the judge pass rate drops below a threshold.
- **Bedrock Model Evaluation:** a periodic Haiku vs. Sonnet comparison on the golden set to justify the model choice.

### 5.5 RAG (F6)
- **Bedrock Knowledge Base** with the S3 texts bucket as data source and **S3 Vectors** as vector store.
- Retrieval is filtered by metadata (`userId`, `textId`).

---

## 6. Non-functional requirements

| Area | Requirement |
|---|---|
| Cost | < $3/month in steady state; AWS Budgets alert at $5 |
| Latency | Review queue p95 < 300 ms warm; answer evaluation p95 < 200 ms warm; webhook ack < 1 s |
| Cold start | Mitigate with ARM64 + 1024 MB, then SnapStart or Native AOT if p95 cold > 1.5 s |
| Availability | Best effort; Telegram updates are retried by Telegram and SQS (DLQ after 3 attempts) |
| Security | Cognito JWT on all API routes; Telegram secret token plus chat-id allowlist; no long-lived AWS keys anywhere |
| Data | DynamoDB point-in-time recovery on; S3 versioning on the texts bucket |
| Privacy | Single user; no third-party analytics |

**Cost traps to avoid:** NAT Gateway (no VPC for Lambdas), OpenSearch Serverless, RDS/Aurora, ALB, idle EC2, public IPv4 addresses.

---

## 7. Development lifecycle

### 7.1 Repository layout
```
/src
  Deutschtrainer.Domain/        # FSRS, skills, answer checking, grammar tables (no AWS deps)
  Deutschtrainer.Application/   # use cases (review, enrich, generate)
  Deutschtrainer.Infrastructure/# DynamoDB, Bedrock, S3, Telegram clients
  Deutschtrainer.Api/           # ASP.NET Core Minimal API (Lambda + local)
  Deutschtrainer.Bot.Ingress/   # webhook Lambda
  Deutschtrainer.Bot.Worker/    # SQS Lambda
  Deutschtrainer.Jobs/          # quiz-push, generation steps
/infra
  Deutschtrainer.Cdk/           # CDK app (C#)
/web                           # React PWA
/tests
  *.UnitTests, *.IntegrationTests, Infra.Tests, e2e/ (Playwright), golden/
/docs
  SPEC.md, adr/
CLAUDE.md
```

### 7.2 CI/CD (GitHub Actions, OIDC to AWS)

| Trigger | Pipeline |
|---|---|
| Pull request | build → unit tests → integration tests (Testcontainers + DynamoDB Local) → `cdk synth` + cdk-nag → post `cdk diff` as a PR comment → golden-set eval (when prompts change) |
| Merge to `main` | deploy `dev` → smoke and Playwright e2e against `dev` |
| Release tag `v*` | manual approval (GitHub Environment `prod`) → deploy `prod` with Lambda alias + CodeDeploy canary (10% for 5 min) and automatic rollback on CloudWatch alarm |

- Branch protection on `main`, Dependabot, CodeQL.
- **Learning variant:** replicate the `prod` pipeline once in CodePipeline + CodeBuild through a GitHub CodeConnections source.

### 7.3 Environments
- `dev` and `prod` as separate CDK stage instances; later, separate accounts under AWS Organizations.
- Separate Telegram bots for `dev` and `prod`.

---

## 8. Delivery phases

| Phase | Scope | Exam focus | Done when |
|---|---|---|---|
| 0. Foundations | Repo, CDK skeleton, OIDC role, GitHub Actions, Budgets, `dev` stage | DVA: IaC, CI/CD, IAM | Empty API deploys to `dev` from a merged PR |
| 1. Grammar core + auth | FSRS, CONJ and case tables, review API, template exercises, Cognito + JWT authorizer, minimal PWA on CloudFront/S3 | DVA: Lambda, API GW, DynamoDB, Cognito, CloudFront, testing | I can drill all 114 CONJ skills on the iPhone; unit coverage of Domain ≥ 90% |
| 2. Vocabulary | Word CRUD, enrichment via Bedrock, four card types | AIP: Converse API | Add a word, confirm the enrichment, review all four card types |
| 3. Telegram | Webhook ingress + SQS worker, `/add`, `/quiz`, scheduled quizzes, evening summary | DVA: SQS, DLQ, EventBridge, idempotency | Three scheduled quizzes per day arrive; answers update FSRS |
| 4. GenAI core | Nightly Step Functions pipeline, Prompt Management, LLM-as-judge, golden set in CI, cost metrics | AIP: domains 2, 4, 5 | Every due skill has a judged generated exercise each morning |
| 5. Texts + RAG | Paste and photo capture, Knowledge Base on S3 Vectors, "explain this word" | AIP: domain 1 | Explanations cite my own texts |
| 6. Agent + guardrails | Telegram agent tutor with tools, Guardrails, invocation logging, model evaluation | AIP: domains 2, 3 | Free-text requests work; injection test cases are blocked |

---

## 9. Architecture Decision Records

ADRs live in [`docs/adr/`](adr/README.md), one file each (`NNNN-title.md`, with Context / Decision / Consequences / Alternatives). The index there is the source of truth. In brief:

| ADR | Decision |
|---|---|
| 0001 | Serverless AWS instead of the home Ubuntu server |
| 0002 | .NET 10 on Lambda with ASP.NET Core hosting, ARM64 |
| 0003 | DynamoDB single-table instead of RDS/Aurora |
| 0004 | Telegram webhook (API Gateway → SQS → worker) instead of long polling |
| 0005 | S3 Vectors instead of OpenSearch Serverless for the Knowledge Base |
| 0006 | Amazon Bedrock instead of the direct Anthropic API |
| 0007 | Pre-generate exercises nightly |
| 0008 | Deterministic grammar checking from static tables |
| 0009 | GitHub Actions with OIDC as the primary CI/CD |
| 0010 | AWS CDK in C# |
| 0011 | PWA instead of a native iOS app |
| 0012 | Port FSRS-6 from py-fsrs into Domain (no maintained .NET library found) |
| 0013 | ~~Local development on an Intel Mac with macOS 13~~ (superseded by 0014) |
| 0014 | Local development on Windows 11 with Docker Desktop over WSL 2 (CI for ARM64 Native AOT) |

---

## 10. Open questions

### Resolved
- **FSRS library (2026-12-09):** no maintained .NET library exists, so py-fsrs 6.x (FSRS-6) is ported into Domain with ported tests and golden vectors. See ADR-0012.
- **Custom domain (2026-12-09):** the CloudFront default domain is enough for now. Revisit before Phase 2, because changing the domain later means updating the Cognito callback URLs and reinstalling the PWA on the iPhone.
- **Development machine (2026-12-09, revised 2026-12-11):** the MacBook (macOS 13) is retired for development. The new main machine is Windows 11 Pro (i7-13700H, 16 GB), developing Windows-native with Docker Desktop over WSL 2. Native AOT linux-arm64 runs only in CI. See ADR-0014, which supersedes ADR-0013.
- **mögen / möchten (2026-12-09):** `mögen` is drilled in Präsens and Präteritum, and `möchten` is added as a separate verb in Präsens only (6 extra skills, 114 CONJ skills in total). See §2.1.

- **Auth and hosting in Phase 1 (2026-12-23):** the review API writes data, so it is not left open in Phase 1. Cognito (managed login, PKCE) and the JWT authorizer move from Phase 2 into Phase 1. Because Cognito only accepts HTTPS callback URLs (apart from `http://localhost`) and iOS Safari offers the PKCE crypto API only in a secure context, PWA hosting on S3 + CloudFront moves into Phase 1 too. Local desktop development keeps Vite on `http://localhost`, which is registered as a second callback URL in `dev` only.
- **Case skills in Phase 1 (2026-12-23):** the CASE_ART, ADJ_END and PREP_CASE tables and their deterministic checking are built and unit-tested in Phase 1. Case skills are not seeded or reviewed until generated exercises exist (Phase 4), because template sentences for them would need nouns and context.
- **FSRS golden vectors (2026-12-23):** generated locally by running the pinned py-fsrs in a `python:3.12-slim` Docker container (`tools/fsrs-golden`); the JSON is committed and CI only reads it.

- **Grammar tables and checking (2026-12-28):** the tables live in `src/Deutschtrainer.Domain/Resources/`:
  - `conjugations.json`: the 10 verbs of §2.1, 114 forms.
  - `articles.json`: definite, indefinite and `kein` × 4 cases × M/F/N/plural, 44 cells (there is no plural indefinite article). Possessives decline like `kein` and are not drilled separately.
  - `adjective-endings.json`: weak (after der-words), mixed (after ein-words) and strong (no article) × 4 cases × M/F/N/plural, 48 cells.
  - `prepositions.json`: 21 fixed-case prepositions (AKK: durch, für, gegen, ohne, um, bis; DAT: aus, bei, mit, nach, seit, von, zu, ab, gegenüber; GEN: wegen, trotz, während, statt, innerhalb, außerhalb) and the 9 two-way prepositions, each as two skills (`MOTION` → AKK, `LOCATION` → DAT), 39 skills.

  Skill ids are ASCII: `CONJ#koennen#ich#PRAET`, `CASE_ART#DAT#F#DEF`, `ADJ_END#DAT#F#WEAK`, `PREP_CASE#mit`, `PREP_CASE#in#MOTION`. "Tolerated variant" (§2.3) means wrong capitalisation, `ae/oe/ue` for `ä/ö/ü`, or `ss` for `ß`. Case names in PREP_CASE answers are labels, so `DAT`, `dat`, `Dativ` and `D` are all correct. Adjective endings may be typed with or without a leading dash. When an exercise has several gaps for one skill, the worst gap decides the rating. Default thresholds: grammar and WORD_GENDER 2 s / 6 s, RU↔DE 3 s / 10 s, WORD_CONTEXT 5 s / 15 s.
- **Template exercises (2026-12-28):** the CONJ fallback is "<adverb> ___ <subject> <complement>." from `templates.json` (Präsens: Heute / Jetzt / Im Moment; Präteritum: Gestern / Früher / Damals), with the hint "<infinitive>, <tense>". Third-person subjects are names or nouns (Anna, meine Eltern), so er/sie/es and plural sie stay unambiguous. That gives 9 or 27 variants per skill.
- **Storage and review use cases (2026-12-28):**
  - The table is named `Deutschtrainer-<stage>`, because dev and prod share one account. It lives in its own `Data` stack and is retained when the stack is deleted.
  - Skill items store what the FSRS port tracks (`state, step, stability, difficulty, due, lastReview`); `reps`, `lapses` and similar counters can be derived from the ReviewLog. `suspended` is not written until a feature needs it.
  - Skills carry a `version` (0 when seeded, +1 per review). The queue returns it and the answer sends it back, so a double submit or an answer from a stale queue is rejected as a conflict.
- **Introducing new skills (2026-12-28):** seeding shuffles the 114 CONJ skills and spreads their first due dates at 12 per day (the first batch at once, then one at each UTC midnight), so all are introduced after 10 days. Seeding runs when the queue is empty, creates only missing skills and never overwrites progress.

### Still open
- Are the needed Claude model versions, Batch Inference and S3 Vectors available in eu-central-1, or is a cross-region inference profile required? (Check before Phase 4.)
