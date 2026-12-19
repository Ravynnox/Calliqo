# AUTH-003 — Team isolation

GitHub issue: [#11](https://github.com/Ravynnox/Calliqo/issues/11)

## Objective
Verify that team boundaries protect reads, writes, and relationships.

## Roadmap status
In progress locally with owner approval on 2026-12-13. Existing #11 remains open; no remote status/body update performed.

## Dependencies
[AUTH-002 (#10)](https://github.com/Ravynnox/Calliqo/issues/10)

## Acceptance criteria
- [x] Integration tests cover unauthorized access with two distinct teams. Published baseline plus owner-reported 104-case checkpoint, published cc0886f with successful CI49127964349.
- [ ] Cross-team reads, inserts, updates, deletes, and relationship references are rejected.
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

Snapshot: 2026-12-13. Local documentation changes must be committed and pushed by the owner before GitHub links reflect them.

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
