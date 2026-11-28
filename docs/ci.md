# CI and branch protection

## Workflow

`.github/workflows/ci.yml` runs on every push and pull request targeting `main`:

1. **Build and test**
   - restore the solution
   - build in `Release`
   - run the unit tests
   - run the integration tests with Testcontainers PostgreSQL
   - upload `.trx` test results as an artifact
2. **Frontend build and test**
   - install npm dependencies (`npm ci`) in `src/BookingHub.Web`
   - run the production Angular build (`npm run build`)
   - run Vitest unit tests (`npm test -- --watch=false`)
3. **Docker image**
   - build the multi-stage API image
   - fail if the image is 250 MiB or larger

The integration tests need Docker. GitHub-hosted Ubuntu runners provide it, so Testcontainers can
start the PostgreSQL container.

## Enable branch protection

The repository must be on GitHub for branch protection to apply. After the first push:

1. Open **Settings → Branches**.
2. Click **Add branch protection rule**.
3. Branch name pattern: `main`.
4. Enable **Require a pull request before merging**.
5. Enable **Require status checks to pass before merging**.
6. Select the CI checks:
   - `Build and test`
   - `Frontend build and test`
   - `Docker image`
7. Save the rule.

Now a pull request cannot be merged while CI is failing or still running.

## CI badge

The badge at the top of `README.md` points to this repository (`karimWasea/Booking_hub`):

```markdown
[![CI](https://github.com/karimWasea/Booking_hub/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/karimWasea/Booking_hub/actions/workflows/ci.yml)
```

The badge becomes live after the workflow has run at least once on the default branch.
