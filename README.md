# Calliqo

A mobile-first American football coaching web application.

## Initial MVP
- Secure coach sign-in and team-specific access.
- Structured, editable football playbooks.
- Game-event recording, corrections, and basic statistics.

## Development status
Technical foundation: React/TypeScript frontend and .NET API scaffolds are
implemented and tested. Local PostgreSQL, EF migrations/persistence, health
checks, and isolated integration tests are verified and published in TECH-002
checkpoint 05e1abd. TECH-003 API conventions and CI are published in a77b651;
both CI jobs passed. OBS-001 telemetry is published in faddf7d, with successful
CI, six backend tests, and owner-verified local Grafana/failure-recovery checks.
AUTH-001 selects Auth0 with backend OIDC and browser cookies; the owner has
accepted and published the decision in 217b049. AUTH-002 now has local backend
sign-in, CSRF-protected logout and PostgreSQL-backed session revocation code.
Owner reports passing tests (twenty-six-case inventory) and verified browser
signup/sign-in/email verification/logout. Account-wide revocation, cleanup, app users and
team authorization remain pending; AUTH-002 is not complete.
Football features remain planned.

## Start here
- Working rules: AGENTS.md
- Current state: docs/DEVELOPMENT_STATE.md
- Development plan: docs/ROADMAP.md
- Architecture: docs/ARCHITECTURE.md
- GitHub work tracking: docs/WORK_TRACKING.md
- Local database: docs/DATABASE_SETUP.md
- Testing: docs/TESTING.md and docs/PERSISTENCE_TESTS.md
- API contracts: docs/API_CONTRACTS.md

Development is guided. Documentation is maintained automatically; the
owner controls code changes and Git actions. Non-documentation changes
require explicit authorization. Completed walkthroughs are reference material;
DEVELOPMENT_STATE.md identifies the current work.
