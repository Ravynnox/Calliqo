# AUTH-002 - Sign-in and teams

GitHub issue: [#10](https://github.com/Ravynnox/Calliqo/issues/10)

## Objective
Provide secure coach sign-in, organization/first-team onboarding and authorized
team selection through the React application.

## Status
Complete. Acceptance is verified and published in 527d974 with successful CI49124287415. Broader isolation and production work remain separately tracked.

## Dependencies
[AUTH-001 (#9)](https://github.com/Ravynnox/Calliqo/issues/9),
[TECH-003 (#7)](https://github.com/Ravynnox/Calliqo/issues/7).

## Acceptance criteria
- [x] Coaches sign in and select only authorized teams.
- [x] Organizations, memberships, explicit permissions and team ownership are
  enforced for the current creation/list/detail operations.
- [x] Initial subscription entitlements treat authorized teams as subscribed
  without payment integration.
- [x] Critical authentication and authorization paths are tested.
- [x] Real write requests validate input; invalid/malformed fields return 400
  Problem Details with field-specific errors and traceId; contracts are tested.

## Implemented behavior
- Auth0 Universal Login with backend OIDC Code + PKCE, secure HttpOnly cookies,
  CSRF-protected logout and eight-hour absolute application sessions.
- PostgreSQL-backed protected session tickets, expiry cleanup, internal users,
  disabled-user/session-version enforcement and CSRF sign-out-everywhere.
- Verified coaches create an organization and first team in one transaction;
  the server assigns both owner memberships and all identifiers.
- List/detail queries require current explicit team and organization memberships.
  Owner, Coach and Viewer can read assigned teams; organization roles and provider
  Owner claims do not independently grant team access. Inaccessible teams get 404.
- All authorized teams have initial MVP access without billing setup. Email
  verification gates creation, not reads by an already assigned team member.
- React sign-in/session, team list/overview and validated creation form use Router,
  Query, Hook Form, Zod, Tailwind and shadcn. Fresh CSRF tokens, inline server errors,
  pending-submit protection and ambiguous-failure guidance are implemented.
- Local HTTPS5173 proxies authentication/API routes to HTTPS7253 with verified TLS;
  certificate/private-key files remain ignored and provider secrets stay server-side.

## Published evidence
- Backend onboarding: fb4d8fe; CI49033874772 passed both jobs.
- React onboarding: 218cdf795f233b1a236370eada1138d4b99daa07;
  [CI49122824549](https://github.com/Ravynnox/Calliqo/actions/runs/49122824549)
  passed both jobs.
- Final role/entitlement coverage: 527d974572764182ec1d8cead3228319306a4352;
  [CI49124287415](https://github.com/Ravynnox/Calliqo/actions/runs/49124287415)
  passed Frontend checks and Backend checks, verified by GitHub API read-back.
- Local HEAD/origin tracking and live GitHub main matched 527d974; working tree was
  clean before these post-CI completion notes.
- Codex independently ran all 95 backend cases: zero failures/skips. Frontend source
  inventory is 16 cases; owner reported clean frontend build/lint/tests/audit and
  successful real browser login/logout and organization creation. Codex did not
  independently observe the browser or inspect secrets.

## Remaining separate work
- [AUTH-003 (#11)](https://github.com/Ravynnox/Calliqo/issues/11): broader cross-team
  operation and relationship isolation, multi-team behavior and database constraints.
- Future football write permissions must be implemented with their real operations;
  this task does not grant unimplemented write/admin rights.
- Production identity/security-event and key-lifecycle gates, cloud IaC, operational
  readiness, later browser E2E and second-computer verification remain separate.

## Repository references
[Team access](https://github.com/Ravynnox/Calliqo/blob/main/docs/TEAM_ACCESS.md), [development state](https://github.com/Ravynnox/Calliqo/blob/main/docs/DEVELOPMENT_STATE.md),
[testing](https://github.com/Ravynnox/Calliqo/blob/main/docs/TESTING.md), [roadmap](https://github.com/Ravynnox/Calliqo/blob/main/docs/ROADMAP.md).
Detailed historical checkpoint evidence remains in DEVELOPMENT_STATE.md.

Snapshot: 2026-12-13.
