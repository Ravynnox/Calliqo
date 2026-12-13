# Current team access and MVP entitlements

Task: AUTH-002 ([#10](https://github.com/Ravynnox/Calliqo/issues/10)).
Reviewed 2026-12-13 against published 218cdf7. This documents current operations;
it does not grant permissions for endpoints that have not been implemented.

## Enforced behavior

| Caller | Current operation | Result |
|---|---|---|
| Anonymous | Organization creation, CSRF token, team list/detail | 401 |
| Signed in, email unverified | Create organization and first team | 403 |
| Signed in, email verified | Create organization and first team | 201; caller becomes both owners |
| Organization member plus explicit team Owner membership | Read assigned team | Allowed |
| Organization member plus explicit team Coach membership | Read assigned team | Allowed |
| Organization member plus explicit team Viewer membership | Read assigned team | Allowed |
| Organization Owner/Administrator/Member without team membership | Read that team | Omitted from list; detail 404 |
| Any caller-supplied/provider role without team membership | Read that team | No grant; same membership filter |
| Assigned member whose email is unverified | Read assigned team | Allowed; verification gates creation |

Team list/detail read current PostgreSQL membership and role records on each
request. The selected team ID, user claims and UI controls do not grant membership.
Both explicit team membership and matching organization membership are required.
Organization roles do not automatically confer football-data access to every team.
Missing/inaccessible IDs share a 404 result. Session validation additionally checks
the enabled internal user and session version. Removal/role changes are evaluated
from database data rather than trusted from a cached team-role claim.

Current role read checks live in
server/Calliqo.Api/Modules/Organizations/Application/OrganizationOnboarding.cs.
Creation ownership and composite membership keys/foreign keys are already present.
Future football writes and membership-management operations must define and enforce
their own permission rules when introduced; read access alone is not write access.

## MVP entitlement rule

All teams the caller is authorized to access are treated as subscribed for the
initial release. No payment, checkout, subscription record or provider billing API
is required for current creation/list/detail. This is the AUTH-002 acceptance
assumption, not a paid subscription or a universal permission grant. Membership
and role checks continue to apply. Future billing or tier restrictions require a
separate reviewed change; do not invent payment gates for this checkpoint.

## Verification

Published organization API tests cover server-owned memberships, two-coach read
isolation, revoked team membership, validation and CSRF. Published frontend tests
cover session/team/form behavior with mocked HTTP; owner reports real creation.
Previous published backend baseline was 88 cases; CI 49122824549 passed both jobs.

Seven additional real-PostgreSQL API cases are implemented in OrganizationApiTests:
four assigned-member cases (Owner, Coach, Viewer, and unverified Viewer) and three
organization-only cases (Owner/Administrator/Member with a provider Owner claim).
Assigned members access list/detail without billing setup; organization-only
members cannot access team data. Codex ran all 95 backend cases successfully on
2026-12-13: zero failures/skips. Initial sandbox access restrictions required an
approved outside-sandbox rerun; no source or security-policy changes were made.
New tests/docs publication and CI remain pending. Full AUTH-003 operation/
relationship isolation remains separate work; these cases alone do not finish it.
