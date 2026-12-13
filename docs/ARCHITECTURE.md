# Architecture

## Status
Approved foundation direction. React/Vite and .NET API scaffolds with
baseline frontend and backend tests are implemented in checkpoint c06c03d.
Local PostgreSQL/EF persistence and API health checks are implemented and
verified and published under TECH-002 at checkpoint 05e1abd. Football modules
remain planned. Authentication/session and organization/team API checkpoints are published; React onboarding is implemented locally and owner-verified. AUTH-002 current-operation acceptance is complete at published 527d974; AUTH-003 isolation and production readiness remain pending.
Specific provider and library choices remain open where noted.

## System
React browser application → same-origin HTTPS entry point →
ASP.NET Core versioned REST API → PostgreSQL.

The backend is a modular monolith with initial modules:
Identity; Organizations and Teams; Football; Playbooks; Games.

Start with one backend project and one application DbContext.
Separate endpoints, application operations, domain rules, and persistence
within module boundaries.

## Access boundaries
Organizations provide administration and future subscription ownership.
Teams own football data.
Verify membership, explicit permission, and resource ownership server-side.
Use database constraints, scoped queries, write validation, and tests
to protect team boundaries.
Organization/team onboarding is locally implemented with explicit organization and
team memberships, role constraints and composite organization-boundary foreign keys.
A verified coach can create an organization/first team and both owner memberships
in one SaveChanges transaction. Team list/detail read current memberships; missing
or inaccessible team IDs return 404. Owner reports passing API tests (88-case overall
inventory). Backend published fb4d8fe with successful CI 49033874772. React onboarding is owner-verified and published in 218cdf7 with successful CI 49122824549; full AUTH-003 acceptance remains pending. Roles alone do not grant access across teams.

Current operation permissions and the initial authorized-team entitlement rule are documented in [team access](TEAM_ACCESS.md). The current role matrix is verified by the 95-case backend suite and published in 527d974 with successful CI49124287415; AUTH-002 is complete; future write permissions belong to their actual operations.

## Playbooks
Store searchable metadata relationally and validated diagram documents
in PostgreSQL jsonb.
Use stable object identifiers, normalized coordinates, schema versions,
and immutable play revisions.
Games reference the play revision actually called.
SVG is provisionally preferred; a comparison with Konva precedes selection.

## Games
Record stable event identifiers, transactional sequence numbers,
participants, situation, outcomes, and audit information.
Prevent duplicate submissions and detect conflicting edits.
Corrections retain history.
Statistics derive from effective event revisions.

## Authentication
Owner accepted ADR-002 on 2026-11-06: Auth0 Universal Login with backend OIDC
Authorization Code + PKCE, secure HttpOnly app cookies, and CSRF protection.
Initial app sessions have an eight-hour absolute lifetime. Provider credentials
and upstream tokens remain server-side. Public signup permits verified coaches
to create organizations/teams; membership and permissions remain app-owned in
PostgreSQL, enforced server-side. Identity uses a stable internal user ID linked
to issuer + subject rather than mutable email. See decisions/ADR-002-identity.md.
AUTH-002 current-operation acceptance is complete; broader AUTH-003 isolation and production gates remain separately tracked. OIDC/cookie registration, /auth/login and protected
/api/v1/auth/session and CSRF-protected logout are implemented locally; owner
reports the session-validation checks pass (88-case current inventory) and real browser signup/sign-in/
email verification/logout. Cookie SessionStore now uses PostgreSQL-backed hashed
session references and per-key Data Protection tickets. Logout removes the session
record; replayed copies are rejected. Expired-session cleanup is published in eba217d with successful CI; owner confirmed the scheduled worker log. Account-wide revocation is locally implemented through an atomic per-user session-version increment and owner-verified across two browsers; published 76566a9 with successful CI 49002292547. Self-service GET/POST /auth/logout-all is locally implemented with CSRF protection and validated-caller targeting; owner reports 69 passing tests and successful two-browser action checks. Self-service revocation is published in fba0b9 with successful CI 49028048637. Provider security-event integration remains pending. Production
key lifecycle and team permissions remain pending. Internal users are now persisted locally by issuer/subject; owner verified a stable internal ID across Auth0 logout/sign-in. Existing-session validation is locally implemented: each request checks the enabled internal user and exact issuer/subject, rejecting and removing the encountered session on mismatch. Owner reports automated/manual checks passed; published 359fed5 with successful CI 48093739493. User provisioning is published in eea0f23 with successful CI run 48087078843. Production plan,
email/MFA/environment capabilities and cost fit remain explicit gates.
## Cloud and infrastructure
TECH-002 implements local PostgreSQL 18.6 in Docker Compose with host-run
frontend/API, loopback database access, and a named data volume. Startup,
API connectivity, EF migrations/write/read, and data retention across
container recreation are verified. See DATABASE_SETUP.md and PERSISTENCE_SETUP.md.
One scoped application DbContext uses Npgsql; an infrastructure-only probe
table verifies persistence without introducing football-domain models.
Use containers and managed services where justified.
Select the cloud provider and infrastructure-as-code tool through an ADR.
Provision the first cloud environment through infrastructure as code.
Plan protected state, secret management, environment separation,
deployment, migrations, backups, and verified recovery.

## Observability
OBS-001 local preparation is implemented: optional grafana/otel-lgtm:0.39.0
Compose service, loopback Grafana/OTLP ports, and three OpenTelemetry package
references. Owner verified startup/health and reports browser access. API
telemetry registration, request logging, HTTP/Npgsql tracing, and opt-in OTLP
export are implemented locally. Owner reports correlation, outage/recovery,
and tested privacy checks passed. Published faddf7d passed CI with six backend
tests; OBS-001 is complete.
This development backend does not select production telemetry hosting/storage.

Built-in /health/live and database /health/ready endpoints are implemented.
Outage/recovery checks confirm 200/503 behavior and subsequent readiness recovery.
Instrument the API with OpenTelemetry.
Plan correlated logs, metrics, traces, Grafana dashboards, and alerts.
Monitor availability, latency, errors, database behavior, and event saves.
Select telemetry storage and managed versus self-hosted operation
during cloud evaluation.

## Deferred capabilities
Private image storage and manual tracing; scouting; optional backend AI;
billing; external integrations; advanced analytics; offline synchronization.
