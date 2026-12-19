# AUTH-003 — Team isolation

GitHub issue: [#11](https://github.com/Ravynnox/Calliqo/issues/11)

## Objective
Verify that team boundaries protect reads, writes, and relationships.

## Roadmap status
Acceptance verified locally; owner publication and successful CI remain before completion. Existing #11 remains open; no remote status/body update performed.

## Dependencies
[AUTH-002 (#10)](https://github.com/Ravynnox/Calliqo/issues/10)

## Acceptance criteria
- [x] Integration tests cover unauthorized access with two distinct teams. Published baseline plus owner-reported 104-case checkpoint, published cc0886f with successful CI49127964349.
- [x] Cross-team reads, inserts, updates, deletes, and relationship references are protected for the implemented API. Current read/create/rename/delete caller boundaries and PostgreSQL relationships are covered; owner reports139 backend cases pass. Deletion source/acceptance notes await publication and CI.
- [x] Authorized multi-team users operate within the selected authorized team. Multi-team API case is owner-reported passing and published in cc0886f; CI49127964349 passed both jobs.
- [x] Isolation rules and applicable database constraints are documented in TEAM_ACCESS.md, including the distinction between integrity and HTTP caller authorization.

## Evidence and remaining work
AUTH-002 provides a published baseline with 95 backend cases and successful CI49124287415. First AUTH-003 walkthrough adds three current-API cases: multi-team/sibling isolation, selective membership removal, and foreign-ID creation attempts. These three API cases and six database-boundary cases are present; the owner reports all 104 backend cases pass. Codex reviewed source without rerunning this suite. Owner explicitly chose to keep AUTH-003 open until actual future update/delete endpoints and their isolation tests are implemented; the original CRUD criterion remains.

## Project placement
Walkthrough is owner-approved. Remote Project placement has not been changed; that requires separate authorization.

## Repository context
- [Roadmap](https://github.com/Ravynnox/Calliqo/blob/main/docs/ROADMAP.md)
- [Development state](https://github.com/Ravynnox/Calliqo/blob/main/docs/DEVELOPMENT_STATE.md)
- [Working instructions](https://github.com/Ravynnox/Calliqo/blob/main/AGENTS.md)

Snapshot: 2026-12-19. Local documentation changes must be committed and pushed by the owner before GitHub links reflect them.

## Completion record
Record actual checks, results, remaining gaps, and the owner-created commit/PR links before closing. For historical completed tasks, verify the cited commits and close as completed after import. Do not infer completion from a merged partial scaffold.


## Scope confirmed by owner (2026-12-13)
Keep AUTH-003 open until the real future update/delete endpoints and their isolation
tests are implemented. Preserve all original acceptance criteria. Current API tests
and the upcoming database integrity tests are partial checkpoints, not completion
of authorization for absent operations. Do not close the issue or silently relax
DOM-001's documented dependency. Current API/database checkpoint has owner-reported 104 passing backend cases; published cc0886f and successful CI49127964349 are verified. Reference: docs/TEAM_ACCESS.md.

## API/database checkpoint published and CI verified
OrganizationApiTests adds three current-API cases. OrganizationBoundaryTests adds
six real-PostgreSQL cases: two invalid membership inserts, one invalid relationship
update, two restrictive parent deletes and an unrelated unreferenced-team delete
control. Owner reports104 passing cases after correcting operation-specific SQLSTATE
expectations (23503 insert/update;23001 RESTRICT delete). Constraint names and
fresh-context saved-state checks remain. Codex inspected source/inventory and ran
git diff --check (passed); it did not rerun the104-case suite.
Published cc0886f7265860ac9b767b6bf53e1f70ae2d38a6; workflow49127964349 passed frontend and backend checks, verified by connector read-back. Live issue#11 remains open. Keep issue open for real future update/delete HTTP
caller-authorization tests. These integrity tests do not satisfy that criterion.

Owner approved the team-name editing walkthrough on 2026-12-16. Backend owner-only PUT, validation/CSRF and cross-team update tests come first; React form follows. Deletion
authorization remains separate pending work. No remote issue/Project mutation.
## Team-name update checkpoint started (2026-12-16)
Chat walkthrough provides backend files and19 API cases; expected123 total is not
an execution result. Reuse existing schema/dependencies and test fixture. Owner-only
rule is based on current database team membership, not provider/organization claims.
Only name changes. UI and its tests remain after backend verification; hold feature
commit until end-to-end checkpoint. Keep full CRUD criterion open through deletion.
## Local backend rename checkpoint passing (2026-12-16)
Owner reports tests pass. Inspected source inventory123 includes19 added rename
cases; request/validator/service/DI/endpoint and partial test file are present.
No Codex suite rerun. React implementation/tests/browser verification and owner
publication remain. Expected frontend31 cases is a plan, not a passing result.
Issue remains open and full CRUD criterion unchecked for actual deletion endpoint
authorization. No issue/Project update authorized or performed.

## Team-name feature review (2026-12-19)
API/service/validator, React rename request/form/route and tests are implemented
locally. Owner reports backend suite and browser checks pass. Backend case inventory
is123; Codex did not rerun backend. Codex ran frontend build, lint and31 tests:
all succeeded (three test files). Source/docs are uncommitted; live main remains
cc0886f. Whitespace cleanup needed at OrganizationContracts.cs:17/Program.cs:44,
then owner staged review/commit/push and new CI. Suggested commit: AUTH-003: add
owner-only team name editing (#11). Keep full CRUD checkbox unchecked for actual
deletion endpoint authorization. Live issue#11 verified open; no external writes.

## Team-name editing published / CI verified (2026-12-19)
Published66eb910c0c3a56f306a3884d79b5dbea7fd1a503 includes source/tests/acceptance
documentation. Live main/local HEAD/origin matched. CI50477993378 succeeded for
that SHA; both Backend checks and Frontend checks independently verified success:
https://github.com/Ravynnox/Calliqo/actions/runs/50477993378.
Keep issue open and full CRUD acceptance unchecked for actual deletion HTTP caller
authorization. No issue/Project mutation performed. Two committed blank-line spaces
remain cosmetic cleanup for the next meaningful change. Next proposed deletion
behavior/permission/testing walkthrough awaits owner approval.

## Team-deletion walkthrough approved (2026-12-19)
Owner accepted continuation. Plan real owner-only CSRF-protected DELETE, atomic
selected-team membership/team removal, current-role/cross-team/rollback checks,
then React typed-name confirmation and UI tests. Preserve organization/users/other
teams; existing Restrict FKs remain. No schema/package change. Backend139 expected
(123 baseline +15 new cases +anonymous DELETE row), not implemented/executed yet.
No fake delete endpoints or database-only substitute for caller authorization.
Keep full CRUD acceptance unchecked until actual feature evidence, publication/CI
and final review; no issue/Project writes authorized by walkthrough approval.

2026-12-19 deletion verification blocked: owner test run could not load assembly
under Windows Application Control0x800711C7. Zero tests executed; independent
CodeIntegrity3077/3033 confirms the same policy as earlier incidents. Owner restart/
Docker/build/test retry is next, keeping Smart App Control enabled. Expected139
remains unverified; React deletion and completion/publication remain pending.

## Deletion backend passing / React checkpoint pending (2026-12-19)
Owner reports139 tests pass; source inventory confirmed139 and backend implementation
is present. No Codex backend rerun. Git diff --check passes after owner whitespace
cleanup. React exact-name confirmation, safe204 handling, cache cleanup and15 UI
cases are supplied in chat next; expected frontend46 is not a test result.
Keep full acceptance checkbox open through frontend/browser/acceptance review and
source/docs publication/CI. No external issue/Project mutations authorized or made.

2026-12-19 browser check blocker: development postgres stopped (Compose Exited255),
causing login callback500/Npgsql connection refused during user provisioning.
Owner database startup/readiness and fresh login retry next. Testcontainers139
passing does not prove development Compose availability. Frontend build independently
passed; frontend lint/46 tests and browser deletion remain pending verification.

## Local acceptance verified; publication pending (2026-12-19)
Real rename/delete endpoints and caller-isolation tests now exist, satisfying the
owner's scope choice. Backend139 passing/browser working are owner-reported; source
review/inventory confirm coverage. Codex independently ran frontend build previously,
and lint/46 tests now: all pass (four frontend test files). git diff --check passes.
All criteria are checked locally; issue stays open until source/acceptance docs are
published and new CI succeeds. Proposed owner commit AUTH-003: add owner-only team
deletion (#11). Existing code/docs remain uncommitted at66eb910. No issue/Project
mutation authorized or performed. Each future team-owned feature must extend real
operation isolation tests. DOM-001 remains behind completion/owner approval.
