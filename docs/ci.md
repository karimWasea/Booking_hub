# CI/CD Workflow, Branch Protection, and Notifications

## Branching Strategy

All changes follow a short-lived feature branch workflow:

1. Branch from `main` using `feature/<task-name>` (for example, `feature/v4-cqrs-mediator-ci`).
2. Push commits and open a Pull Request targeting `main`.
3. Wait for all required PR checks to pass before merging.
4. Merging into `main` triggers the full verification suite (including E2E tests and code coverage), automatic failure issue tracking, and a merge summary email.

## Workflow Overview

[`.github/workflows/ci.yml`](../.github/workflows/ci.yml) triggers on:

- **`pull_request`** targeting `main` (cancels superseded in-progress runs on the same PR)
- **`push`** to `main` (never cancelled so merge verification, issue creation, and notifications always finish)

Top-level token permissions follow least privilege (`contents: read`), elevating only on jobs that require it (`issues: write` for failure tracking and `pull-requests: read` for merge metadata).

### Jobs on Pull Requests (`pull_request` → `main`)

1. **`Lint & format check`** (`lint`)
   - Checks out code, sets up .NET 10 and Node 22 with NuGet and npm caching.
   - Runs strict compiler/analyzer linting: `dotnet build BookingHub.sln --no-restore --configuration Release -warnaserror` (zero warnings allowed).
   - Verifies Roslyn analyzer fixes: `dotnet format analyzers BookingHub.sln --no-restore --verify-no-changes --severity error`.
   - Validates the Angular frontend production build (`npm ci` + `npm run build` in `src/BookingHub.Web`).
   - Writes a lint outcome table to `$GITHUB_STEP_SUMMARY`.

2. **`Build and test`** (`build-test`)
   - Restores and builds `BookingHub.sln` in `Release`.
   - Runs **Unit tests** (`BookingHub.UnitTests`) with `--collect:"XPlat Code Coverage"` and TRX logging.
   - Runs **Integration tests** (`BookingHub.IntegrationTests`, `--filter "Category!=E2E"`) backed by Testcontainers PostgreSQL and Redis.
   - Parses all `.trx` files into a Markdown test summary in `$GITHUB_STEP_SUMMARY` and uploads the `test-results` artifact.

3. **`Frontend build and test`** (`frontend`)
   - Runs `npm ci`, `npm run build`, and `npm test -- --watch=false` (Vitest) in `src/BookingHub.Web`.
   - Writes build and test outcomes to `$GITHUB_STEP_SUMMARY`.

4. **`Docker image`** (`docker`, requires `Build and test`)
   - Builds the multi-stage `Dockerfile` (`bookinghub-api:ci`).
   - Enforces the `< 250 MiB` (`262144000` bytes) image size gate and reports exact bytes/MiB to `$GITHUB_STEP_SUMMARY`.

The integration and E2E tests require Docker. GitHub-hosted `ubuntu-latest` runners provide Docker out of the box so Testcontainers can launch PostgreSQL and Redis containers cleanly.

### Additional Jobs & Steps on Merge (`push` → `main`)

Merging into `main` runs all jobs above **plus**:

- **End-to-End (E2E) tests** (inside `Build and test`): runs `BookingHub.IntegrationTests` with `--filter "Category=E2E"` against Testcontainers PostgreSQL + Redis and includes `e2e-tests.trx` in the step summary and `test-results` artifact.
- **Code Coverage Report** (inside `Build and test`): parses Coverlet's `coverage.cobertura.xml` into a per-assembly and overall Line/Branch coverage Markdown table in `$GITHUB_STEP_SUMMARY` and uploads the `coverage-report` artifact (containing both `coverage.cobertura.xml` and `coverage-summary.md`).
- **`Create issue on test failure`** (`create-issue-on-failure`):
  - Runs only on `push` to `main` when `build-test`, `frontend`, or `docker` fails.
  - Uses `actions/github-script@v7` with `issues: write` permission to open a GitHub Issue titled `[CI Failure] Main build failed on <short-sha>` listing every failed job, full job status breakdown, commit message, author, and a direct link to the failed workflow run.
  - If an open issue for the same commit SHA already exists (for example, on a workflow re-run), it appends a comment instead of creating a duplicate issue.
- **`Email notification on merge`** (`notify-on-merge`):
  - Runs on every merge to `main` once `build-test`, `frontend`, and `docker` finish.
  - Queries `GET /repos/{owner}/{repo}/commits/{sha}/pulls` and `GET /repos/{owner}/{repo}/commits/{sha}` (falling back gracefully to commit details on direct pushes) to collect merged branch name, PR title & description, author, complete list of changed files, and CI suite status.
  - Sends a formatted HTML + plain-text email using Python's built-in `smtplib` and `email.mime` modules (zero third-party email action dependencies).

## Configure Merge Email Notifications

The `Email notification on merge` job reads SMTP credentials from GitHub Actions Repository Secrets. If `EMAIL_USER`, `EMAIL_PASS`, or `NOTIFY_EMAIL` is not configured yet, the job emits a `::warning::` annotation listing the missing secrets and exits `0` cleanly so CI stays green during initial setup.

### Step-by-Step Setup

1. Open your GitHub repository → **Settings → Secrets and variables → Actions**.
2. Under **Repository secrets**, click **New repository secret** for each secret below:

| Secret | Required | Default | Description |
|---|---|---|---|
| `EMAIL_USER` | Yes | – | SMTP username and sender email address (e.g. `you@gmail.com`). |
| `EMAIL_PASS` | Yes | – | SMTP password or provider App Password. |
| `NOTIFY_EMAIL` | Yes | – | Recipient email address (supports comma-separated addresses for multiple recipients). |
| `SMTP_HOST` | No | `smtp.gmail.com` | SMTP server hostname (e.g. `smtp.gmail.com`, `smtp.office365.com`, `smtp.sendgrid.net`). |
| `SMTP_PORT` | No | `587` | SMTP port (`587` uses STARTTLS; `465` uses implicit SSL/TLS). |

### Provider Examples

- **Gmail (default):** Enable 2-Step Verification on your Google Account, create a 16-character **App Password** under Google Account → Security → App passwords, and store it in `EMAIL_PASS`. Leave `SMTP_HOST` and `SMTP_PORT` unset (or set `smtp.gmail.com` / `587`).
- **Outlook / Microsoft 365:** Set `SMTP_HOST=smtp.office365.com` and `SMTP_PORT=587`.
- **SendGrid:** Set `SMTP_HOST=smtp.sendgrid.net`, `SMTP_PORT=587`, `EMAIL_USER=apikey`, and `EMAIL_PASS=<your-sendgrid-api-key>`.

Each merge email includes:

- Merged source branch name
- PR title and full description
- Author name
- Full CI test suite status (`Build and test` covering Unit/Integration/E2E/Coverage, `Frontend build and test`, and `Docker image`)
- Complete list of changed files with status (`added`/`modified`/`removed`) and `+additions`/`-deletions`
- Direct links to the PR/commit and the GitHub Actions workflow run

## Enable Branch Protection

The repository must be on GitHub for branch protection to apply:

1. Open **Settings → Branches**.
2. Click **Add branch protection rule** (or edit the rule for `main`).
3. Branch name pattern: `main`.
4. Enable **Require a pull request before merging**.
5. Enable **Require status checks to pass before merging**.
6. Select the CI status checks:
   - `Lint & format check`
   - `Build and test`
   - `Frontend build and test`
   - `Docker image`
7. Save the rule.

Now a pull request cannot be merged while linting, unit/integration tests, frontend checks, or the Docker size gate are failing or still running.

## CI Badge

The badge at the top of `README.md` points to this repository (`karimWasea/Booking_hub`):

```markdown
[![CI](https://github.com/karimWasea/Booking_hub/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/karimWasea/Booking_hub/actions/workflows/ci.yml)
```

The badge reflects the latest workflow run on `main`.
