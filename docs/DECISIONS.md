# Architecture and Development Decisions

## ADR-001 — Temporary scoped minimatch override

- Date: 2026-11-01
- Status: Implemented by the owner; current local workflow checks passed.
- Related task: [TECH-001 (#5)](https://github.com/Ravynnox/Calliqo/issues/5)

### Context
Full npm audit reported 12 moderate affected-package findings rooted in
minimatch 10.2.6 (GHSA-g3hv-75wg-m249). Current eslint 10.14.0,
@eslint/config-array 0.23.5, and typescript-estree 8.72.1 still request
10.x; a normal latest-version update does not reach patched 11.0.1.
Production-only audit reported zero findings. npm's forced remediation
proposed toolchain downgrades that were not selected.

### Decision
The owner applied exact minimatch 11.0.1 overrides scoped to eslint,
@eslint/config-array, and @typescript-eslint/typescript-estree in
client/package.json, retaining the updated lockfile.

### Evidence
Owner output confirms clean install, dependency resolution, zero full audit
findings, frontend build/lint, and explicit source/config lint checks.
The agent's stdin-only unused-variable probe returned the expected
@typescript-eslint/no-unused-vars error without creating a source file.

### Consequences and review
Overrides cross upstream declared major-version ranges. Passing local
checks does not establish upstream support or all matching/API behavior.
Revalidate when lint configuration or tooling changes. Remove the overrides
when compatible upstream dependencies include the patch, then repeat the
clean install, audit, build, and lint checks. No acceptance of an unresolved
vulnerability is recorded. Baseline tests and the scaffold checkpoint were
subsequently completed/published in c06c03d. The override remains in the
manifest and lockfile at this review; removal requires a supported upstream update.

Reference: https://github.com/advisories/GHSA-g3hv-75wg-m249

## ADR-002 — Managed identity and browser sessions
- Date: 2026-11-06.
- Status: Accepted by owner; published in 217b049 under AUTH-001 (#9).
- Selected: Auth0 Universal Login through backend OIDC Code + PKCE, secure app
  cookies, app-owned memberships/permissions, public coach signup, verified-email
  organization/team creation, and initial eight-hour absolute application sessions.
- [Accepted decision](decisions/ADR-002-identity.md) compares alternatives and
  records recovery, invitations, future MFA, privacy, cost and production gates.
- AUTH-002 initial backend sign-in/session implementation is local; owner reports
  passing backend checks (88-case current inventory) and verified signup/sign-in/email
  verification/logout. PostgreSQL ticket storage and logout revocation are local;
  expired-session cleanup is published in eba217d with successful CI. Internal-user provisioning is locally owner-verified with stable IDs across sign-in. Existing-session disabled checks are owner-verified and published in 359fed5; CI 48093739493 passed both jobs. Account-wide session-version revocation is owner-verified and published in 76566a9; CI 49002292547 passed both jobs. Self-service revocation is owner-verified and published in fba0b9; CI 49028048637 passed both jobs. Provider events and team authorization remain pending. Provisioning is published in eea0f23; CI 48087078843 passed both jobs.
  No paid subscription authorized or claimed.

## ADR-001 follow-up - newer advisories (2026-12-13)
Owner's new audit reports minimatch 11.0.1 is affected by GHSA-cf2h-pxjq-68xw
and GHSA-c859-jr93-m5j4. The original clean-audit evidence describes November 1,
not the current dependency state. Updating the same three scoped overrides to
11.0.8 is proposed in the owner walkthrough; no implementation or passing result
yet. This remains an override across upstream 10.x declarations and requires
lint/build/test verification. Also update compatible cross-spawn to at least
7.1.1 for the three newly reported Windows injection advisories; no force or new
global override is planned. See DEVELOPMENT_STATE.md for advisory links/evidence.
ADR-001 correction (2026-12-13): proposed 11.0.8 missed GHSA-3924-r96c-gp9w,
which affects 11.0.6..11.0.9. Owner applied 11.0.8 and build/lint/one test pass,
but nine low audit entries remain. Corrected scoped override target is 11.0.10;
verification pending. Cross-spawn 7.1.2 now resolves and its earlier reported
findings are absent. Source: https://github.com/advisories/GHSA-3924-r96c-gp9w.
ADR-001 verification (2026-12-13): owner output confirms scoped minimatch 11.0.10,
cross-spawn 7.1.2, full audit zero findings and passing frontend build/lint/one test.
No Codex test rerun. Keep overrides scoped and review removal with upstream updates.
This result supersedes the preceding pending remediation notes; publication remains
pending with the current frontend checkpoint.