# Module Breakdown: Personal Expense Tracker

| Field | Value |
|---|---|
| Version | 1.0 (Draft for review) |
| Date | 2026-12-14 |
| Source | docs/requirements.md (SRS v1.5) |
| Role | Solution Analyst |
| Scope of this document | Functional decomposition only. No design, schema, API, or code. |

**Labels.** **[Confirmed]** taken from the SRS as confirmed. **[Assumption]** SRS assumption carried forward, still unconfirmed. **[Recommendation]** my suggestion. **[Open]** unresolved SRS question (Q-numbers refer to SRS Section 12).
Requirement IDs (FR, NFR, BR, AC, UC, A, C, R, Q) are those of the SRS.

---

## 1. Decomposition Approach

**[Confirmed]** The SRS defines five business modules, M1 to M5 (SRS Section 8). This document keeps them unchanged so both documents trace one to one.

**[Recommendation]** The SRS also contains requirements that belong to no single business module: database constraints (NFR-06), timezone and money handling (A-3, BR-12, BR-14), a consistent error format, and responsive UI (NFR-04). Left unassigned, they would be implemented inconsistently. I therefore add three **cross-cutting modules** (C1 to C3). They are not new features and add no scope.

| Module | Type | Name |
|---|---|---|
| M1 | Business (SRS) | Authentication and Access Control |
| M2 | Business (SRS) | Category Management |
| M3 | Business (SRS) | Expense Management |
| M4 | Business (SRS) | Dashboard |
| M5 | Business (SRS) | Reports |
| C1 | Cross-cutting (added) | Platform and Data Integrity |
| C2 | Cross-cutting (added) | Spending Analytics Core |
| C3 | Cross-cutting (added) | Web Client Shell |

**Why C2 exists.** M4 and M5 both compute totals, category splits, and monthly buckets from the same expense data. AC-20 requires report totals to agree, and AC-15/AC-16 require exact month boundaries. Defining the calculation once avoids two modules drifting apart (risk R-3).

---

## 2. Module Details

### M1. Authentication and Access Control

| Item | Detail |
|---|---|
| **Objective** | Let visitors create an account and sign in, let users sign out, and guarantee every protected request is tied to exactly one authenticated user (BO-6). |
| **Functional responsibilities** | 1. Register with Full Name, Email, Password, Confirm Password; all mandatory (FR-01.1).<br>2. Validate email format and uniqueness (FR-01.2, BR-01).<br>3. Validate password: 8 to 128 characters, at least one letter and one number, symbols not required; confirmation must match (FR-01.3, FR-01.4, BR-15).<br>4. Store passwords only as salted adaptive hashes (FR-01.5, BR-02).<br>5. Log the user in automatically after registration and send them to the dashboard (FR-01.6, BR-20).<br>6. Trigger creation of the seven default categories at registration (FR-01.7, via M2).<br>7. Log in with email and password; generic error on failure (FR-02.1, FR-02.2).<br>8. Issue and verify JWTs with a **60-minute lifetime [Confirmed Q-04]**, and renew them with a refresh token so the user stays signed in **[Confirmed Q-04]**; reject missing, malformed, expired, or tampered tokens with 401 (BR-18, AC-31).<br>9. Log out so the old credential stops working, and send the user to the **home screen [Confirmed Q-04]** (FR-02.4, AC-05).<br>10. Resolve the current user identity for every protected request and expose it to other modules (FR-02.3, FR-02.5).<br>11. Warn the user at registration that the password cannot be recovered (R-4 mitigation). |
| **Inputs** | Registration form (name, email, password, confirmation); login form (email, password); a credential (JWT) on every protected request; logout request. |
| **Outputs** | New user record; JWT and redirect to dashboard; field-level validation errors; generic login error; 401 for unauthenticated access; the authenticated user identity passed to M2 to M5. Never returns the password hash (AC-03). |
| **Dependencies** | C1 (persistence, config, error format, rate limiting). M2 (called once at registration to create default categories). |
| **Related requirements** | FR-01, FR-02, BR-01 to BR-03, BR-15, BR-18 to BR-20, NFR-01, UC-01 to UC-03, AC-01 to AC-06, AC-31, AC-32, R-2, R-4. |
| **In scope** | Everything listed under responsibilities. |
| **Out of scope** | Profile editing (name, email) and password change (FR-02.7, BR-19, AC-32). Forgot-password, reset, or any recovery (FR-02.8, C-7). Email verification and any email sending (FR-01.6, C-6). Administrator role and user management (C-2). Remember-me, social login, multi-factor authentication. |
| **Open items** | Q-04 (resolved): 60-minute access token; a refresh token keeps the user signed in; the home screen is the public landing page with Log in and Register. **[Confirmed, approved]** token design: access token kept in memory only; opaque refresh token in an HttpOnly, Secure, SameSite=Strict cookie limited to auth endpoints and stored hashed server-side; 7-day sliding lifetime with a 30-day absolute cap; rotated on every use, with reuse of an old token revoking the session; a session ID in the access token so logout revokes the session and the old access token is rejected immediately (AC-05). This adds a session record to the data model, and the app restores the session on page load by calling refresh. Q-20 (deferred): lockout and rate-limit policy, concurrent sessions. Both are technical or security design decisions, not blockers for this breakdown. |

---

### M2. Category Management

| Item | Detail |
|---|---|
| **Objective** | Let each user organize their expenses into their own set of categories (BO-2). |
| **Functional responsibilities** | 1. Create the seven default categories as per-user copies at registration: Food, Travel, Shopping, Bills, Entertainment, Healthcare, Other (FR-03.1, FR-01.7).<br>2. Create, list, view, rename, and delete the user's own categories (FR-03.2).<br>3. Require a name; enforce per-user uniqueness on create and rename (FR-03.3, FR-03.4, BR-05).<br>4. Hide and deny access to other users' categories (FR-03.5).<br>5. Delete a category with no expenses directly (FR-03.6).<br>6. Delete a category that has expenses only if the user picks another of their own categories; reassign all its expenses to it and delete the category as one atomic operation. Block deletion if no other category exists. Never delete expenses (FR-03.6, BR-06, AC-09, AC-09a).<br>7. Allow any category to be deleted, including "Other" and the last one, subject to rule 6 (FR-03.8).<br>8. Tell the user to create a category first when they have none and try to add an expense (FR-03.9, AC-33). |
| **Inputs** | Authenticated user identity (M1); category name; for deletion, the replacement category ID; defaults list at registration. |
| **Outputs** | Category records and lists; validation errors (empty name, duplicate); deletion result including the number of expenses reassigned; "category needed" signal to M3. |
| **Dependencies** | M1 (identity). M3 (reassignment on delete touches expenses; M3 owns the expense data, so M2 requests the reassignment through a defined interface, which keeps the atomic operation in one place). C1 (transactions, constraints, error format). |
| **Related requirements** | FR-03, BR-04 to BR-06, BR-13, UC-04, AC-07 to AC-09b, AC-33, NFR-06. |
| **In scope** | Everything listed under responsibilities. |
| **Out of scope** | Protected or system-level categories (FR-03.8). Shared categories across users. Category colors, icons, ordering, nesting, or budgets (budget planning is out of scope, SRS Section 1). Undoing a category deletion. |
| **Open items** | None. Q-07 resolved **[Confirmed]**: names are case-insensitive, trimmed, up to 50 characters. |

---

### M3. Expense Management

| Item | Detail |
|---|---|
| **Objective** | Let users record and maintain their daily expenses accurately (BO-1). |
| **Functional responsibilities** | 1. Add, list, view details, update, and delete the user's own expenses (FR-04.1).<br>2. Validate fields: title, amount, category, and date mandatory; description optional; amount greater than zero; valid date (FR-04.2, FR-04.3, BR-07).<br>3. Verify the chosen category exists and belongs to the same user, on create and update (FR-04.4, BR-08, AC-12).<br>4. Show and change only the user's own expenses; other users' IDs reveal nothing (FR-04.5, AC-13).<br>5. Require user confirmation on delete, and apply it permanently and immediately (FR-04.8, A-4).<br>6. List expenses newest first with pagination (FR-04.7, **[Recommendation]**).<br>7. Block adding an expense when the user has no categories (FR-03.9, with M2).<br>8. Accept the bulk reassignment of expenses requested by M2 during category deletion. |
| **Inputs** | Authenticated user identity (M1); expense form (title, amount in INR, category ID, expense date, description); list paging parameters; expense ID. |
| **Outputs** | Expense records, paginated lists, detail view; field-level validation errors; not-found for foreign or missing IDs; the stored expense data that M4, M5, and C2 read. |
| **Dependencies** | M1 (identity). M2 (category ownership check, category list). C1 (money type, constraints, timezone rules, error format). |
| **Related requirements** | FR-04, BR-04, BR-07, BR-08, BR-12, BR-14, UC-05 to UC-08, AC-10 to AC-14, AC-23, NFR-02, NFR-06, G-9. |
| **In scope** | Everything listed under responsibilities. |
| **Out of scope** | Recurring expenses, income, multiple currencies, bank integration, automatic imports, attachments or receipts, split or shared expenses (all SRS Section 1). Export (PDF, Excel). Recovery of deleted expenses (Q-18, deferred). |
| **Open items** | Resolved **[Confirmed]**: Q-08 (2 decimals, up to 9,999,999.99), Q-09 (future dates allowed, no lower limit), Q-10 (newest first, 20 per page, no search). Q-17 (deferred): title and description length. |

---

### M4. Dashboard

| Item | Detail |
|---|---|
| **Objective** | Give the user an immediate overview of current spending and their top categories (BO-3, BO-4). |
| **Functional responsibilities** | 1. Show total expenses for the current month (FR-05.1).<br>2. Show total expenses for the previous month (FR-05.2).<br>3. Show the number of transactions in the current month (FR-05.3).<br>4. Show the highest-spending category for the current month, handle ties, and show "none" when there is no data (FR-05.4).<br>5. Provide the monthly expense summary chart data (FR-05.5).<br>6. Provide the category-wise expense chart data (FR-05.6).<br>7. Show the five most recent transactions (FR-05.7).<br>8. Show clear empty-state messages when the user has no data (AC-18).<br>9. Reflect adds, edits, and deletes on the next load, with no stale data (AC-17, BR-10).<br>10. Use calendar months by expense date and the Asia/Kolkata timezone (BR-09, Q-14). |
| **Inputs** | Authenticated user identity (M1); "now" in IST (C1); the user's expenses (M3) and categories (M2), read through C2. |
| **Outputs** | A single dashboard view: current-month total, previous-month total, transaction count, top category, two charts, five recent transactions, or empty states. |
| **Dependencies** | M1 (identity). M3 (expense data). M2 (category names). C2 (calculations). C1 (timezone, error format). C3 (chart rendering and layout). |
| **Related requirements** | FR-05, BR-09, BR-10, BR-14, UC-09, AC-15 to AC-18, AC-24, NFR-02, R-3, G-4, G-7, G-10. |
| **In scope** | Everything listed under responsibilities. Read-only view. |
| **Out of scope** | Budgets, goals, forecasts, alerts, and spending advice (C-4, budget planning out of scope). Income or net-balance figures. Custom date ranges (that belongs to M5). Export. Per-user timezone choice (Q-14). |
| **Open items** | Resolved **[Confirmed]**: Q-11 (show all tied), Q-12 (6-month monthly chart, current-month category chart), Q-13 (expense date, then creation time, descending, excluding future-dated expenses). The category chart is a pie chart **[Confirmed]**; the monthly chart is a bar chart **[Confirmed]**. Q-23 (deferred): chart library and branding. |

---

### M5. Reports

| Item | Detail |
|---|---|
| **Objective** | Let users analyze spending for any chosen period and category (BO-4, BO-5). |
| **Functional responsibilities** | 1. Accept a start date, end date (inclusive), and category filter (FR-06.1, FR-06.2, AC-19).<br>2. Validate that the start date is not after the end date (FR-06.7, BR-11, AC-21).<br>3. Show the total for the selection (FR-06.3).<br>4. Show category-wise spending for the selection (FR-06.4).<br>5. Show monthly spending trends for the selection (FR-06.5).<br>6. List matching transactions, paginated (FR-06.6, **[Recommendation]**).<br>7. Apply every filter to every section and include only the user's own expenses (FR-06.8).<br>8. Show a message when nothing matches (FR-06.9).<br>9. Open with a default filter (FR-06.10, **[Assumption]** current month, all categories).<br>10. Keep totals consistent: report total equals the sum of listed transactions and equals the sum of the category split (AC-20). |
| **Inputs** | Authenticated user identity (M1); start date; end date; category (one or "All"); paging parameters; expense and category data via C2. |
| **Outputs** | Report view: total, category breakdown, monthly trend, paginated transaction list; validation error or empty-result message. |
| **Dependencies** | M1 (identity). M3 (expense data). M2 (category names and filter options). C2 (calculations). C1 (timezone, error format). C3 (charts, layout). |
| **Related requirements** | FR-06, BR-10, BR-11, BR-14, UC-10, AC-19 to AC-21, AC-24, NFR-02, G-5. |
| **In scope** | Everything listed under responsibilities. Read-only view. |
| **Out of scope** | PDF and Excel export (SRS Section 1). Saved or scheduled reports. Comparison between two periods. Income, budget-versus-actual, multi-user or family reports. |
| **Open items** | Resolved **[Confirmed]**: Q-15 (single category or "All", both dates required, opens on current month, trend over selected range only), Q-16 (no maximum range, paginated). Report page size is 20 per page **[Confirmed]**. |

---

### C1. Platform and Data Integrity

| Item | Detail |
|---|---|
| **Objective** | Provide the shared technical foundation so every module stores, protects, and reports data the same way (NFR-01, NFR-05, NFR-06). |
| **Functional responsibilities** | 1. Persist User, Category, and Expense entities with their relationships (SRS Section 8).<br>2. Enforce integrity in the database: amount greater than zero, required fields, valid user and category references, per-user category name uniqueness, and the rule that an expense's category owner equals its owner (NFR-06, AC-23, G-9).<br>3. Store money as exact decimals and display INR with 2 decimals (BR-12, BR-14, A-2).<br>4. Define one authoritative timezone, Asia/Kolkata, and one definition of "calendar month" and "today" (A-3, Q-14, BR-09).<br>5. Perform server-side validation on every endpoint, independent of frontend checks (NFR-01).<br>6. Provide transaction handling for multi-step changes (category delete with reassignment, registration with default categories).<br>7. Return a consistent error format and never expose sensitive data such as hashes (NFR-01, AC-03).<br>8. Apply rate limiting to login and registration (NFR-01 recommendation).<br>9. Provide structured logging that never records passwords or tokens, and configuration and secrets from environment variables (SRS Section 5 recommendations).<br>10. Support the performance target with suitable indexes (NFR-02, AC-24). |
| **Inputs** | Requests from M1 to M5; environment configuration. |
| **Outputs** | Stored records; constraint violations turned into clear errors; standard error responses; logs. |
| **Dependencies** | None on other modules. All other modules depend on it. |
| **Related requirements** | NFR-01, NFR-02, NFR-05, NFR-06, BR-04, BR-09, BR-12, BR-14, AC-03, AC-23, AC-24, R-2, R-3, G-9, G-10, A-2, A-3. |
| **In scope** | Items above. |
| **Out of scope** | Hosting, deployment, backup, CI/CD (Q-22, deferred). Data retention, account deletion, and privacy-law handling (Q-19, deferred). Email or notification services (C-6). Audit trail of user actions (not required in v1). |

---

### C2. Spending Analytics Core

| Item | Detail |
|---|---|
| **Objective** | Compute spending figures once, correctly, and consistently for both M4 and M5. |
| **Functional responsibilities** | 1. Sum expenses over a date range and optional category using exact decimals.<br>2. Group totals by category and by calendar month.<br>3. Resolve month boundaries in IST, including first and last day of month and the January to December year rollover (AC-16).<br>4. Determine the highest-spending category with the agreed tie rule.<br>5. Select recent transactions with the agreed ordering.<br>6. Always scope every calculation to a single user. |
| **Inputs** | User identity; date range; category filter; reference "now" (IST); expense and category data from M3 and M2. |
| **Outputs** | Totals, counts, category breakdowns, monthly series, top category, recent list. |
| **Dependencies** | M3 and M2 (data). C1 (timezone, money type). Used by M4 and M5. |
| **Related requirements** | FR-05, FR-06, BR-09, BR-10, BR-14, AC-15, AC-16, AC-20, R-3. |
| **In scope** | Calculation rules shared by dashboard and reports. |
| **Out of scope** | Presentation and charts (C3, M4, M5). Forecasting, averages beyond what FR-05 and FR-06 list, budgets. |

---

### C3. Web Client Shell

| Item | Detail |
|---|---|
| **Objective** | Provide the common user interface frame so all screens behave and look consistent across devices (NFR-03, NFR-04). |
| **Functional responsibilities** | 1. Navigation between Dashboard, Expenses, Categories, Reports, Login, and Register.<br>2. Route protection: unauthenticated users are redirected to login, with no forgot-password link (FR-02.3, FR-02.8).<br>3. Responsive layout from about 360 px width up, with no horizontal scrolling (NFR-04, AC-22).<br>4. Inline field-level validation messages and confirmation dialogs for destructive actions (NFR-03).<br>5. Consistent empty states, loading states, and error messages, including expired-session handling (G-8).<br>6. Basic accessibility: labels, keyboard use, contrast (SRS Section 5 recommendation).<br>7. Hold the client-side credential according to the decision on Q-04; on logout, clear it and show the home screen (public landing page); if the session cannot be renewed (refresh fails), clear it and redirect to the login page with a "session ended" message (FR-02.3).<br>8. Show the password-cannot-be-recovered warning on the Register screen (R-4). |
| **Inputs** | Backend responses from M1 to M5; user interaction. |
| **Outputs** | Rendered screens; requests to the backend. |
| **Dependencies** | M1 to M5 (their screens and data). C1 (error format). |
| **Related requirements** | NFR-03, NFR-04, FR-02.3, FR-02.8, AC-22, G-8, A-5. |
| **In scope** | Screens for all in-scope functions. English-only UI (A-5). |
| **Out of scope** | Native mobile app (SRS Section 1). Multiple languages. Theming, offline mode. Frontend validation as the only validation. |
| **Open items** | Q-21 (deferred): formal browser and device list. Q-23 (deferred): branding and accessibility target. |

---

## 3. Dependency Map

### 3.1 Dependency matrix

Read as: row depends on column. **R** = reads data. **W** = writes data. **I** = needs identity. **U** = uses shared logic or foundation.

| | M1 | M2 | M3 | M4 | M5 | C1 | C2 | C3 |
|---|---|---|---|---|---|---|---|---|
| **M1 Auth** | . | W (creates defaults) | . | . | . | U | . | . |
| **M2 Category** | I | . | W (reassign on delete) | . | . | U | . | . |
| **M3 Expense** | I | R (ownership check) | . | . | . | U | . | . |
| **M4 Dashboard** | I | R | R | . | . | U | U | U |
| **M5 Reports** | I | R | R | . | . | U | U | U |
| **C1 Platform** | . | . | . | . | . | . | . | . |
| **C2 Analytics** | . | R | R | . | . | U | . | . |
| **C3 Client** | U (credential) | U | U | U | U | U | . | . |

### 3.2 Dependency diagram

```
                      C3 Web Client Shell  (screens for all modules)
                                  |
   +----------+----------+--------+---------+----------+
   |          |          |                  |          |
   M1  -----> M2 <-----> M3                 M4         M5
 (identity,  (default   (ownership          \         /
  defaults)  creation)   check,              \       /
   ^          ^          reassign)            C2 Spending Analytics Core
   |          |           ^                    (reads M2, M3)
   |          |           |
   +----------+-----------+------------------------+
                          |
                 C1 Platform and Data Integrity (foundation for all)
```

### 3.3 Key dependency findings

1. **M2 and M3 depend on each other (circular).** M3 needs M2 to validate category ownership. M2 needs M3 to reassign expenses when a category is deleted (FR-03.6). **[Recommendation]** Treat them as one consistency boundary: the delete-with-reassignment operation is a single atomic transaction (AC-09), so both modules must be specified together and share one interface for it. This is the most important coupling in the system.
2. **M1 depends on M2 at registration.** Account creation and default categories must succeed or fail together (FR-01.7); otherwise a user could exist with zero categories by accident. This is distinct from the legitimate zero-category case in FR-03.9, which results from user deletion.
3. **Identity flows from M1 into everything.** Every module needs the authenticated user to enforce BR-04. Isolation must be enforced in each module's data access, not just at the entry point (R-2, AC-13).
4. **M4 and M5 are read-only consumers.** They write nothing, so they can be built and tested against seeded data once M3 exists.
5. **C1 has no upstream dependency** and must be settled first: timezone rule, money type, constraints, error format.
6. **C2 isolates the highest-risk calculations** (month boundaries, rounding), so R-3 and AC-16 can be tested in one place.

---

## 4. Suggested Build Order

**[Recommendation]** This refines the SRS order M1 to M5 by placing the foundation first and by building M2 and M3 together because of finding 1.

| Phase | Modules | Reason |
|---|---|---|
| 0 | C1 | Everything depends on it: schema constraints, timezone, money, error format. |
| 1 | M1 (with default-category hook stubbed) | Identity is needed by all other modules. |
| 2 | M2 + M3 together | Circular dependency; the atomic delete-with-reassignment needs both. M1's registration hook is completed here. |
| 3 | C2 | Calculation core, tested against seeded data before screens exist. |
| 4 | M4 | First consumer of C2; smaller than M5. |
| 5 | M5 | Adds filtering and pagination on top of C2. |
| Ongoing | C3 | Built incrementally with each module; responsive and accessibility checks per screen. |

---

## 5. Requirement Coverage Check

Every functional and non-functional requirement maps to at least one module.

| Requirement | Module(s) |
|---|---|
| FR-01 Registration | M1 (default categories via M2) |
| FR-02 Login and logout | M1, C3 (route protection) |
| FR-03 Categories | M2 (reassignment via M3) |
| FR-04 Expenses | M3 |
| FR-05 Dashboard | M4, C2 |
| FR-06 Reports | M5, C2 |
| NFR-01 Security | M1, C1 (all modules enforce isolation) |
| NFR-02 Performance | C1 (indexes), M4, M5 |
| NFR-03 Usability | C3 |
| NFR-04 Responsiveness | C3 |
| NFR-05 Maintainability | Module structure itself, C1 |
| NFR-06 Data integrity | C1, M2, M3 |

Business objectives: BO-1 → M3; BO-2 → M2; BO-3 → M4; BO-4 → M4, M5; BO-5 → M5; BO-6 → M1, C1.

---

## 6. Items Needing a Decision Before Module Specifications

| # | Item | Affects | Impact if left at default |
|---|---|---|---|
| Q-04 | Decided: 60-minute access token, refresh token keeps users signed in, logout to the public landing page. Token details approved. Closed. | M1, C3, C1 | None. |
| Q-07 | Category name rules. **Closed** | M2, C1 | None. |
| Q-08 | Amount precision and maximum. **Closed** | M3, C1 | None. |
| Q-09, Q-10 | Future dates, list sort and paging. **Closed** | M3 | None. |
| Q-11, Q-12, Q-13 | Dashboard tie, windows, "recent". **Closed** | M4, C2 | None. Category chart is a pie; monthly chart is a bar chart. |
| Q-15, Q-16 | Report filters, default, range limit. **Closed** | M5, C2 | None. Report page size is 20. |

**Observation.** The circular M2 and M3 dependency (finding 1) is the one structural point I recommend you confirm: whether the two are specified as one combined module or as two modules sharing a defined delete-with-reassignment interface. I have kept them as two modules to match the SRS.
