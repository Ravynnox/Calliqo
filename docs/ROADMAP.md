# Roadmap

Statuses: Planned, In progress, Complete.
Complete requires verified acceptance criteria and committed documentation.

| Task | Dependency | Deliverable / acceptance | Status | Issue |
|---|---|---|---|---|
| FND-001 Foundation review | None | Approve MVP and architectural direction | Complete | [#1](https://github.com/Ravynnox/Calliqo/issues/1) |
| FND-002 Repository memory | FND-001 | Approved instructions and state documents committed | Complete | [#2](https://github.com/Ravynnox/Calliqo/issues/2) |
| FND-003 Two-computer setup | FND-002 | Document tools; both computers retrieve matching commit | In progress | [#3](https://github.com/Ravynnox/Calliqo/issues/3) |
| FND-004 GitHub work tracking | FND-002 | Publish roadmap issues, configure Project board, link issue IDs, document commit/PR workflow, and verify | Complete | [#4](https://github.com/Ravynnox/Calliqo/issues/4) |
| TECH-001 Application scaffolds | FND-003 (second-computer verification pending; local setup proceeding) | Frontend/backend build and baseline checks pass | Complete | [#5](https://github.com/Ravynnox/Calliqo/issues/5) |
| TECH-002 API/database connection | TECH-001 | Compose startup, migrations, health and persistence verified | Complete | [#6](https://github.com/Ravynnox/Calliqo/issues/6) |
| TECH-003 API conventions and CI | TECH-002 | Versioned API, OpenAPI, errors and CI checks; request-validation demonstration transferred to AUTH-002 | Complete | [#7](https://github.com/Ravynnox/Calliqo/issues/7) |
| OBS-001 Baseline telemetry | TECH-003 | Correlated request logs, metrics and traces verified | Complete | [#8](https://github.com/Ravynnox/Calliqo/issues/8) |
| AUTH-001 Identity decision | FND-001 | Accepted identity ADR | Complete | [#9](https://github.com/Ravynnox/Calliqo/issues/9) |
| AUTH-002 Sign-in and teams | AUTH-001, TECH-003 | Memberships, permissions and initial entitlements work; real request validation and error contracts tested | Complete | [#10](https://github.com/Ravynnox/Calliqo/issues/10) |
| AUTH-003 Team isolation | AUTH-002 | Unauthorized reads, writes and relationships rejected | In progress | [#11](https://github.com/Ravynnox/Calliqo/issues/11) |
| DOM-001 Football domain | AUTH-003 | Formats, rules, seasons and rosters validated | Planned | [#12](https://github.com/Ravynnox/Calliqo/issues/12) |
| PLAY-001 Structured play contract | DOM-001 | Versioned schema and round-trip tests | Planned | [#13](https://github.com/Ravynnox/Calliqo/issues/13) |
| PLAY-002 Playbook persistence | PLAY-001 | Save/reopen, duplication and stale-update protection | Planned | [#14](https://github.com/Ravynnox/Calliqo/issues/14) |
| EDIT-001 Renderer evaluation | PLAY-001 | Device comparison and accepted renderer ADR | Planned | [#15](https://github.com/Ravynnox/Calliqo/issues/15) |
| EDIT-002 Interactive editor | EDIT-001, PLAY-002 | Placement, routes, assignments, undo/redo and persistence | Planned | [#16](https://github.com/Ravynnox/Calliqo/issues/16) |
| GAME-001 Event contract | PLAY-001 | Attribution, ordering, retries and correction rules | Planned | [#17](https://github.com/Ravynnox/Calliqo/issues/17) |
| GAME-002 Game-day workflow | GAME-001, EDIT-002 | Record/retry events without duplication | Planned | [#18](https://github.com/Ravynnox/Calliqo/issues/18) |
| GAME-003 Corrections/statistics | GAME-002 | Audited corrections and verified derived statistics | Planned | [#19](https://github.com/Ravynnox/Calliqo/issues/19) |
| CLOUD-001 Hosting/IaC decision | TECH-003 | Provider, costs, tooling and telemetry ADR | Planned | [#20](https://github.com/Ravynnox/Calliqo/issues/20) |
| INFRA-001 Cloud development | CLOUD-001, OBS-001 | IaC provisions environment; recreation verified | Planned | [#21](https://github.com/Ravynnox/Calliqo/issues/21) |
| OBS-002 Grafana and alerts | INFRA-001 | Dashboards and controlled-failure alert test | Planned | [#22](https://github.com/Ravynnox/Calliqo/issues/22) |
| INFRA-002 Production/recovery | INFRA-001 | Production IaC, deployment, migrations and restore verification | Planned | [#23](https://github.com/Ravynnox/Calliqo/issues/23) |
| REL-001 MVP verification | GAME-003, OBS-002, INFRA-002 | End-to-end, isolation, device and operational criteria pass | Planned | [#24](https://github.com/Ravynnox/Calliqo/issues/24) |

FND-002 evidence: foundation commit 4b9bb9f and handoff commit 3a5d1e5.
Live GitHub main matched local main at 3a5d1e5 on 2026-11-01.
FND-003 verification and its documentation commit remain outstanding.

Later phases: image import, scouting, recommendations, and commercial
enhancements. Detailed scope requires approval before implementation.

## GitHub tracking
The owner approved FND-004 before resuming TECH-001 version pinning.
See [work tracking](WORK_TRACKING.md) for the issue/body snapshot index,
publication procedure, Project statuses, and commit/PR conventions.
All 24 roadmap tasks have published GitHub issues linked above.
Project: [Calliqo Development](https://github.com/users/Ravynnox/projects/2).
Tracking documentation is published in d01167c. Workflow board columns are
verified as grouped by Status (verticalGroupByFields). FND-004 is complete;
TECH-001 is complete at published checkpoint c06c03d; baseline checks passed.
TECH-002 (#6) is complete at published checkpoint 05e1abd. TECH-003 (#7)
begins with API error conventions; owner controls code and CI changes.

TECH-003 completion evidence: published a77b651b655bc3301e8b77549b3c77ec179efe42
and [successful CI run](https://github.com/Ravynnox/Calliqo/actions/runs/41551585014).
Both jobs passed; one frontend test and four backend tests passed. Request
validation remains explicitly tracked under AUTH-002. OBS-001 is the next
proposed task and requires owner approval.

Owner approved OBS-001 on 2026-11-02. First checkpoint is local LGTM startup
from docs/OBSERVABILITY_SETUP.md; instrumentation/export verification remains
pending. No implementation is claimed by the prepared walkthrough.

## Latest verified checkpoint — 2026-11-06
OBS-001 is complete at published faddf7db0f72b49432fe872594142c640411a48e.
[CI run 41898883349](https://github.com/Ravynnox/Calliqo/actions/runs/41898883349)
passed both jobs: one frontend test, six backend tests, zero backend build
warnings/errors. Owner reported manual telemetry/failure/recovery/privacy
checks passed. Earlier startup/pending notes above are historical.
FND-003 remains deferred; AUTH-001 is the current task.

AUTH-001 started with owner approval on 2026-11-06. Managed sign-in and public
coach signup are owner preferences. Provider/design approval is recorded below;
decision publication remains pending.

AUTH-001 decision accepted on 2026-11-06: Auth0 Universal Login, backend OIDC
with secure app cookies and app-owned team authorization. ADR-002 is accepted;
owner publication remains before completion. AUTH-002 is not started.

AUTH-001 acceptance complete: decision/docs published in 217b049; live GitHub main verified on 2026-11-06. Issue closure/Project Done pending authorized updates. AUTH-002 is proposed next, awaiting owner approval.

2026-11-27: AUTH-002 walkthrough approved; initial provider setup pending owner completion. AUTH-001 tracking closure requested after re-verifying published 217b049.

2026-12-13 AUTH-002 acceptance checkpoint: sign-in/React onboarding is published
in 218cdf7 (successful CI49122824549). Final current-operation role/entitlement
coverage is locally verified: Codex ran 95 backend cases, all passed. Owner commit/
push of new tests and acceptance docs plus CI/authorized tracking wrap-up remain.
Keep status In progress until publication; AUTH-003 remains Planned.
2026-12-13 final AUTH-002 evidence is now published in 527d974. CI49124287415 passed
both jobs. All current criteria are verified and acceptance documentation is
committed. Remote issue/Project closure is ready but awaits explicit authorization;
AUTH-003 remains Planned. Post-CI notes can join the next meaningful owner commit.
AUTH-002 completed 2026-12-13 at published 527d974 with successful CI49124287415.
Issue #10 body refreshed and closed/completed; existing Project card Done verified
after owner authorization. AUTH-003 is the next proposed task, awaiting owner
approval. Current source/acceptance docs are committed; post-closure notes may join
the next meaningful owner commit without a separate status-only commit cycle.
AUTH-003 owner-approved 2026-12-13. First checkpoint extends current API isolation
coverage; database-boundary cases follow. Original CRUD acceptance remains until
owner answers the scope question about testing future writes with their real
features. No new implementation/test result or remote Project status is claimed.
AUTH-003 scope choice confirmed: owner wants it kept open until real future update/
delete endpoints and isolation tests exist. Preserve original acceptance. Current
API/database checks are partial progress; DOM-001 dependency is not implicitly
changed. Resolve subsequent feature sequencing explicitly before dependent work.
AUTH-003 partial checkpoint (2026-12-13): owner reports104 backend cases pass;
three API and six PostgreSQL boundary cases inspected. Source/test/docs publication
and new CI pending. Keep In progress and preserve original future write criterion;
this checkpoint does not complete AUTH-003 or waive DOM-001's dependency.
AUTH-003 partial checkpoint published in cc0886f (2026-12-13); CI49127964349 passed
both jobs. Keep In progress/open for real endpoint update/delete authorization
per owner instruction. Next proposed work is owner-only team-name editing with
cross-team update tests; owner continuation remains before its walkthrough.
2026-12-16 AUTH-003 rename update: backend endpoint and19 new cases implemented
locally; owner reports passing suite, inspected inventory123. React form/tests
walkthrough follows within this approved feature. End-to-end browser check and
publication pending. Actual deletion authorization remains before full completion.

2026-12-19 team-name editing checkpoint: backend/API and React implementation are
present locally. Owner reports browser behavior and backend tests pass (123-case
inventory). Codex independently ran frontend build/lint/31 tests: all passed.
Two blank source lines still have trailing spaces; owner cleanup/publication and
new CI remain. AUTH-003 stays open for actual deletion HTTP authorization.

2026-12-19 rename checkpoint published in66eb910c0c3a56f306a3884d79b5dbea7fd1a503.
CI50477993378 passed both backend and frontend checks for the exact published SHA.
Keep AUTH-003 In progress for actual deletion endpoint authorization. Next proposed
walkthrough defines deletion behavior/permissions and isolation tests, pending owner
approval. DOM-001 dependency is unchanged; post-CI notes join next meaningful commit.

2026-12-19 owner approved the team-deletion walkthrough within AUTH-003. Backend
transactional owner-only DELETE and isolation/rollback cases first; React typed-name
confirmation/tests follow. Expected backend139 is pending implementation/run.
Keep AUTH-003 open until full feature validation/docs publication/CI and acceptance
review. DOM-001 dependency unchanged; no new implementation/completion claimed.

2026-12-19 deletion backend139 cases are owner-reported passing; inspected inventory
matches. Prior Application Control test block no longer blocks this reported run;
root cause is unproven. React confirmation/API/cache/UI tests walkthrough continues
within the approved feature. Expected frontend46 remains pending; owner browser,
full acceptance review, docs/source publication and CI remain before completion.

2026-12-19 AUTH-003 local acceptance verified for implemented operations: real
owner-only update/deletion and API/DB isolation cases exist. Backend139 passing and
browser working are owner-reported; frontend build/lint/46 tests independently pass.
All local work-item criteria are checked with evidence. Keep In progress until owner
source/docs commit/push and new CI. Issue/Project wrap-up requires authorization.
DOM-001 remains next proposed development task after completion and owner approval.
