# Setup — AWS account and local machine (before Phase 0)

One-time steps to make the AWS account safe and let your computer (and later CI) work with it.
Theory for each part is in [AWS-CHEATSHEET.md](AWS-CHEATSHEET.md), section "Phase 0 prerequisites".

Checked on 2026-12-11. Already installed: AWS CLI 2.43, CDK CLI 2.1150, Node 26, .NET SDK 10.0.405, gh 2.106, Docker 29.10, git 2.56.
~~Missing: an AWS CLI profile and a GitHub CLI login.~~ **Done 2026-12-13:** SSO profile `deutschtrainer-admin` and `gh` login verified. `mike-cli` deleted (step 1b.4).

> **Never share** passwords, MFA codes, access keys or SSO tokens with anyone, Claude included. The info Claude needs is listed in [step 8](#8-what-to-send-to-claude).

---

## Part A — AWS Console

### 1. Secure the root user
The root user (the email you signed up with) can do *anything*, including closing the account. Use it only for the few tasks that require it.

1. Sign in at <https://console.aws.amazon.com> as **Root user**.
2. Top-right account menu → **Security credentials**.
   ⚠️ This is **not** the IAM → Users page. Root isn't an IAM user and never appears in that list.
3. **Multi-factor authentication (MFA)** → **Assign MFA device**. Use a passkey or an authenticator app. Add a second device as a backup if you can.
4. On the same page, check **Access keys**: there must be **none** for root. Deactivate, then delete any that exist.

### 1b. Retire old IAM users with long-lived keys
Found on 2026-12-13: IAM user `mike-cli` with a console password (last used about 211 days ago), no MFA, and an access key used about 3 days earlier from a machine other than this one.

1. IAM → **Users** → `mike-cli` → **Security credentials** tab → under **Access keys**, note **Last used** (date, service, region) to find what still uses it.
2. Unused key (not meant to be used anywhere): **deactivate it immediately** and disable the console password. Still in use: first move that workload to SSO (step 6), then deactivate.
3. If a key you didn't use shows recent activity (2026-12-13: `iam` in us-east-1, 3 days earlier), investigate:
   - Region **us-east-1** (IAM events land there) → **CloudTrail → Event history** → filter **Access key** = the key ID → check event names, **source IP** and **user agent**.
   - Look for unknown IAM users or roles (ignore `AWSServiceRole…`), unexpected charges under **Billing → Bills**, and instances in **EC2 Global View**.
   - Anything foreign: delete the key at once, then review every resource and role.
4. When everything is clean and the SSO profile works, **delete** the key and then the user. *(Done 2026-12-13.)*

> **Outcome (2026-12-13):** CloudTrail showed only 4 read-only calls (`ListAccessKeys`, `ListAttachedUserPolicies`, `ListGroupsForUser`, `ListUsers`) within 5 seconds on 2026-12-09. Most likely Claude Code on the old Mac inspecting the account during spec work. Not a leak (user agent: AWS CLI on the Intel Mac with macOS 13). Key **deactivated** and console sign-in **disabled** the same day. Delete the user after step 6 works.

Why: a leaked access key stays valid until someone deletes it. That's the main risk Identity Center and OIDC remove.

### 2. Allow non-root identities to see billing
Without this, even an admin role gets "access denied" on Billing and Budgets pages in the console.

1. Still as root: account menu → **Account**.
2. Scroll to **IAM user and role access to Billing information** → **Edit** → tick **Activate IAM Access** → **Update**.
3. Optional: **Billing and Cost Management → Billing preferences** → enable **Free Tier usage alerts** and enter your email.

### 3. Enable IAM Identity Center (single sign-on)
This is how humans should log in: short-lived credentials instead of an IAM user with permanent access keys.

1. Top-right region selector → **Europe (Frankfurt) eu-central-1**. Identity Center lives in the region you enable it in.
2. Search bar → **IAM Identity Center** → **Enable** → choose **Enable with AWS Organizations** if asked.
   This creates an *AWS Organization* with your account as the management account. It's free and is also what we'll use later for separate dev/prod accounts.
3. On the Identity Center dashboard, note the **AWS access portal URL** (looks like `https://d-xxxxxxxxxx.awsapps.com/start`). You need it in step 5.

### 4. Create your admin user and give it access
1. Identity Center → **Users** → **Add user**:
   - Username, e.g. `mike`
   - Email: your email, plus first and last name
   - Password: **Send an email to this user with password setup instructions**
   - Skip groups → **Add user**
2. **Permission sets** → **Create permission set** → **Predefined permission set** → **AdministratorAccess** → session duration **8 hours** → **Create**.
3. **AWS accounts** → tick your account → **Assign users or groups** → **Users** tab → select `mike` → **Next** → select **AdministratorAccess** → **Submit**.
4. Open the invitation email → **Accept invitation** → set a password → register MFA when prompted.
5. Test it: open the access portal URL → you should see your account → **AdministratorAccess** → **Management console**.
   From now on, use **this** login for daily work, not root. You can sign out of root.

### 5. Note your account ID
In the console (logged in through the portal), the top-right menu shows the **Account ID**: 12 digits, e.g. `1234-5678-9012`.

---

## Part B — Your computer (PowerShell or Git Bash)

### 6. Create the AWS CLI profile (SSO)
```bash
aws configure sso
```
Answer the prompts:

| Prompt | Answer |
|---|---|
| SSO session name | `deutschtrainer` |
| SSO start URL | the access portal URL from step 3 |
| SSO region | `eu-central-1` |
| SSO registration scopes | press Enter (default `sso:account:access`) |

A browser opens: sign in and **Allow**. Back in the terminal:

| Prompt | Answer |
|---|---|
| Account / role | your account, then `AdministratorAccess` (picked automatically if it's the only one) |
| Default client Region | `eu-central-1` |
| CLI default output format | `json` |
| Profile name | `deutschtrainer-admin` |

Verify:
```bash
aws sts get-caller-identity --profile deutschtrainer-admin
```
Expected: JSON with your `Account` and an `Arn` like `arn:aws:sts::<acct>:assumed-role/AWSReservedSSO_AdministratorAccess_.../mike`.

Make it the default profile for this user, so you don't need `--profile` every time:
```powershell
setx AWS_PROFILE deutschtrainer-admin     # PowerShell, permanent; open a new terminal afterwards
```

**Daily use:** SSO credentials expire after 8 hours. When a command says the token has expired:
```bash
aws sso login                             # opens the browser, then you're good for another 8 h
```

### 7. Log in to GitHub CLI and check Docker
```bash
gh auth login
```
Choose **GitHub.com → HTTPS → Yes (authenticate Git) → Login with a web browser**. Then check:
```bash
gh auth status                            # should list scopes including 'repo' and 'workflow'
gh auth refresh -s workflow               # only if 'workflow' is missing (needed to push workflow files)
```
Start **Docker Desktop**, then run `docker info`. It should print server info without errors (needed from Phase 1 on).

---

## 8. What to send to Claude

| Item | Example | Secret? |
|---|---|---|
| AWS account ID | `123456789012` | Not a credential, but treat it as private. It goes into GitHub repo variables and local CDK context, **not** into committed files. |
| Profile name | `deutschtrainer-admin` | no |
| Email for budget alerts | `you@example.com` | private |
| Confirmation that `aws sts get-caller-identity` and `gh auth status` work | — | — |

Do **not** send passwords, MFA codes, access keys, or anything from `~/.aws/sso/cache`.

---

## Troubleshooting
| Symptom | Fix |
|---|---|
| "Authentication failed" on the **IAM user sign-in** page with the Identity Center user | Wrong door. Identity Center users sign in at the **access portal URL** (`https://d-xxxxxxxxxx.awsapps.com/start`), not at `console.aws.amazon.com`. Bookmark the portal. |
| `Error loading SSO Token: Token for ... does not exist` / `expired` | `aws sso login` |
| `Unable to locate credentials` | `AWS_PROFILE` not set in this terminal: open a new terminal after `setx`, or pass `--profile` |
| Access denied on Billing pages while logged in through SSO | Step 2 wasn't done (it needs root) |
| Identity Center "Enable" is missing or fails | Make sure you're in eu-central-1 and the account isn't already a member of another organization |
| `gh` push rejected for `.github/workflows/*` | `gh auth refresh -s workflow` |
