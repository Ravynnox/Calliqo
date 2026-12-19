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
Final tests/docs are published in 527d974; CI49124287415 passed both frontend and backend jobs. Full AUTH-003 operation/
relationship isolation remains separate work; these cases alone do not finish it.

## AUTH-003 current API/database checkpoint (2026-12-13)
Owner reports104 backend cases pass. Source inventory confirmed:95 published cases
plus three current-API cases and six database-boundary cases. Codex reviewed source
without independently rerunning the104-case suite. These additions are published in cc0886f with successful CI49127964349.

API cases cover assigned multi-team selection across/within organizations, hidden
siblings/other teams, selective membership removal and foreign-ID creation attempts
that preserve original records and ownership.

| Database rule exercised | Expected behavior |
|---|---|
| Membership organization/team tuple must match its team | Invalid insert rejected:23503 |
| Membership organization/user tuple must match organization membership | Invalid insert rejected:23503 |
| Changing membership organization while retaining an incompatible team | Update rejected:23503 |
| Deleting a team referenced by membership | RESTRICT rejection:23001 |
| Deleting organization membership referenced by team membership | RESTRICT rejection:23001 |
| Deleting an unrelated team with no memberships | Succeeds; original membership/parents preserved |

Tests assert the named migration constraints and reload original persisted state
in fresh contexts. Initial two failures were incorrect test SQLSTATE expectations;
subsequent owner-reported104-case run passes with operation-specific codes.

Foreign keys enforce relational consistency; they do not authorize HTTP callers
or constrain arbitrary privileged direct SQL. Owner explicitly requires AUTH-003
to remain open until real future update/delete endpoints and their authorization
tests exist. Preserve that open criterion and the recorded DOM-001 dependency.
Publication cc0886f and CI49127964349 success are verified; future HTTP write authorization remains pending.

References:
- https://www.postgresql.org/docs/18/ddl-constraints.html
- https://www.postgresql.org/docs/18/errcodes-appendix.html
- https://learn.microsoft.com/en-us/ef/core/saving/cascade-delete

## Team-name editing (implemented locally; reviewed 2026-12-19)
PUT /api/v1/teams/{teamId}/name authorizes current explicit team Owners with
matching organization membership. Owner ->200; current Coach/Viewer ->403;
missing/inaccessible team ->404; anonymous ->401. Provider/organization roles
alone grant no permission. CSRF and name validation are required. Only Name
changes; IDs, organization and memberships remain. The SQL UPDATE includes
current caller Owner/membership predicates. Valid assigned Owners have no extra
email-verification gate; verification still gates organization creation.
Concurrent valid renames use last-write-wins. React hides owner controls from
other roles, blocks direct-route editing and handles later403/404; API permission
checks remain authoritative. Owner reports browser flow works. Backend123 passing
is owner-reported; Codex independently ran frontend build/lint/31 tests, all passed.
Publication/CI pending. AUTH-003 remains open for actual deletion authorization.

## Team deletion (implemented locally; acceptance reviewed 2026-12-19)
Current explicit team Owner with matching organization membership may DELETE the
selected team with valid CSRF. Current Coach/Viewer403; missing/inaccessible/removed
membership404; anonymous401. Organization/provider roles alone grant no permission.
No additional email-verification gate. Selected-team memberships and team are removed
in one Serializable transaction containing the access check. Preserve organization,
organization memberships, users/sessions and all sibling/foreign teams. Deleting the
last team retains its organization. Existing Restrict FKs remain; future dependent
football records block deletion until separately approved retention behavior exists.
Known constraint/concurrency conflicts409 and unexpected failures roll back membership
removal. Conflict mapping covers known SQLSTATEs through provider exception wrappers;
no automatic destructive retry. Injected tests prove rollback/error mapping, not
actual concurrent races or future football FK behavior.
React owner-only controls/direct-route guard require exact case-sensitive team-name
confirmation. API ownership/CSRF remain authoritative.400 allows deliberate retry
with fresh CSRF;401 returns to sign-in;403/404 remove controls;409/network/unexpected
success require refresh and cleared confirmation before another attempt. Success
handles empty204, cleans user-scoped caches and preserves a route the user already
navigated to. Other-team keys are retained. Frontend build/lint/46 cases independently
passed; backend139 and working browser are owner-reported. Source/docs publication
and CI remain. Current-operation AUTH-003 acceptance is verified locally; every future
team-owned operation must carry its own authorization/isolation tests.
