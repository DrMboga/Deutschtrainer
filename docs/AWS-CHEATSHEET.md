# AWS Cheatsheet — learning by building Deutschtrainer

A living notebook. Each phase of Deutschtrainer adds a section covering:

- **What we build**, in plain words
- **Steps in AWS**: what runs, who runs it (you, CDK or CI), and the commands
- **Services touched**, each with a short theory card from a developer's point of view
- **Exam angle**: what the AWS Certified Developer – Associate (DVA) exam likes to ask about it
- **Gotchas and cost**: what bit us or could have

Status marks: ⬜ planned · 🟡 in progress · ✅ done (verified in AWS)

Region throughout: **eu-central-1 (Frankfurt)**.

---

## 0. The big picture

```
                 ┌──────────── GitHub ────────────┐
                 │ PR → build, test, cdk synth/diff│
                 │ main → cdk deploy (dev)         │
                 └──────────────┬─────────────────┘
                                │ OIDC → STS → temporary credentials
                                ▼
                         CloudFormation  (CDK synthesises templates; CFN creates the resources)
                                │
   iPhone ─▶ CloudFront ─▶ S3 (PWA)                       [Phase 2]
          └▶ API Gateway (HTTP API) ─▶ Lambda "api" ─▶ DynamoDB      [Phase 0 → 1]
   Telegram ─▶ API Gateway ─▶ Lambda ingress ─▶ SQS ─▶ Lambda worker [Phase 3]
   EventBridge Scheduler ─▶ Lambda / Step Functions ─▶ Bedrock       [Phase 3–4]
```

**Mental model.** You never click resources into existence. You describe them in C# (CDK). CDK turns that into a CloudFormation template, and CloudFormation is the engine that actually creates, updates and deletes the resources. GitHub Actions is only the robot that runs `cdk deploy` for you, using short-lived credentials it gets through OIDC.

---

## Phase 0 prerequisites — account and access ✅

Verified 2026-12-13: `aws sts get-caller-identity` returns the `AWSReservedSSO_AdministratorAccess_…/mike` role; `gh` is logged in with `repo` + `workflow` scopes. Old IAM user `mike-cli` deleted the same day; the account has no IAM users left.

Step-by-step instructions: [SETUP-AWS.md](SETUP-AWS.md).

#### Root user
- The identity created at sign-up. It has unrestricted power and **can't be limited by IAM policies**.
- Best practice: MFA on, **no access keys**, used only for root-only tasks (billing access settings, closing the account, changing the support plan).

#### IAM Identity Center (formerly AWS SSO)
- The recommended way for **humans** to access AWS. Users sign in at an access portal and receive **temporary** credentials for a role in an account.
- **Permission set** = a template of policies (e.g. `AdministratorAccess`). Assigning it to a user for an account creates an IAM role in that account named `AWSReservedSSO_<set>_<hash>`.
- Requires **AWS Organizations**, which groups accounts under one management account, with consolidated billing and Service Control Policies (SCPs). Later this is how we'll split dev and prod accounts.
- CLI: `aws configure sso` stores the session in `~/.aws/config`; `aws sso login` refreshes the token.
- **Two separate sign-in systems.** Identity Center users **don't exist in IAM**: they sign in at the **access portal** (`https://d-xxxx.awsapps.com/start`), pick account + role, and land in the console as `AWSReservedSSO_<set>_…/<user>`. The classic sign-in page (`console.aws.amazon.com`) is only for root and IAM users.

#### Credentials: humans vs machines vs CI
| Who | How they get AWS credentials | Long-lived secret? |
|---|---|---|
| You (console/CLI) | Identity Center → role session | no |
| Lambda function | execution role, injected by the runtime | no |
| GitHub Actions | OIDC → `AssumeRoleWithWebIdentity` | no |
| ~~IAM user with access keys~~ | `aws configure` with key/secret | **yes, avoid** |

**Auditing old credentials**
- IAM → user → *Security credentials* shows **Access key last used** (date, service, region).
- IAM → **Credential report** is a CSV of every user's password, MFA and key status and their last use. It's a quick account security check.
- Retire a key in this order: rotate or replace it → **deactivate** (reversible) → watch → **delete**.
- Root's keys and MFA live under *account menu → Security credentials*, not in the IAM Users list.
- Key not needed? Skip "watch": deactivate it now. Deactivation is instant and doesn't depend on the client machine.

#### AI agents and your credentials
- A coding agent (Claude Code, Copilot, …) runs as **you**. It can read `~/.aws/credentials` and call AWS with every permission you have. In this project, that's how a forgotten IAM key showed up in CloudTrail.
- So: prefer **short-lived SSO sessions** over static keys. For automation, give the agent or CI its own **narrowly scoped role**. Watch CloudTrail's `userAgent` field to tell tools apart.

#### CloudTrail (who did what, when, from where)
- Records **management events** (API calls such as `CreateUser` or `RunInstances`) for every account. **Event history** keeps 90 days for free, per region.
- Global services (IAM, STS global endpoint, CloudFront) log to **us-east-1**. Look there for IAM activity.
- Fields to read: `eventName`, `userIdentity` (access key ID, role), `sourceIPAddress`, `userAgent`, `errorCode` (many `AccessDenied` errors = someone probing).
- Longer retention or data events (e.g. S3 object reads) need a **trail** writing to S3, which costs money. On the exam: a trail can be multi-region and organisation-wide; enable log file integrity validation.
- Reading a `userAgent`, e.g. `aws-cli/2.34.47 … os/macos#22.6.0 md/arch#x86_64 … md/prompt#off md/command#iam.list-users`:
  - which tool and version: AWS CLI v2
  - which OS: macOS 13, since Darwin 22 = macOS 13
  - which CPU: Intel (`x86_64`)
  - run non-interactively (`md/prompt#off`)
  - the exact command (`aws iam list-users`)
  
  SDKs show up as `aws-sdk-dotnet-…`, `Boto3/…` and so on; the console as `AWS Internal` or a browser string.
- A typical leaked-key pattern: `GetCallerIdentity` / `GetUser` / `ListUsers` probes → `CreateUser`/`CreateAccessKey` to stay in → `RunInstances` in unusual regions (crypto mining).

**Credential provider chain** (the order the SDK and CLI look for credentials): CLI flags / env vars (`AWS_ACCESS_KEY_ID`, `AWS_PROFILE`) → shared config and credentials files (profiles, including SSO) → container credentials → EC2/Lambda instance role. A favourite exam topic.

---

## Phase 0 — Foundations 🟡

### What we build
1. A .NET solution with an ASP.NET Core Minimal API that has one endpoint, `GET /health`.
2. A CDK app that deploys this API as **Lambda + API Gateway HTTP API** to a `dev` stage.
3. A **bootstrap stack** with a GitHub OIDC provider and an IAM role GitHub can assume.
4. GitHub Actions workflows: PR checks, and a deploy to `dev` on merge.
5. An **AWS Budgets** alert at $5/month.

**Done when:** merging a PR makes `curl https://<api-id>.execute-api.eu-central-1.amazonaws.com/health` return `200 OK`.

### Steps in AWS (in order)

| # | Step | Who runs it | Creates |
|---|---|---|---|
| 1 | Secure root, enable Identity Center, configure the CLI ([SETUP-AWS.md](SETUP-AWS.md)) | you, once | Organization, SSO user, `deutschtrainer-admin` profile |
| 2 | `cdk bootstrap aws://<ACCOUNT_ID>/eu-central-1` ✅ 2026-12-13 | you, once per account+region | the `CDKToolkit` stack: S3 asset bucket, ECR repo, 5 `cdk-hnb659fds-*` IAM roles, SSM version parameter |
| 3 | `cdk deploy Deutschtrainer-Bootstrap -c alertEmail=<email>` ✅ 2026-12-13 | you, once (and whenever it changes) | IAM OIDC provider for GitHub, roles `deutschtrainer-github-deploy-dev` (sub `environment:dev`) and `deutschtrainer-github-pr-diff` (sub `pull_request`, lookup role only), and the $5 budget |
| 4 | Role ARNs into GitHub **secrets** (`AWS_DEPLOY_ROLE_ARN` on environment `dev`, `AWS_PR_ROLE_ARN` on the repo); environment `dev` deployable from `main` only; branch protection on `main` ✅ 2026-12-13 | Claude via `gh` | — |
| 5 | Merge a PR | GitHub Actions | `Deutschtrainer-dev-Api` stack: Lambda, HTTP API, log group, IAM execution role |
| 6 | ✅ Budget alert (part of step 3: account-level, so it lives in the hand-deployed bootstrap stack and the email never goes to GitHub) | you, with step 3 | `AWS::Budgets::Budget` + email subscriber |

Why steps 2–3 run by hand: it's a **chicken-and-egg** problem. GitHub can't deploy the role that allows GitHub to deploy. Every real company has this "bootstrap" or "landing zone" step that a human runs with admin rights once. After that, humans only deploy through the pipeline.

Useful verification commands:
```bash
aws sts get-caller-identity                          # who am I right now?
aws cloudformation list-stacks --stack-status-filter CREATE_COMPLETE UPDATE_COMPLETE
aws cloudformation describe-stacks --stack-name CDKToolkit --query "Stacks[0].Outputs"
aws iam list-open-id-connect-providers
aws lambda list-functions --query "Functions[].{n:FunctionName,arch:Architectures[0],rt:Runtime}"
aws logs tail /aws/lambda/<function-name> --follow  # live logs
aws budgets describe-budgets --account-id <ACCOUNT_ID>
```

### Phase 0 from scratch: everything that exists and how it fits together

This section assumes no prior knowledge. It lists **every** thing Phase 0 created, in AWS and on GitHub, and then walks through what happens step by step when a PR is opened and when it is merged. `<acct>` stands for the 12-digit AWS account ID. It is deliberately not written in this public repo.

#### Basic vocabulary (read this first)

| Term | Plain meaning | Example from this project |
|---|---|---|
| **AWS account** | Your own isolated "tenant" in AWS, with its own resources and its own bill. Identified by a 12-digit number. | `<acct>` |
| **Region** | A geographic location with its own copy of most services. Most resources live in exactly one region. | `eu-central-1` (Frankfurt). IAM and Budgets are *global* (not tied to a region). |
| **Resource** | Anything you create: a role, a bucket, a Lambda function, a budget. | `deutschtrainer-github-deploy-dev` |
| **ARN** (Amazon Resource Name) | The globally unique **address** of a resource. Like a full postal address, it says which service, which region, which account and which thing. It is an identifier, *not* a password: knowing an ARN gives you no access. | see the anatomy below |
| **IAM** (Identity and Access Management) | The service that decides **who** may do **what** on **which** resource. | — |
| **IAM role** | An identity with permissions but **no password and no keys**. Someone or something *assumes* (temporarily becomes) the role and gets short-lived credentials. Think of a hotel key card handed out at the desk for one stay. | `deutschtrainer-github-deploy-dev` |
| **Policy** | A JSON document listing *allowed* or *denied* actions on resources. | "may call `sts:AssumeRole` on these 4 roles" |
| **Trust policy** | The policy attached to a role that answers: **who is allowed to assume me?** | "GitHub Actions, but only for this repo in environment `dev`" |
| **Permission policy** | The policy that answers: **what may I do once assumed?** | "may assume the CDK bootstrap roles" |
| **STS** (Security Token Service) | The AWS service that hands out temporary credentials when a role is assumed. | `AssumeRoleWithWebIdentity` |
| **Temporary credentials** | Access key + secret + session token that **expire** (here after 1 hour). Nothing to leak long-term. | what GitHub Actions gets |
| **OIDC** (OpenID Connect) | A standard for one system (GitHub) to issue a signed "ID card" (a **JWT** token) that another system (AWS) can verify. | GitHub's token for each workflow job |
| **JWT** | A signed JSON document: `header.payload.signature`. AWS checks the signature, then reads the *claims* (fields) in the payload. | claims `aud` and `sub` |
| **CloudFormation (CFN)** | The AWS engine that creates, updates and deletes resources from a **template** (a JSON/YAML description). | — |
| **Stack** | One deployed template. CFN tracks every resource in it and can roll it back or delete it as a unit. | `CDKToolkit`, `Deutschtrainer-Bootstrap`, `Deutschtrainer-dev-Api` |
| **CDK** | Our C# code that *generates* CloudFormation templates (`cdk synth`) and asks CFN to deploy them (`cdk deploy`). | `infra/Deutschtrainer.Cdk` |
| **Logical ID vs physical ID** | Logical ID = the name inside the template (`GitHubDeployDevRoleC366BFB8`). Physical ID = the real name in AWS (`deutschtrainer-github-deploy-dev`). | — |

**Anatomy of an ARN**

```
arn : aws : iam : : <acct> : role/deutschtrainer-github-deploy-dev
 │     │     │   │    │        └─ resource type / name
 │     │     │   │    └────────── account ID
 │     │     │   └─────────────── region (empty: IAM is global)
 │     │     └─────────────────── service
 │     └───────────────────────── partition (aws, aws-cn, aws-us-gov)
 └─────────────────────────────── always "arn"

arn:aws:lambda:eu-central-1:<acct>:function:deutschtrainer-dev-api   ← a regional resource has a region
arn:aws:s3:::cdk-hnb659fds-assets-<acct>-eu-central-1               ← S3 bucket ARNs have neither region nor account
```

Special case you will see a lot: `arn:aws:iam::<acct>:root` in a trust policy does **not** mean "the root user". It means **"any identity in this account whose own permissions allow it"**. The account delegates the decision to IAM permissions.

---

#### What exists in AWS (3 stacks)

There are three stacks, created in this order. Each has a different job and a different owner.

| Stack | Created by | When | Purpose |
|---|---|---|---|
| `CDKToolkit` | you: `cdk bootstrap` | once per account + region | The infrastructure CDK itself needs in order to deploy anything: a place to upload code, and roles to deploy with. Generic, same in every CDK project. |
| `Deutschtrainer-Bootstrap` | you: `cdk deploy Deutschtrainer-Bootstrap -c alertEmail=…` | once, and again when it changes | Account-level things for *this* project: lets GitHub log in to AWS, and the cost alert. Our code: `BootstrapStack.cs`. |
| `Deutschtrainer-dev-Api` | GitHub Actions on merge to `main` | every merge | The actual application (the `/health` API). Our code: `ApiStack.cs`. |

**Stack 1: `CDKToolkit`** (from `cdk bootstrap`; `hnb659fds` is CDK's default "qualifier", a fixed random-looking suffix that keeps names unique)

| Resource (physical name) | Type | What it is for |
|---|---|---|
| `cdk-hnb659fds-assets-<acct>-eu-central-1` | S3 bucket | **Staging bucket.** `cdk deploy` uploads "file assets" here, e.g. the zipped Lambda code and the template. CloudFormation then reads the zip from here when it creates the Lambda function. |
| (bucket policy on it) | S3 bucket policy | Forces HTTPS for every access to the bucket. |
| `cdk-hnb659fds-container-assets-<acct>-eu-central-1` | ECR repository | Same idea for Docker images (container-based Lambdas). **Unused by us** so far; an empty repo costs nothing. |
| `/cdk-bootstrap/hnb659fds/version` | SSM parameter | Records the bootstrap version (currently 34). Every CDK stack checks it at deploy time, so an outdated bootstrap fails early with a clear message. |
| `cdk-hnb659fds-lookup-role-…` | IAM role | **Read-only.** Used by `cdk diff` and context lookups (e.g. "find the VPC called X"). Permissions: AWS-managed `ReadOnlyAccess` + an explicit **Deny** on `kms:Decrypt`, so it can list encrypted things but never read their contents (an explicit deny beats any allow). |
| `cdk-hnb659fds-file-publishing-role-…` | IAM role | May **write to the staging bucket** only. Used to upload file assets. |
| `cdk-hnb659fds-image-publishing-role-…` | IAM role | May **push to the ECR repo** only. Unused by us so far. |
| `cdk-hnb659fds-deploy-role-…` | IAM role | **Talks to CloudFormation:** create change sets, execute them, read stack status, read the bootstrap version. Cannot itself create a Lambda or a role. Instead it *passes* the next role to CloudFormation. |
| `cdk-hnb659fds-cfn-exec-role-…` | IAM role | The role **CloudFormation itself runs as** when it creates resources. Trust: only `cloudformation.amazonaws.com`, so no human or GitHub can assume it directly. Permissions: **`AdministratorAccess`** (the bootstrap default). |

The four non-exec roles trust `arn:aws:iam::<acct>:root`, meaning any identity in the account that has permission to assume them. Our GitHub roles get exactly that permission, and nothing else.

> ⚠️ **Honest security note.** Because `cfn-exec-role` is an admin, whoever can make CloudFormation deploy a template can create *anything* in the account, including new IAM roles. So the GitHub deploy role is effectively admin-via-CloudFormation. That is the CDK default and is acceptable here because only a job on `main` in environment `dev` can get it, and `main` is protected. Hardening for later: re-bootstrap with `--cloudformation-execution-policies <custom-policy-arn>` limited to the services we use, and/or a permissions boundary.

**Stack 2: `Deutschtrainer-Bootstrap`** (our `BootstrapStack.cs`)

| Resource (physical name) | Type | What it is for |
|---|---|---|
| `arn:aws:iam::<acct>:oidc-provider/token.actions.githubusercontent.com` | IAM OIDC identity provider | Tells AWS: "tokens signed by GitHub Actions are a valid way to log in here, if a role's trust policy agrees". Audience (`aud`) must be `sts.amazonaws.com`. On its own it grants **nothing**. |
| `deutschtrainer-github-deploy-dev` | IAM role | **The role CI deploys with.** Trust: only tokens whose `sub` is exactly `repo:DrMboga@25281756/Deutschtrainer@1490054433:environment:dev`. Permission: `sts:AssumeRole` + `sts:TagSession` on 4 CDK roles (deploy, file-publishing, image-publishing, lookup). Max session 1 hour. |
| its policy (`Deuts-GitHu-92Ky…`) | IAM policy | The permission policy above, attached to the role. |
| `deutschtrainer-github-pr-diff` | IAM role | **The role PR checks use.** Trust: only `sub` = `repo:DrMboga@25281756/Deutschtrainer@1490054433:pull_request`. Permission: assume **only the lookup role**, so it can read but never deploy. |
| its policy (`Deuts-GitHu-Co28…`) | IAM policy | The permission policy above. |
| `deutschtrainer-monthly` | Budget | $5/month cost budget. Emails at 80% actual, 100% actual and 100% forecasted. The email address must be **verified** before alerts are delivered. |
| (`CDKMetadata`) | CDK metadata | Anonymous CDK version info that CDK adds to every stack. Not a real AWS resource. |

**Stack 3: `Deutschtrainer-dev-Api`** (our `ApiStack.cs`; created by the first merge)

| Resource (logical ID) | Type | What it is for |
|---|---|---|
| `ApiLogGroup` → `/aws/lambda/deutschtrainer-dev-api` | CloudWatch log group | Where the Lambda's logs go. Retention 14 days; the default would be "never expire" and slowly cost money. |
| `ApiFunctionRole` | IAM role | **Execution role**: the identity the Lambda *runs as*. Trust: `lambda.amazonaws.com`. |
| `ApiFunctionRole/DefaultPolicy` | IAM policy | Lets the function write to *its own* log group only. Later phases add DynamoDB, Bedrock and other permissions here. |
| `ApiFunction` → `deutschtrainer-dev-api` | Lambda function | Our ASP.NET Core API. .NET 10, ARM64, 1024 MB, 15 s timeout. The code comes from the zip in the staging bucket. |
| `HttpApiAccessLogs` | CloudWatch log group | One JSON line per HTTP request (who, which route, status, latency). Retention 14 days. |
| `HttpApi` → `deutschtrainer-dev-api` | API Gateway HTTP API | The public HTTPS front door: `https://<api-id>.execute-api.eu-central-1.amazonaws.com`. |
| `HttpApi/DefaultRoute` | API Gateway route | `$default` = "every path and method". ASP.NET Core does the real routing inside the Lambda. |
| `HttpApi/DefaultRoute/ApiIntegration` | API Gateway integration | Connects the route to the Lambda ("proxy" integration, payload format 2.0). |
| `…/ApiIntegration-Permission` | Lambda permission | A **resource-based policy on the function**: "API Gateway, from this API only, may invoke me". Without it API Gateway gets 500 errors. |
| `DefaultStage` → `$default` | API Gateway stage | The deployed version of the API, auto-deployed, with access logging and throttling (20 requests/s, burst 40). |
| (`BootstrapVersion` parameter) | CFN parameter | Reads the SSM version parameter from stack 1 and fails the deploy if the bootstrap is too old. |

---

#### What exists on GitHub

| Thing | Where to find it | What it is / why |
|---|---|---|
| `.github/workflows/pr.yml` | repo files | Workflow **PR**. Runs on every pull request to `main`. Two jobs: `build-test`, then `cdk-diff`. |
| `.github/workflows/main.yml` | repo files | Workflow **Deploy dev**. Runs on every push to `main` (a merge is a push) or by hand (*Run workflow*). One job: `deploy-dev`. |
| Environment **`dev`** | Settings → Environments | A named deployment target. A job that says `environment: dev` (1) may only run from the branches allowed by **deployment branch policy** (here: `main` only), (2) gets the environment's secrets, and (3) causes GitHub's OIDC token to say `…:environment:dev` in its `sub`. Optionally it can require a human approval click. |
| Secret **`AWS_DEPLOY_ROLE_ARN`** | Settings → Environments → `dev` → Environment secrets | Value: `arn:aws:iam::<acct>:role/deutschtrainer-github-deploy-dev`, i.e. **just the address of the role** to assume. It is not a password: without a valid GitHub OIDC token from the right repo and environment, the ARN is useless. It is stored as a *secret* only to keep the account ID out of this public repo. Only jobs in environment `dev` can read it. |
| Secret **`AWS_PR_ROLE_ARN`** | Settings → Secrets and variables → Actions → Repository secrets | `arn:aws:iam::<acct>:role/deutschtrainer-github-pr-diff`. Readable by any workflow in the repo, but fork PRs get neither secrets nor OIDC tokens. |
| How secrets are stored | — | Encrypted by GitHub (libsodium sealed box). Write-only in the UI: nobody can read a value back, only replace it. In logs GitHub masks the value as `***`. |
| Branch protection on `main` | Settings → Branches | Changes must come through a PR. Checks `build-test` and `cdk-diff` must pass on an up-to-date branch. No force-push, no deletion. Admins may bypass in an emergency (`enforce_admins` off). |
| Actions → General settings | Settings → Actions → General | Workflow token is **read-only** by default (jobs request extra rights explicitly). Fork PRs from first-time contributors need approval before they run. |
| OIDC subject format | API only: `gh api repos/DrMboga/Deutschtrainer/actions/oidc/customization/sub` | GitHub uses **immutable** subjects: `repo:DrMboga@25281756/Deutschtrainer@1490054433:…`. The numbers are the owner and repo IDs, so a deleted and re-created repo with the same name gets different IDs and can't use our roles. |

**Not stored anywhere on GitHub:** AWS access keys (there are none), the account ID in plain text, the budget email.

---

#### How it works: a pull request (`pr.yml`)

1. You push a branch and open a PR. GitHub starts **`build-test`** on a fresh Ubuntu VM (a "runner"): `dotnet build`, then `dotnet test` (API tests + CDK assertion tests). No AWS involved.
2. **`cdk-diff`** starts. Its `permissions: id-token: write` lets the job ask GitHub for an **OIDC token** (a JWT) containing, among others:
   - `iss` (issuer) = `https://token.actions.githubusercontent.com`
   - `aud` (audience) = `sts.amazonaws.com`
   - `sub` (subject) = `repo:DrMboga@25281756/Deutschtrainer@1490054433:pull_request`
3. `aws-actions/configure-aws-credentials` sends that token plus the role ARN from `AWS_PR_ROLE_ARN` to **STS** (`AssumeRoleWithWebIdentity`).
4. STS checks:
   1. Is the signature valid for the registered OIDC provider? ✔
   2. Does the trust policy of `deutschtrainer-github-pr-diff` match `aud` and `sub` exactly? ✔
5. STS returns 1-hour temporary credentials for `deutschtrainer-github-pr-diff`.
6. `cdk synth` runs our C# and generates the template. cdk-nag fails the job on any security finding.
7. `cdk diff --method=template`: the CLI assumes **`cdk-…-lookup-role`** (allowed by the PR role's permission policy), downloads the currently deployed template and compares it with the new one.
8. The workflow redacts the account ID and posts the diff as a **PR comment**.
9. Both checks green → branch protection allows the merge.

#### How it works: a merge (`main.yml`)

1. Merge = a push to `main` → **Deploy dev** starts. The job declares `environment: dev`, so GitHub checks the deployment branch policy (`main` ✔) and releases the `AWS_DEPLOY_ROLE_ARN` secret to the job.
2. Build and test again. Then `dotnet publish -r linux-arm64` puts the Lambda files into `artifacts/api`.
3. OIDC login as above, but the token's `sub` now ends in **`:environment:dev`**, so only `deutschtrainer-github-deploy-dev` accepts it.
4. `cdk deploy Deutschtrainer-dev-Api` performs a **chain of role assumptions**. Each hop is narrower or more specialised:

```
GitHub job (OIDC token, sub=…:environment:dev)
   │  sts:AssumeRoleWithWebIdentity
   ▼
deutschtrainer-github-deploy-dev          may only assume the CDK roles below
   │  sts:AssumeRole
   ├──▶ cdk-…-file-publishing-role        uploads the Lambda zip to the staging S3 bucket
   └──▶ cdk-…-deploy-role                 creates + executes a CloudFormation change set,
          │  iam:PassRole                  passing cfn-exec-role to CloudFormation
          ▼
        CloudFormation service
          │  acts as
          ▼
        cdk-…-cfn-exec-role               actually creates the Lambda, API, log groups, roles…
```

5. CloudFormation creates the resources of stack 3 in dependency order, e.g. the role before the function, and the function before the permission. If any one fails, it **rolls back** everything it created in this deploy.
6. The CDK CLI writes the stack outputs (`ApiUrl`, `FunctionName`) to `cdk-outputs.json`.
7. **Smoke test:** `curl $ApiUrl/health`. The first call wakes a fresh Lambda (cold start, about 1–2 s for .NET); `curl` retries up to 5 times. Green = Phase 0 done.

**At runtime** (any request, unrelated to CI): client → API Gateway `$default` stage (throttle check, access log line) → `$default` route → Lambda integration → API Gateway invokes the function (allowed by the Lambda permission) → the function runs as `ApiFunctionRole` → ASP.NET Core matches `/health` → the response flows back. The Lambda's own logs go to `/aws/lambda/deutschtrainer-dev-api`.

#### Where to look

| Want to see | AWS console / GitHub | CLI |
|---|---|---|
| Stacks and their resources | CloudFormation → Stacks → *stack* → Resources / Events / Template / Outputs | `aws cloudformation list-stack-resources --stack-name <name>` |
| A role's trust and permissions | IAM → Roles → *role* → Trust relationships / Permissions | `aws iam get-role --role-name <name>` |
| Who assumed what, and why it was denied | CloudTrail → Event history → event name `AssumeRoleWithWebIdentity` / `AssumeRole` (region eu-central-1) | `aws cloudtrail lookup-events --lookup-attributes AttributeKey=EventName,AttributeValue=AssumeRoleWithWebIdentity` |
| Uploaded Lambda zips | S3 → `cdk-hnb659fds-assets-…` | `aws s3 ls s3://cdk-hnb659fds-assets-<acct>-eu-central-1` |
| Workflow runs and logs | GitHub → Actions | `gh run list`, `gh run view <id> --log` |
| Lambda logs (live) | CloudWatch → Log groups → `/aws/lambda/deutschtrainer-dev-api` | `aws logs tail /aws/lambda/deutschtrainer-dev-api --follow` |
| Cost | Billing → Budgets / Cost Explorer | `aws budgets describe-budgets --account-id <acct>` |

### Services touched — theory cards

#### IAM (Identity and Access Management)
- **Principal**: who acts (user, role, AWS service, federated identity).
- **Role**: an identity *without* long-term credentials. Someone **assumes** it and gets temporary credentials from **STS**.
- Every role has two policy types. Don't mix them up:
  - **Trust policy** (who may assume me?), e.g. `"Principal": {"Federated": "arn:aws:iam::<acct>:oidc-provider/token.actions.githubusercontent.com"}`
  - **Permission policy** (what may I do once assumed?), e.g. `sts:AssumeRole` on the `cdk-*` roles.
- **Policy evaluation**: explicit `Deny` > explicit `Allow` > implicit deny (the default).
- **Least privilege**: name exact actions and ARNs. cdk-nag flags `"Action": "*"` and `"Resource": "*"`.
- **Lambda execution role**: the role *the function* runs as. A Lambda never stores keys; the SDK picks up credentials from environment variables the runtime injects.

#### STS and OIDC federation (keyless CI)
- GitHub Actions can mint a signed **JWT** (OIDC token) for each job. Its claims include `sub` = `repo:DrMboga@25281756/Deutschtrainer@1490054433:environment:dev` (or `:pull_request`, `:ref:refs/heads/main`). The `@<id>` parts are GitHub's **immutable subject** format: it pins the numeric owner and repo IDs, so a deleted and re-created repo with the same name can't inherit your trust. Older docs show `repo:owner/name:…`. Check your repo's format with `gh api repos/OWNER/REPO/actions/oidc/customization/sub`.
- The workflow calls **`sts:AssumeRoleWithWebIdentity`** with that token (the `aws-actions/configure-aws-credentials` action does this). AWS checks the signature against the registered OIDC provider and evaluates the trust policy's conditions:
  ```json
  "Condition": {
    "StringEquals": {
      "token.actions.githubusercontent.com:aud": "sts.amazonaws.com",
      "token.actions.githubusercontent.com:sub": "repo:DrMboga@25281756/Deutschtrainer@1490054433:environment:dev"
    }
  }
  ```
- Result: credentials that expire after about 1 hour by default. **No access keys** in GitHub secrets that could leak.
- ⚠️ The `sub` condition is the security boundary. Use an exact `StringEquals`; a `StringLike` on `repo:*` would let *any* GitHub repo assume your role.

#### CloudFormation
- **Template** (JSON/YAML) → **Stack** (a deployed instance) → **Resources**.
- An update computes a **change set** (diff). If any resource fails, CFN **rolls back** the whole stack automatically.
- Stack states to recognise: `CREATE_COMPLETE`, `UPDATE_ROLLBACK_COMPLETE`, and the painful `ROLLBACK_COMPLETE` (a failed *first* create; you must delete the stack before retrying).
- **Outputs** expose values (for example the API URL). **Exports/ImportValue** share them between stacks, but they lock both stacks together.
- **Drift**: someone changed a resource in the console, so the template no longer matches reality. This is why the "no console" rule exists.
- Limit: 500 resources per stack.

#### AWS CDK (v2, C#)
- Hierarchy: **App → Stage → Stack → Construct**.
- Construct levels:
  - **L1** `Cfn*` classes, a 1:1 mapping to CloudFormation
  - **L2** opinionated classes with sensible defaults, e.g. `Function`, `HttpApi`
  - **L3** patterns made of several resources
- `cdk synth` runs your C# and writes templates and assets to `cdk.out/`. Nothing touches AWS yet, so it's safe in PRs.
- `cdk diff` compares against the deployed stack. `cdk deploy` uploads assets and runs CloudFormation.
- **Bootstrap** (`CDKToolkit` stack) is the infrastructure CDK needs: a bucket for Lambda zips, ECR for images, and roles. The `cdk-hnb659fds-deploy-role` is what actually calls CloudFormation; `hnb659fds` is the default qualifier. Our GitHub role only needs to **assume these cdk roles**, which keeps it tiny.
- **Context** (`-c stage=dev`) parameterises synthesis. We use it to choose dev or prod.
- **cdk-nag** is an "Aspect" that walks the construct tree and fails synth on security rule violations (AwsSolutions pack).
- **Assertion tests** (`Template.FromStack(stack).HasResourceProperties(...)`) are unit tests for infrastructure.

#### Lambda
- You upload code; AWS runs it on demand. You pay per request plus **GB-seconds** (memory × duration).
- **Memory** ranges from 128 MB to 10,240 MB. **CPU scales with memory** (about 1 vCPU at 1,769 MB). We use 1,024 MB as a cold-start compromise.
- **ARM64 (Graviton)** is about 20% cheaper per GB-second than x86_64 and usually as fast or faster.
- **Cold start**: the first request on a new execution environment has to download code, start the runtime and run your startup. .NET pays more here. Our levers are ARM64, more memory, then SnapStart or Native AOT (SPEC §6).
- **Timeout** is at most 900 s. API Gateway gives up after 30 s anyway.
- **ASP.NET Core on Lambda**: `Amazon.Lambda.AspNetCoreServer.Hosting` (`AddAWSLambdaHosting`) translates the API Gateway event into an `HttpContext`, so the same Minimal API runs locally with Kestrel and on Lambda.
- Logs go to the CloudWatch log group `/aws/lambda/<name>`. ⚠️ Retention defaults to **never expire**, so always set it in CDK.

#### API Gateway — HTTP API (v2)
- A managed HTTPS front door: `https://<id>.execute-api.<region>.amazonaws.com`.
- **HTTP API vs REST API** (a classic exam question):

| | HTTP API (we use it) | REST API |
|---|---|---|
| Price | about 70% cheaper | higher |
| JWT authorizer (Cognito/OIDC) | native | via Cognito authorizer |
| API keys, usage plans, caching, request validation, WAF | ✗ | ✓ |
| Payload to Lambda | format 2.0 | 1.0 |

- **Lambda proxy integration**: the whole request goes to Lambda, and Lambda returns status, headers and body.
- **Stage** `$default` with auto-deploy is the simplest setup. Hard limit: 30 s integration timeout.

#### CloudWatch (just Logs for now)
- Log group → log stream (one per Lambda execution environment) → events.
- **Logs Insights** queries logs with a SQL-like language: `fields @timestamp, @message | filter @message like /ERROR/`.
- Metrics and alarms come in later phases.

#### AWS Budgets
- Tracks **actual** and **forecasted** cost against a threshold and notifies by email or SNS.
- Billing data updates a few times a day, so an alert is **not real-time**. It's a smoke detector, not a circuit breaker.
- We alert at 80% and 100% of $5, both actual and forecast.

### Exam angle (DVA)
- Temporary credentials: `AssumeRole` vs `AssumeRoleWithWebIdentity` vs `AssumeRoleWithSAML`.
- Trust policy vs permission policy; resource-based policies (e.g. API Gateway's permission to invoke Lambda: `lambda:InvokeFunction` granted *on the function*).
- CloudFormation: rollback behaviour, change sets, intrinsic functions (`Ref`, `Fn::GetAtt`, `Fn::Sub`), `DeletionPolicy: Retain`.
- Lambda: memory/CPU relationship, timeout limits, environment variables, versions and aliases (Phase "Extra"), and the difference between execution role and resource policy.
- HTTP vs REST API features; the 29–30 s integration timeout.

### Gotchas and cost
- Phase 0 cost should be **about $0**. Lambda's always-free tier (1M requests + 400k GB-s/month) covers it; a basic Budgets alert is free; CloudWatch Logs costs cents.
- Run `cdk bootstrap` once **per account and region**. Bedrock cross-region work later doesn't need it, but a stack in another region would.
- A failed first deploy leaves `ROLLBACK_COMPLETE`. Delete the stack and redeploy.
- Lambda runs on case-sensitive Linux, while our Windows dev machine is case-insensitive. A handler or file name with the wrong casing works locally and fails in AWS.
- **Public repo:** workflow logs and PR comments are world-readable. Role ARNs (which contain the account ID) are stored as GitHub *secrets*, and `configure-aws-credentials` runs with `mask-aws-account-id: true`.
- **Two GitHub roles, two blast radii.** PRs get a role that may only assume the read-only `cdk-…-lookup-role`, so `cdk diff --method=template` works but a malicious PR can't deploy. Only a job in environment `dev` (restricted to `main`) gets the deploy role. Fork PRs receive no OIDC token at all.
- **cdk-nag v3** is no longer an Aspect: it's a CDK *policy-validation plugin* (`Validations.Of(app).AddPlugins(new AwsSolutionsChecks(app))`). Any unacknowledged finding makes `cdk synth` fail. Suppressions are now `Validations.Of(construct).Acknowledge(new Acknowledgment { Id, Reason })`.
- **jsii trap (CDK in C#):** a C# class that implements a CDK *struct interface* (e.g. `IAccessLogSettings`) is silently dropped when it crosses into the TypeScript core; the property just vanishes from the template. Fix: use the generated `…Props`/`…Property` classes or the L1 escape hatch (`(CfnStage)stage.Node.DefaultChild`). The cdk-nag APIG1 check caught it, and an assertion test now guards it.
- **HTTP API access logs** need both a destination ARN *and* a format. HTTP API `$context` variables differ from REST API ones (`routeKey` instead of `resourcePath`).
- **OIDC provider as L1** (`CfnOIDCProvider`): the L2 `OpenIdConnectProvider` deploys a custom-resource Lambda just to call IAM. The native resource no longer needs thumbprints for GitHub.
- **First PR run failed with `Not authorized to perform sts:AssumeRoleWithWebIdentity`.** The trust policy expected `repo:DrMboga/Deutschtrainer:pull_request`, but GitHub sent the immutable form `repo:DrMboga@25281756/Deutschtrainer@1490054433:pull_request`. How we found it: CloudTrail (eu-central-1) → `AssumeRoleWithWebIdentity` event → `userIdentity.userName` shows the exact `sub` that was rejected. Lesson: when federation fails, read the rejected claim in CloudTrail instead of guessing.

---

## Phase 1 — Grammar core ⬜
*Will cover:* DynamoDB single-table design (PK/SK, GSI, on-demand capacity, TTL, conditional writes), Lambda + DynamoDB SDK, Powertools logging, integration tests with DynamoDB Local.

## Phase 2 — Vocabulary + auth ⬜
*Will cover:* Cognito (user pool, managed login, Authorization Code + PKCE, JWT authorizer), **CloudFront + S3** for the PWA, Bedrock Converse API.

Preview, since you asked about CloudFront:
- **CloudFront** is AWS's CDN. It has hundreds of edge locations that cache your content close to the user. The **origin** is where content really lives (for us, a private S3 bucket).
- **Origin Access Control (OAC)**: the S3 bucket stays fully private. Only CloudFront, signing its requests with SigV4, may read it (the bucket policy allows the `cloudfront.amazonaws.com` principal for *this* distribution). OAC replaces the legacy OAI.
- **Cache behaviours** map path patterns to caching rules. A PWA needs `index.html` and `sw.js` to have `Cache-Control: no-cache`, while hashed assets (`app.3f9a.js`) can be cached for a year.
- **SPA routing**: a deep link like `/review` doesn't exist as a file in S3. A custom error response (403/404 → `/index.html`, 200) or a CloudFront Function handles it.
- **Invalidations** clear the cache after a deploy (the first 1,000 paths per month are free).
- A custom domain needs an **ACM certificate in us-east-1**, whatever your stack's region. We'll stay on `dxxxx.cloudfront.net` for now (SPEC §10).

## Phase 3 — Telegram ⬜
*Will cover:* SQS (visibility timeout, DLQ, redrive), Lambda event source mapping, idempotency, EventBridge Scheduler, SSM Parameter Store SecureString.

## Phase 4 — GenAI core ⬜
*Will cover:* Step Functions (Standard vs Express, Map state, direct service integrations), Bedrock Prompt Management, Batch Inference, CloudWatch custom metrics and dashboards.

## Phase 5 — Texts + RAG ⬜
*Will cover:* S3 presigned URLs, S3 events via EventBridge, Bedrock Knowledge Bases on S3 Vectors.

## Phase 6 — Agent + guardrails ⬜
*Will cover:* Bedrock agents/tool use, Guardrails, model invocation logging.

## Extra — AWS-native pipeline ⬜
*Will cover:* CodePipeline, CodeBuild, CodeConnections, Lambda versions and aliases, CodeDeploy canary with alarm rollback.

---

## Glossary
| Term | Meaning |
|---|---|
| ARN | Amazon Resource Name, the global ID of a resource: `arn:aws:lambda:eu-central-1:<acct>:function:name` |
| STS | Security Token Service; issues temporary credentials |
| OIDC | OpenID Connect; identity layer on OAuth 2.0 that issues signed JWTs |
| JWT | JSON Web Token: header.payload.signature, base64url-encoded |
| Stack | A CloudFormation deployment unit |
| Construct | A CDK building block (one or many resources) |
| Cold start | Latency added when Lambda creates a new execution environment |
| GB-second | Lambda billing unit = memory (GB) × duration (s) |
