# AUTH-003 — Team isolation

GitHub issue: [#11](https://github.com/Ravynnox/Calliqo/issues/11)

## Objective
Verify that team boundaries protect reads, writes, and relationships.

## Roadmap status
In progress locally with owner approval on 2026-12-13. Existing #11 remains open; no remote status/body update performed.

## Dependencies
[AUTH-002 (#10)](https://github.com/Ravynnox/Calliqo/issues/10)

## Acceptance criteria
- [x] Integration tests cover unauthorized access with two distinct teams. Published baseline plus owner-reported 104-case checkpoint; current checkpoint publication remains pending.
- [ ] Cross-team reads, inserts, updates, deletes, and relationship references are rejected.
- [x] Authorized multi-team users operate within the selected authorized team. New multi-team API case is present and owner-reported passing; publication pending.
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
DOM-001's documented dependency. Current API/database checkpoint has owner-reported 104 passing backend cases; source inventory confirmed. Publication remains pending. Reference: docs/TEAM_ACCESS.md.

## API/database checkpoint verified locally; publication pending
OrganizationApiTests adds three current-API cases. OrganizationBoundaryTests adds
six real-PostgreSQL cases: two invalid membership inserts, one invalid relationship
update, two restrictive parent deletes and an unrelated unreferenced-team delete
control. Owner reports104 passing cases after correcting operation-specific SQLSTATE
expectations (23503 insert/update;23001 RESTRICT delete). Constraint names and
fresh-context saved-state checks remain. Codex inspected source/inventory and ran
git diff --check (passed); it did not rerun the104-case suite.
Next: owner commit/push tests and documentation, then CI verification. Reference
#11 without closing keywords. Keep issue open for real future update/delete HTTP
caller-authorization tests. These integrity tests do not satisfy that criterion.
