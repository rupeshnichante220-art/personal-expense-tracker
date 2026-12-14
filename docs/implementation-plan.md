| 2 Category (M2) | **Step 2a and 2c built (categories incl. delete-with-reassignment); 2b (expenses, M3) not started.** Backend: 143 unit and 139 integration tests pass (52 new for categories, including concurrency, rollback and database-constraint tests). Frontend: 117 tests pass, `ng build` clean. API exercised through the dev proxy on a real database (defaults at registration, duplicate 409). Not done: browser pass, 360 px and screen-reader checks; the expense-dependent end-to-end cases (T-CAT-52 "Add Expense says create a category first", CAT-AC-12 expense list shows new name) wait for M3 | technical-design.md Section 17, ID-20 to ID-30 |
# Implementation Plan: Personal Expense Tracker

| Field | Value |
|---|---|
| Version | 1.0 (Draft for review) |
| Date | 2026-12-14 |
| Sources | docs/module-breakdown.md (Sections 3 and 4), docs/technical-design.md (Sections 5 and 12), docs/specifications/*, docs/test-cases.md |
| Scope | Development sequence driven by module dependencies. No code. |

**Labels.** **[Confirmed]** taken from an approved document. **[Recommendation]** my suggestion. **[Open]** needs your decision.
Module names (M1 to M5, C1 to C3) and backend module names (Identity, Ledger, Reporting, SharedKernel, Persistence) are those of the module breakdown and technical design.

---

## 1. Summary

**[Recommendation]** Build in this order:

```
Phase 0  Foundation (C1 + project skeleton + CI)
   |
Phase 1  Authentication (M1)                         registration hook stubbed
   |
Phase 2  Category (M2) + Expense (M3), together      completes the registration hook
   |
Phase 3  Spending Analytics Core (C2)
   |
   +---------------------+
Phase 4  Dashboard (M4)    Phase 5  Reports (M5)     independent of each other; team of 1 builds 4 then 5
   +---------------------+
   |
Phase 6  Hardening and release

Web Client Shell (C3) runs alongside every phase, one slice per module.
```

This differs from the simple chain Authentication → Category → Expense → Dashboard → Reports in four ways. Each is explained in Section 2.

1. A **foundation phase** comes first, because every module depends on it.
2. **Category and Expense are built together**, not one after the other, because they depend on each other.
3. A **Spending Analytics Core** is built before Dashboard and Reports, because both use it.
4. **Dashboard and Reports are not sequential.** They do not depend on each other.

---

## 2. Dependency Analysis

### 2.1 What depends on what

| Module | Needs (must exist first) | Why |
|---|---|---|
| C1 Platform | nothing | Money type, timezone rule, error format, constraints, logging. All modules use it. |
| M1 Authentication | C1 | Persistence, config, error format, rate limiting. |
| M2 Category | M1, C1 | Needs the authenticated user for ownership (BR-04). |
| M3 Expense | M1, M2, C1 | Needs the user, and needs categories to validate and attach. |
| C2 Analytics Core | M2, M3, C1 | Reads categories and expenses. Needs real data shapes. |
| M4 Dashboard | M1, C2, C1 | Read-only consumer of C2. |
| M5 Reports | M1, C2, C1 | Read-only consumer of C2. |
| C3 Web Client Shell | all, per screen | Each screen needs its backend endpoints. |

### 2.2 Why the simple chain needs adjusting

1. **C1 has no upstream dependency and everything depends on it.** **[Confirmed]** (module breakdown, finding 5). Money as exact decimals, the Asia/Kolkata rule, the error format and the database constraints are expensive to retrofit. Building them first is cheaper than changing them later.

2. **M2 and M3 depend on each other (circular).** **[Confirmed]** (module breakdown, finding 1).
   - M3 needs M2 to check that a category belongs to the user.
   - M2 needs M3 to reassign expenses when a category is deleted (FR-03.6), and that must be one atomic operation (AC-09).
   - Building M2 fully, then M3, would leave the delete-with-reassignment rule untestable until later, and it would be reworked.
   - **[Recommendation]** Split Phase 2 internally: categories CRUD without delete first, then expenses, then delete-with-reassignment last. Both modules are still delivered and accepted together (Section 3, Phase 2).

3. **M1 depends on M2 at registration.** **[Confirmed]** (finding 2). Registration and default categories must succeed or fail together (FR-01.7). The design already provides the seam: `ICategoryProvisioning` is declared in SharedKernel and implemented in Ledger (technical design, 5.3). **[Recommendation]** In Phase 1 register with a stub that creates no categories. In Phase 2 swap in the real implementation. The registration test for default categories is then written in Phase 2, not Phase 1.

4. **C2 should exist before M4 and M5.** **[Confirmed]** (finding 6, risk R-3). Both modules compute totals, category splits and monthly buckets. One shared implementation, tested once, keeps AC-20 (report totals agree) and AC-15/AC-16 (month boundaries) true by construction.

5. **M4 and M5 are independent of each other.** They only read data. **[Recommendation]** Start M4 first because it is smaller and proves C2. M5 (filters, paging) can start as soon as C2 is accepted, by a second developer if available.

### 2.3 What can be built in parallel

| Parallel work | Condition |
|---|---|
| Angular project, layout, routing, design tokens, shared UI, HTTP interceptor | Can start in Phase 0. Needs no backend. |
| Login and registration screens | Start once the M1 API contract is fixed, before the API is finished (contract is in the specification). |
| Test data seeding tool (many users, many expenses, month edges) | Start in Phase 2, needed by Phases 3 to 5. |
| Dashboard and Reports | After C2 is accepted. |
| Frontend and backend of the same module | Once the contract in the specification is agreed. |

---

## 3. Phases

Each phase lists work, deliverables, and an exit gate. **[Recommendation]** Do not start a phase until the previous exit gate is met, except for the parallel items above.

### Phase 0. Foundation (C1)

| Item | Detail |
|---|---|
| Depends on | Nothing |
| Backend work | Solution layout (Api, Identity, Ledger, Reporting, SharedKernel, Persistence; unit, integration, concurrency tests). `Money`, `IClock` with the Asia/Kolkata month and day helper, `AppError` and error codes, global exception handler, correlation id, structured logging without secrets, security headers, configuration from environment variables. |
| Database work | PostgreSQL connection, `AppDbContext`, migration pipeline, `DbExceptionTranslator` (constraint name to application error). The tables for later modules are added with their own phase, not all at once. |
| Frontend work | Angular workspace, routing skeleton, Tailwind, HTTP interceptor skeleton, global error handler, layout shell (C3 start). |
| Delivery work | GitHub Actions: build, unit tests, integration tests with a PostgreSQL container, lint, vulnerability scan. Local development proxy for `/api`. |
| Tests | Money parsing and formatting, month-window and date-boundary tests with a fake clock, error-shape test, architecture test that enforces the layering rules (technical design, 5.3). |
| Exit gate | CI is green on an empty app. A health endpoint responds. The architecture test fails when a layering rule is broken. Month-boundary tests pass for the first and last day and the midnight edge in IST. |

### Phase 1. Authentication (M1)

| Item | Detail |
|---|---|
| Depends on | Phase 0 |
| Backend work | Users and sessions tables. Registration, login, refresh, logout. Password hashing, token service, session check on each protected request, login throttling and rate limiting, `ICurrentUser`. Registration calls `ICategoryProvisioning` through a **stub**. |
| Frontend work | Landing page, registration and login screens, auth guard, `RefreshCoordinator`, redirect to the landing page on logout, session restore on reload. |
| Why before everything else | Every later module takes its user from here. Ownership checks (BR-04) cannot be written or tested without it. |
| Tests | Authentication specification Section 12: registration, login, tokens, refresh race, logout, enforcement. Hashes never appear in responses (AC-03). Immediate logout (AC-05). |
| Exit gate | Authentication acceptance criteria met, except the default-category criterion, which moves to Phase 2. A test-only protected endpoint returns 401 without a valid session and the user id comes only from the token. |

### Phase 2. Category (M2) and Expense (M3) together

| Item | Detail |
|---|---|
| Depends on | Phase 1 |
| Step 2a: Categories without delete | Category table with per-user name uniqueness. List, create, rename. Real `ICategoryProvisioning` implementation replaces the stub, so registration creates default categories atomically (FR-01.7). |
| Step 2b: Expenses | Expense table with the composite foreign key that forces the category owner to equal the expense owner (G-9, NFR-06). Create, view, edit, delete, list with sort and paging, idempotency key handling (technical design, Ledger). Category ownership validation against M2. |
| Step 2c: Delete with reassignment | Atomic category delete: with no expenses, delete; with expenses, reassign to the chosen category in one transaction (AC-09); blocked cases and the zero-category case (FR-03.9). Needs 2a and 2b, so it comes last. |
| Frontend work | Category screen, expense list and form, delete-with-reassignment dialog. |
| Tests | Category and expense specifications Section 12. Cross-user access tests on every endpoint (AC-13). Constraint tests (AC-23): amount greater than zero, owner match. Concurrency tests: parallel category delete and expense create, duplicate create retry. Rollback on injected failure. Registration with default categories fails and succeeds as one unit. |
| Exit gate | M2 and M3 acceptance criteria met. No data in one user's account can be read or changed by another user, proven by tests. Seeding tool exists and can produce at least the data volume used for the performance target (NFR-02). |

### Phase 3. Spending Analytics Core (C2)

| Item | Detail |
|---|---|
| Depends on | Phase 2 |
| Work | Shared query and window code: month windows, totals, category splits, six-month buckets with zero-fill, rounding rule. No screens. Exposed internally only, or through the first dashboard endpoint. |
| Why a separate phase | It holds the highest-risk calculations. Testing them once, against seeded data, protects both M4 and M5. |
| Tests | Boundary tests: first and last instant of a month, midnight in IST, 29 February, December to January. Empty data. One-expense data. Tie behaviour (Q-11, closed). Query plan or timing check with seeded volume (AC-24). |
| Exit gate | Calculation tests pass. Indexes meet the performance target on seeded data. |

### Phase 4. Dashboard (M4)

| Item | Detail |
|---|---|
| Depends on | Phase 3 |
| Work | Dashboard endpoint(s) and the screen: current month total, top category, recent expenses, monthly bar chart, category pie chart, empty-state handling. |
| Tests | Dashboard specification Section 12. Totals equal the sum of the listed expenses. A user with no data. A new expense appears in the next load. |
| Exit gate | Dashboard acceptance criteria met on desktop and mobile widths. |

### Phase 5. Reports (M5)

| Item | Detail |
|---|---|
| Depends on | Phase 3 (can overlap Phase 4) |
| Work | Report endpoint with date range, category filter, paging (page size 20), range-limit validation, totals. Report screen with filters and chart. |
| Tests | Expense-reports specification Section 12. AC-20: report totals equal dashboard totals for the same period. Filter combinations. Range limit boundary. Empty result. |
| Exit gate | Report acceptance criteria met. Dashboard and report totals agree on a shared seeded data set. |

### Phase 6. Hardening and release

| Item | Detail |
|---|---|
| Depends on | Phases 4 and 5 |
| Work | Full regression of test-cases.md. Security checks against the technical design Section 11 (headers, rate limits, token handling, no secrets in the client). Accessibility and responsive pass on every screen. Performance run at seeded volume. Backup, restore and migration rollback rehearsal. Deployment configuration (open item Q-22). |
| Exit gate | All acceptance criteria from the SRS and specifications are verified with test evidence. No open critical or high defects. Deployment runbook exists. |

---

## 4. Summary Table

| Phase | Module | Depends on | Can overlap with |
|---|---|---|---|
| 0 | C1 Foundation, project skeleton, CI | none | Angular skeleton |
| 1 | M1 Authentication | 0 | Login and registration screens |
| 2 | M2 Category + M3 Expense | 1 | Seeding tool, screens |
| 3 | C2 Analytics Core | 2 | Dashboard and report screen mock-ups |
| 4 | M4 Dashboard | 3 | Phase 5 |
| 5 | M5 Reports | 3 | Phase 4 |
| 6 | Hardening and release | 4, 5 | none |
| Ongoing | C3 Web Client Shell | per screen | all |

---

## 5. Risks to the Sequence

| Risk | Effect | Mitigation |
|---|---|---|
| Registration hook left as a stub | Users could exist with no default categories | Phase 2 exit gate includes the registration test. Remove the stub in the same phase it is replaced. |
| Delete-with-reassignment built before both modules are ready | Rework | Step 2c comes last in Phase 2. |
| Month and timezone logic written separately in Dashboard and Reports | Totals disagree (R-3, AC-20) | C2 is built first and both modules must call it. The architecture test blocks direct duplication of window code where practical. |
| Ownership checks added late | Cross-user data leak (R-2) | Cross-user tests are part of each phase's exit gate, not left for Phase 6. |
| Performance discovered late | Index and query rework | Seeding tool in Phase 2; performance check in Phase 3, before screens exist. |
| Frontend waits for backend | Idle time | Work against the contracts in the specifications; use the parallel items in Section 2.3. |

---

## 6. Assumptions and Open Items

| # | Type | Item |
|---|---|---|
| 1 | **[Assumption]** | Phases are sequenced by dependency only. No durations or team size are given, so no dates are proposed. |
| 2 | **[Recommendation]** | Release only after Phase 6, as one first version. If an earlier usable release is wanted, Phase 2 is the earliest point at which a user can register, create categories and record expenses. |
| 3 | **[Confirmed]** | Team size is 1. The phases run strictly in order, Phase 4 then Phase 5, and one person does both backend and frontend (see Section 7). |
| 4 | **[Open]** | Hosting and deployment (Q-22) is not decided. It blocks only Phase 6 and the shape of the CI deploy step. |
| 5 | **[Confirmed]** | M2 and M3 are delivered as one combined phase (Phase 2), accepted together. They remain two modules in code, sharing the delete-with-reassignment interface. |

---

## 7. Working Approach for a Single Developer

**[Confirmed]** Team size is 1, and Category and Expense are one combined phase. The parallel options in Section 2.3 therefore become a sequence. **[Recommendation]**

| Topic | Approach |
|---|---|
| Order | Strictly Phase 0 to Phase 6. Phase 4 (Dashboard) before Phase 5 (Reports), because Dashboard is smaller and proves C2 first. |
| Vertical slices | Within each phase, finish the backend and its tests, then the Angular screens, then move on. One person cannot return cheaply to unfinished screens. |
| Phase 0 | Backend foundation and CI first. Keep the Angular skeleton minimal (workspace, routing, interceptor stub). Add layout and design tokens as the first screens need them. |
| Phase 2 | Keep the internal order 2a, 2b, 2c. Treat 2c (delete with reassignment) as the exit test of the phase. Commit after each step as a clean checkpoint. |
| Seeding tool | Build at the end of Phase 2, because Phases 3 to 5 depend on it. |
| Work in progress | One phase open at a time. A phase closes only when its exit gate is met with test evidence. |
| Review | With no second reviewer, rely on the exit gates, the architecture test and CI. Run a code review before closing Phases 2, 3 and 6, where the highest risk sits (ownership, atomicity, calculations). |

---

## 8. Status

| Phase | Status | Evidence |
|---|---|---|
| 0 Foundation | **Partial.** Built only what Authentication needs: SharedKernel (clock, errors, `Result`), Persistence (`AppDbContext`, DB error translation, retry), error handling, security headers, correlation id, structured logging, health endpoints, layering test. **Not yet:** Money type, IST month windows, GitHub Actions CI | See technical-design.md Section 17 |
| 1 Authentication | **Backend done and verified; Angular slice built and unit-tested; browser run pending.** 120 unit and 87 integration tests pass against real PostgreSQL; migration `InitialIdentity` created and applied; API smoke-tested over HTTP | Unit tests: `backend/tests/ExpenseTracker.UnitTests`; integration tests: `backend/tests/ExpenseTracker.IntegrationTests` |

Phase 1: backend and Angular slice built and unit-tested. The sign-in, refresh and API calls through the Angular dev proxy were exercised against a real database on 2026-12-14 (register 201, refresh 200 with the Origin check). Not done: a browser pass, a 360 px visual check and a screen-reader check. Phase 1 stays "implemented, manual UI pass pending".
