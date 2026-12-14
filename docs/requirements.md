# Software Requirements Specification: Personal Expense Tracker

| Field | Value |
|---|---|
| Version | 1.0 (Draft for review) |
| Date | 2026-12-14 |
| Source | Software Requirements Document (SRD) v1.0, "Initial Draft" |
| Approach | Spec-Driven Development: this SRS must be reviewed and approved before design or implementation |

**Labels used.** **[Confirmed]** stated in the source SRD. **[Assumption]** my working default, pending confirmation. **[Recommendation]** BA suggestion. **[Open]** needs a decision (see Section 12).
Requirement IDs from the source (FR-01..FR-06, NFR-01..NFR-06) are kept so the two documents trace to each other.

---

## 1. Project Overview

**[Confirmed]** The Personal Expense Tracker is a web application where an individual user can securely record, categorize, and monitor daily expenses. It gives monthly summaries, category-wise analysis, and date/category-filtered reports. Each user's data is private to them.

**Scope (v1) [Confirmed]:** registration/authentication (no password reset or recovery), category management, expense management, dashboard, expense reports, responsive UI, user-isolated data access.

**Out of scope (v1) [Confirmed]:** bank integration, automatic imports, budget planning, income management, multiple currencies, recurring expenses, PDF/Excel export, mobile app, family/shared expenses.

**Technology [Confirmed, set in technical design v1.0]:** Angular (frontend), ASP.NET Core Web API (backend), PostgreSQL, REST, Tailwind CSS, JWT with refresh tokens, xUnit + WebApplicationFactory (backend tests), Jest (frontend unit tests), Playwright (end to end), Git/GitHub, Claude Code as AI assistant. This replaces the original preferences (React, Node.js/Express, Jest + Supertest); see docs/technical-design.md.

---

## 2. Business Objectives

| ID | Objective | Verified by |
|---|---|---|
| BO-1 | Let users record daily expenses | FR-04, AC-04 to AC-07 |
| BO-2 | Let users organize expenses into categories | FR-03 |
| BO-3 | Provide a clear overview of monthly spending | FR-05 |
| BO-4 | Help users identify their highest-spending categories | FR-05, FR-06 |
| BO-5 | Provide reports by date range and category | FR-06 |
| BO-6 | Keep each user's records secure and private | FR-01, FR-02, NFR-01 |

---

## 3. User Roles

| Role | Description | Permissions |
|---|---|---|
| Visitor (unauthenticated) | Anyone not logged in | Register, log in |
| Regular User (authenticated) | Account owner **[Confirmed]** | Log out; CRUD own categories; CRUD own expenses; view own dashboard and reports |

**[Confirmed]** There is no administrator role in v1. **[Recommendation]** Consequently, account support tasks (e.g. user removal) have no in-app owner. There is also no password recovery of any kind, so a user who forgets their password cannot regain access to that account (see R-4).

**Permission matrix**

| Capability | Visitor | Regular User |
|---|---|---|
| Register / log in | Yes | n/a |
| Log out | No | Yes |
| Manage own categories | No | Yes |
| Manage own expenses | No | Yes |
| View own dashboard / reports | No | Yes |
| Access another user's data | No | No |

---

## 4. Functional Requirements

### FR-01 User Registration **[Confirmed]**
| ID | Requirement |
|---|---|
| FR-01.1 | The system shall allow a visitor to register with Full Name, Email Address, Password, Confirm Password. All fields are mandatory. |
| FR-01.2 | Email must have a valid format and be unique across users. |
| FR-01.3 | **[Confirmed Q-01]** Password must be at least 8 characters long and contain at least one letter and at least one number. **[Confirmed]** Maximum length is 128 characters. Symbols are not required. |
| FR-01.4 | Password and Confirm Password must match. |
| FR-01.5 | Passwords shall never be stored in plain text (salted, adaptive hash). |
| FR-01.6 | **[Confirmed Q-02]** After successful registration the user is automatically logged in (a JWT is issued) and redirected to the dashboard. The user can also log in later with the registered email and password. **[Confirmed]** Email verification is not required; the email is only a unique login identifier. |
| FR-01.7 | **[Confirmed Q-06]** On registration the system creates the seven default categories as the new user's own copies (see FR-03.1). |

### FR-02 Login and Logout **[Confirmed]**
| ID | Requirement |
|---|---|
| FR-02.1 | A registered user can log in with Email and Password. |
| FR-02.2 | Invalid credentials display an appropriate error. **[Recommendation]** use one generic message ("Email or password is incorrect") so the response doesn't reveal which accounts exist. |
| FR-02.3 | Only authenticated users can access protected pages and APIs; unauthenticated access to them is rejected/redirected to login. A session that can no longer be renewed (refresh fails) also redirects to login with a "session ended" message; an explicit logout shows the home screen (Q-04). |
| FR-02.4 | A user can log out securely; afterwards protected resources are no longer accessible with the old credentials. **[Confirmed Q-04]** Authentication uses JWT with a 60-minute token lifetime; a refresh token keeps the user signed in after the access token expires; after logout the user is shown the home screen (the public landing page with Log in and Register). Because JWTs are stateless, logout must be backed by session revocation so the old access token is rejected immediately (see Q-04 recommendation). |
| FR-02.5 | A user can never access another user's information. |
| FR-02.6 | After successful login the user is redirected to the dashboard. |
| FR-02.7 | **[Confirmed Q-03]** A logged-in user cannot edit their profile (full name, email) or change their password from inside the application in v1. No such screens or APIs are provided. |
| FR-02.8 | **[Confirmed Q-03]** There is no forgot-password, password reset, or other recovery flow in v1. The login page offers no such link. |

### FR-03 Expense Category Management **[Confirmed]**
| ID | Requirement |
|---|---|
| FR-03.1 | Default categories: Food, Travel, Shopping, Bills, Entertainment, Healthcare, Other. **[Confirmed Q-06]** They are per-user copies created at registration, so each user can edit or delete them without affecting anyone else. |
| FR-03.2 | A user can create, view, update, and delete their own categories. |
| FR-03.3 | Category name is mandatory. |
| FR-03.4 | Duplicate names are not allowed for the same user (applies to create and rename). **[Confirmed Q-07]** names are compared case-insensitively after trimming whitespace, and are at most 50 characters. |
| FR-03.5 | A category belonging to another user is not accessible. |
| FR-03.6 | **[Confirmed Q-05]** Deleting a category that has expenses requires the user to choose another of their own categories; all its expenses are reassigned to it and the category is then deleted, in one atomic operation. If the user has no other category, deletion is blocked with a message. Expenses are never deleted by a category deletion. A category with no expenses can be deleted directly. |
| FR-03.7 | The system shall prevent invalid category references (an expense can never point to a missing or foreign category). |
| FR-03.8 | **[Confirmed Q-05, Q-06]** Any category may be deleted, including "Other" and the user's last remaining category, provided it has no expenses (or its expenses are reassigned per FR-03.6). No category is protected. |
| FR-03.9 | **[Assumption]** A user with no categories can still open the app, but adding an expense is blocked with a message asking them to create a category first. |
| FR-03.10 | **[Confirmed]** There is no maximum number of categories per user. |

### FR-04 Expense Management **[Confirmed]**
Fields:

| Field | Description | Mandatory |
|---|---|---|
| Expense Title | Name of the expense | Yes |
| Amount | Expense amount (INR) | Yes |
| Category | One of the user's categories | Yes |
| Expense Date | Date of the expense | Yes |
| Description | Additional details | No |

| ID | Requirement |
|---|---|
| FR-04.1 | A user can add, view the list of, view the details of, update, and delete their own expenses. |
| FR-04.2 | Title, amount, category, and date are mandatory; description is optional. |
| FR-04.3 | Amount must be greater than zero. **[Confirmed Q-08]** up to 2 decimal places, maximum 9,999,999.99 (99,99,999.99 in Indian grouping). |
| FR-04.4 | The category must exist and belong to the logged-in user. |
| FR-04.5 | A user can only see and manage their own expenses. |
| FR-04.6 | **[Confirmed Q-09]** Future-dated expenses are allowed, with no lower limit on past dates; only a valid date is required. They count in the month of their date and are included in all totals. **[Confirmed]** Accepted dates run from 1900-01-01 to 2100-12-31 to catch typing mistakes. |
| FR-04.7 | **[Confirmed Q-10]** The expense list is sorted newest first (by expense date), paginated at 20 per page, with no search. |
| FR-04.8 | Deleting an expense requires user confirmation and takes effect immediately in all totals. **[Assumption]** deletion is permanent. |
| FR-04.9 | **[Confirmed]** Adding an expense accepts an optional idempotency key so a retried request after a timeout does not create a duplicate (see docs/specifications/expense-management.md, EXP-FR-19). |

### FR-05 Dashboard **[Confirmed]**
The dashboard shows, for the logged-in user only:

| ID | Item |
|---|---|
| FR-05.1 | Total expenses, current month |
| FR-05.2 | Total expenses, previous month |
| FR-05.3 | Number of transactions, current month |
| FR-05.4 | Highest-spending category, current month. **[Confirmed Q-11]** if categories tie, show all tied categories; show "none" when there are no expenses. |
| FR-05.5 | Monthly expense summary chart. **[Confirmed Q-12]** covers the last 6 calendar months including the current one and is shown as a **bar chart [Confirmed]**. |
| FR-05.6 | Category-wise expense chart. **[Confirmed Q-12]** covers the current month and is shown as a **pie chart [Confirmed]**. |
| FR-05.7 | Five most recent transactions. **[Confirmed Q-13]** "recent" means expense date descending, then creation time descending. **[Confirmed]** Only expenses dated today (IST) or earlier are considered, so future-dated expenses are not listed. |

Rules **[Confirmed]**: calendar month; based on expense date; updates when expenses are added, edited, or deleted; appropriate empty-state messages when there is no data.
**[Confirmed, Q-14]** "Month" boundaries, "today", and all date logic use the **Asia/Kolkata (IST)** timezone by default.

### FR-06 Expense Reports **[Confirmed]**
| ID | Requirement |
|---|---|
| FR-06.1 | Filter by start date and end date (inclusive). |
| FR-06.2 | Filter by category. **[Confirmed Q-15]** a single category or "All"; both dates are required; the monthly trend covers the selected range only. |
| FR-06.3 | Show total expenses for the selected period. |
| FR-06.4 | Show category-wise spending for the selection. |
| FR-06.5 | Show monthly spending trends for the selection. |
| FR-06.6 | Show the list of matching transactions. **[Recommendation]** paginated. |
| FR-06.7 | Start date must not be later than end date; otherwise show a validation error. |
| FR-06.8 | Only the logged-in user's expenses are included; all sections reflect the selected filters. |
| FR-06.9 | If nothing matches, show an appropriate message. |
| FR-06.10 | **[Confirmed Q-15, Q-16]** When the report page first opens, the filter defaults to the current month and all categories. There is no maximum report range; matching transactions are paginated at **20 per page [Confirmed]**. |

---

## 5. Non-Functional Requirements

| ID | Requirement | Measurable form (Recommendation) |
|---|---|---|
| NFR-01 Security | Passwords hashed; protected APIs require authentication; no cross-user data access; validation on frontend and backend; no sensitive data in API responses | bcrypt/argon2; 401 without valid credential; 404/403 for other users' IDs; server-side validation on every endpoint; password hash never returned; HTTPS in any deployed environment; rate limiting on login/register |
| NFR-02 Performance | Common pages load within 3 s under normal development/demo conditions; optimized queries; normal personal usage without noticeable delay | Pages ≤ 3 s with up to 5,000 expenses per user; indexes on (user_id, expense_date) and (user_id, category_id) |
| NFR-03 Usability | Simple UI, easy navigation, meaningful validation/error messages, easy forms | Inline field-level errors; confirmation on destructive actions |
| NFR-04 Responsiveness | Works on desktop, tablet, mobile | Usable from 360 px width up; verified on current Chrome/Edge/Firefox/Safari |
| NFR-05 Maintainability | Modular architecture; frontend/backend separation; readable and reusable code | Modules M1 to M5 (Section 8); automated tests as in Section 11 |
| NFR-06 Data integrity | Expenses tied to valid users and categories; DB constraints; invalid/incomplete records not saved | Foreign keys, NOT NULL, CHECK (amount > 0), unique (user_id, lower(name)) on categories; money stored as NUMERIC, never floating point |

**[Recommendation] additional NFRs not in source:** accessibility baseline (labels, keyboard use, contrast), a consistent error response format, structured logging that never logs passwords/tokens, and configuration/secrets via environment variables.

---

## 6. Business Rules

| ID | Rule | Source |
|---|---|---|
| BR-01 | Email is unique across users. | FR-01 |
| BR-02 | Passwords are stored only as hashes; password and confirmation must match. | FR-01 |
| BR-03 | Only registered users with valid credentials can log in. | FR-02 |
| BR-04 | Every category and expense belongs to exactly one user; users can access only their own. | FR-02/03/04 |
| BR-05 | Category name is required and unique per user. | FR-03 |
| BR-06 | A category with expenses can be deleted only after its expenses are reassigned to another category of the same user; if no other category exists, deletion is blocked. | FR-03 |
| BR-07 | An expense requires title, amount > 0, category, and date; description optional. | FR-04 |
| BR-08 | An expense's category must be valid and owned by the same user. | FR-04 |
| BR-09 | Month = calendar month; an expense belongs to the month of its expense date. | FR-05 |
| BR-10 | Dashboard and reports include only expenses (no income in v1) and reflect changes immediately. | FR-05/06 |
| BR-11 | Report start date ≤ end date. | FR-06 |
| BR-12 | Currency is INR for all amounts. | Assumptions |
| BR-13 | **[Assumption]** Changing a category's name changes its label on all its expenses (they reference the category, not a copy of the name). | Data model |
| BR-14 | **[Assumption]** Totals are sums of exact decimal amounts, displayed in INR format with 2 decimals. | NFR-06 |
| BR-15 | Passwords are at least 8 characters with at least one letter and one number (registration). | FR-01 |
| BR-19 | A logged-in user cannot edit their profile (name, email) or change their password in-app, and there is no reset or recovery flow. A password is set once, at registration. | Q-03 |
| BR-20 | Registration automatically logs the user in. | Q-02 |
| BR-18 | Authentication uses JWT. | Q-04 |
| BR-21 | **[Confirmed]** A user may have several active sessions (each login creates one); logout ends only the current session. | M1 spec |
| BR-22 | **[Confirmed]** A session ends at the earliest of: logout, 7 days without refresh, 30 days from login, or refresh-token reuse detection. | Q-04, M1 spec |
| BR-23 | **[Confirmed]** Email is compared case-insensitively after trimming spaces and stored in lower case; maximum 254 characters. Full name maximum 100 characters. | M1 spec |

---

## 7. Use Cases

**UC-01 Register.** Actor: Visitor. Flow: open Register, enter name/email/password/confirm, submit; system validates, creates account and default categories, logs the user in automatically and shows the dashboard. Alternates: duplicate email, invalid email, weak password, mismatch, missing field: errors are shown and no account is created.

**UC-02 Log in.** Actor: Visitor. Flow: enter email and password; system authenticates; redirect to dashboard. Alternate: invalid credentials: generic error, no session.

**UC-03 Log out.** Actor: User. Flow: choose logout; session/token ended; redirect to the home screen (Q-04). Postcondition: protected pages are inaccessible.

**UC-04 Manage categories.** Actor: User. Flows: create (name required, unique); view list; rename (unique); delete. Alternates: duplicate name; delete a category in use → user picks a replacement category, expenses are reassigned, then the category is deleted; no other category exists → deletion blocked (FR-03.6); attempt to access another user's category → denied.

**UC-05 Add expense.** Actor: User. Flow: open Add Expense, enter title, amount, category, date, optional description; submit; system validates, saves, confirms; dashboard/report data reflect it. Alternates: missing field; amount ≤ 0 or non-numeric; invalid/foreign category; invalid date.

**UC-06 View expenses / details.** Actor: User. Flow: open list; select an item for details. Alternate: no expenses → empty state; ID of another user's expense → not found/denied.

**UC-07 Update expense.** Actor: User. Flow: open expense, change fields, save; same validation as UC-05; all totals recalculated. Alternate: expense deleted meanwhile → error and refresh.

**UC-08 Delete expense.** Actor: User. Flow: choose delete, confirm; expense removed; totals recalculated. Alternate: cancel → no change.

**UC-09 View dashboard.** Actor: User. Flow: after login, dashboard shows the FR-05 items. Alternate: no data → empty-state messages.

**UC-10 Generate report.** Actor: User. Flow: choose start/end date and category; submit; system shows total, category-wise spending, monthly trend, and matching transactions. Alternates: start > end → validation error; no matches → message.

---

## 8. High-Level Modules and Data Requirements

### Modules **[Confirmed]**
| Module | Responsibility | Requirements |
|---|---|---|
| M1 Authentication | Register, login, logout, JWT authentication, authorization | FR-01, FR-02 |
| M2 Category Management | Category CRUD | FR-03 |
| M3 Expense Management | Expense CRUD and validation | FR-04 |
| M4 Dashboard | Monthly summaries, comparison, charts, recent transactions | FR-05 |
| M5 Reports | Date/category filtering, category analysis, trends | FR-06 |

Suggested build order **[Recommendation]**: M1 → M2 → M3 → M4 → M5 (each module depends on the previous).

### Data entities **[Confirmed]**
| Entity | Attributes | Relationships |
|---|---|---|
| User | User ID, Full Name, Email, Password Hash, Created At, Updated At | has many Categories, has many Expenses |
| Category | Category ID, User ID, Category Name, Created At, Updated At | belongs to one User; has many Expenses |
| Expense | Expense ID, User ID, Category ID, Expense Title, Amount, Expense Date, Description, Created At, Updated At | belongs to one User and one Category |

**[Confirmed]** Technical entities required by approved decisions (technical design Section 6): **Session** (refresh-token hash, expiry, revocation; Q-04) and **IdempotencyKey** (FR-04.9). They hold no user-visible data.

**[Recommendation]** Constraint note for design: because Expense carries both User ID and Category ID, the design must guarantee that the category's owner equals the expense's owner (e.g. a composite foreign key), otherwise NFR-06 can be violated.

---

## 9. Acceptance Criteria

Verified by QA; "Given/When/Then".

| ID | Covers | Criteria |
|---|---|---|
| AC-01 | FR-01 | Given valid name, new email, valid password, matching confirmation, when submitted, then the account is created, the user is automatically logged in, and the dashboard is shown. A later login with the same credentials also works. |
| AC-02 | FR-01 | Given an email that is already registered, an invalid email format, a missing field, a password that is shorter than 8 characters (7 rejected), has no number ("abcdefgh" rejected), has no letter ("12345678" rejected), while "abcd1234" is accepted, or mismatching passwords, then registration is rejected with a specific message and nothing is created. |
| AC-03 | FR-01, NFR-01 | After registration, the database contains only a password hash; the API never returns the hash. |
| AC-04 | FR-02 | Valid credentials → redirect to dashboard; wrong password or unknown email → error and no access. |
| AC-05 | FR-02 | After logout, a request to a protected API with the old token/session is rejected, and protected pages redirect to login. |
| AC-06 | FR-02, NFR-01 | Requests to protected APIs without authentication return 401. |
| AC-07 | FR-03 | User can create, list, rename, and delete categories; a new user has the seven default categories. |
| AC-08 | FR-03 | Creating or renaming to an existing name (per FR-03.4 rule) is rejected; the same name is allowed for a different user. |
| AC-09 | FR-03 | Given a category with 3 expenses and another category available, when the user deletes it choosing a replacement, then all 3 expenses now reference the replacement, the category is gone, and total spend is unchanged. If the replacement is not supplied or belongs to another user, nothing changes. If the failure happens midway, no partial change is kept. |
| AC-09a | FR-03 | Given the user's only remaining category has expenses, when they try to delete it, then deletion is blocked with a message and nothing changes. An empty last category may be deleted, after which adding an expense shows a "create a category first" message (FR-03.8, FR-03.9). "Other" can be deleted like any other category. |
| AC-09b | FR-03.1 | Two new users each get their own seven default categories; renaming or deleting one user's "Food" does not affect the other user. |
| AC-10 | FR-04 | Adding an expense with all mandatory fields succeeds and appears in the list and details view; description is optional. |
| AC-11 | FR-04 | Missing title/amount/category/date, amount = 0, negative amount, non-numeric amount, or invalid date is rejected with field-level messages (and rejected by the backend even when frontend checks are bypassed). |
| AC-12 | FR-04 | Using another user's category ID when creating or updating an expense is rejected. |
| AC-13 | FR-04, NFR-01 | User A requesting, editing, or deleting user B's expense or category by ID is denied and reveals no data. |
| AC-14 | FR-04 | Updating and deleting expenses works, and totals change accordingly. |
| AC-15 | FR-05 | Dashboard values equal values computed independently from the underlying data: current-month total, previous-month total, transaction count, highest category, chart data, and five most recent transactions. |
| AC-16 | FR-05 | Boundary: an expense dated on the last day of a month counts in that month; one dated on the first day of the next counts in the next month. January's previous month is December of the prior year. |
| AC-17 | FR-05 | Adding, editing, or deleting an expense changes the dashboard on next load (no stale data). |
| AC-18 | FR-05 | A user with no expenses sees empty-state messages, not errors or zeros presented as errors. |
| AC-19 | FR-06 | Date-range filter is inclusive of start and end dates; category filter returns only that category; filters combine. |
| AC-20 | FR-06 | Report total equals the sum of listed transactions; category-wise spending sums to the same total. |
| AC-21 | FR-06 | Start date after end date shows a validation error; no results shows a message. |
| AC-22 | NFR-04 | All screens are usable at mobile (≈360 px), tablet, and desktop widths without horizontal scrolling or hidden controls. |
| AC-23 | NFR-06 | Direct database attempts to insert an expense with amount ≤ 0, a missing user/category, or a mismatched owner fail through constraints. |
| AC-24 | NFR-02 | With seeded data (e.g. 5,000 expenses), dashboard and report pages load within 3 seconds in the demo environment. |
| AC-25 | Section 11 | Core unit and integration tests (xUnit/WebApplicationFactory for the API, Jest for the frontend) pass, covering authentication, authorization isolation, validation, and calculations. |
| AC-31 | FR-02 | Protected APIs accept a valid JWT, and reject missing, malformed, expired, or tampered tokens with 401. |
| AC-32 | FR-02.7 | The application offers no screen or API to edit profile or change a password while logged in; calling such an endpoint returns 404/405. |
| AC-33 | FR-03.9 | A user with zero categories who tries to add an expense is told to create a category first, and no expense is saved. |
| AC-34 | FR-01, FR-02, Q-04 | The authentication acceptance criteria AUTH-AC-01 to AUTH-AC-23 in docs/specifications/authentication.md apply (atomic registration, token lifetime, refresh rotation, logout, rate limiting). Equivalent criteria for the other modules are in their specifications under docs/specifications/. |
| AC-35 | FR-03 | The category acceptance criteria CAT-AC-01 to CAT-AC-17 in docs/specifications/category-management.md apply (normalised uniqueness, delete with reassignment, atomic failure, concurrency, no orphan expenses). |
| AC-36 | FR-04 | The expense acceptance criteria EXP-AC-01 to EXP-AC-17 in docs/specifications/expense-management.md apply (amount and date boundaries, exact money, paging and order, idempotent add). |
| AC-37 | FR-05 | The dashboard acceptance criteria DASH-AC-01 to DASH-AC-16 in docs/specifications/dashboard.md apply (IST boundary, tie rule, six-month bar chart, pie chart, consistency, no future-dated expenses in "recent"). |
| AC-38 | FR-06 | The report acceptance criteria RPT-AC-01 to RPT-AC-17 in docs/specifications/expense-reports.md apply (default filter, inclusive boundaries, totals across pages, four-way agreement, trend range). |

---

## 10. Assumptions and Constraints

### Assumptions
**Confirmed in source:** each user manages their own expenses; single currency, INR; amounts positive; PostgreSQL; web application; developed module by module; specs reviewed before implementation.

**Added by BA (to be validated):**
| ID | Assumption |
|---|---|
| A-1 | **[Confirmed]** Default categories are per-user copies created on registration. **[Confirmed]** they are editable and deletable like custom categories; "Other" is not protected. |
| A-2 | Amounts have at most 2 decimal places. |
| A-3 | **[Confirmed]** All date logic uses Asia/Kolkata (IST). Expense date is a calendar date without time (assumed). |
| A-4 | Expense deletion is permanent. |
| A-5 | English-only UI. Latest two versions of mainstream browsers. |
| A-6 | Small data volume per user (up to a few thousand expenses). |
| A-7 | Login session lasts a limited time; remember-me is not required. |

### Constraints
| ID | Constraint |
|---|---|
| C-1 | Technology (Section 1) was validated in the technical design, which changed the stack to Angular and ASP.NET Core with PostgreSQL. |
| C-2 | No admin role, so no in-app administration or user-support tooling. |
| C-3 | Out-of-scope items (Section 1) must not appear in v1 (e.g. no income, no budgets, no export). |
| C-4 | The app is informational; it holds no funds and gives no financial advice. |
| C-5 | No in-app profile editing or password change for logged-in users (FR-02.7); a typo in name or email cannot be corrected in v1. |
| C-6 | No email service: no verification or notification emails in v1. |
| C-7 | No password reset or recovery (FR-02.8). A forgotten password means the account and its data are inaccessible. |

### Risks
| ID | Risk | Mitigation |
|---|---|---|
| R-1 | Ambiguities (Section 12) cause rework | Resolve essential questions before design |
| R-2 | Cross-user data exposure | Enforce ownership checks on every query; dedicated isolation tests (AC-13) |
| R-3 | Wrong totals from rounding or timezone | Decimal types, one defined timezone, boundary tests (AC-16) |
| R-4 | A user who forgets their password is permanently locked out of their data (no reset, no admin, no email) | Accepted by the requester (Q-03). Mitigate in UX: warn at registration that the password cannot be recovered; revisit for a later version |

---

## 11. Testing Expectations
**[Confirmed]** Automated unit and integration tests (xUnit with WebApplicationFactory for the API, Jest for the frontend, Playwright for end to end; see technical design Section 12.2); core tests must pass. **[Recommendation]** priority areas: input validation (missing, malformed, boundary values such as amount 0 and 0.01), authentication/authorization (including cross-user access on every endpoint), date-boundary calculations, empty states, category deletion rules, and constraint enforcement at database level.

---

## 12. Missing Requirements and Clarification Questions

### 12.1 Essential (answer before technical design)
| # | Question | Why it matters | Default if unanswered |
|---|---|---|---|
| Q-01 | **RESOLVED: minimum 8 characters with at least one letter and one number** (FR-01.3, BR-15). Maximum 128 characters; symbols not required. | Closed | n/a |
| Q-02 | **RESOLVED: user is auto-logged-in after registration** (FR-01.6). **Email verification is not required** (FR-01.6). | Closed | n/a |
| Q-03 | **RESOLVED: no reset or recovery flow** (FR-02.8), **no in-app profile editing or password change** (FR-02.7, BR-19), and **no email service** (C-6). | Closed | n/a |
| Q-04 | **RESOLVED: JWT access token with a 60-minute lifetime; a refresh token keeps the user signed in; logout goes to the home screen, which is the public landing page with Log in and Register.** **[Confirmed]** details (approved): access token held in memory only; opaque refresh token in an HttpOnly, Secure, SameSite=Strict cookie limited to the auth endpoints, stored hashed server-side, 7-day sliding lifetime with a 30-day absolute cap, rotated on every use, reuse of an old one revokes the session; each login creates a session ID carried in the access token, and logout revokes that session so the old access token is rejected at once (AC-05). | Security architecture | As recommended; confirm in technical design |
| Q-05 | **RESOLVED: reassign to another category; block deletion if none exists** (FR-03.6, BR-06, AC-09). A user may also delete their last category when it has no expenses (FR-03.8); adding expenses is then blocked until a category is created (FR-03.9). | Closed | n/a |
| Q-06 | **RESOLVED: default categories are per-user copies** (FR-03.1, AC-09b). **"Other" is not protected from deletion** (FR-03.8). | Closed | n/a |

### 12.2 Important (answer before module specifications)
| # | Question | Default |
|---|---|---|
| Q-07 | **RESOLVED: case-insensitive, trimmed, up to 50 characters** (FR-03.4). | Closed |
| Q-08 | **RESOLVED: 2 decimals, maximum 9,999,999.99** (FR-04.3). Display stays INR with 2 decimals (BR-14); Indian digit grouping is a presentation choice for design. | Closed |
| Q-09 | **RESOLVED: future-dated expenses allowed, no lower limit on past dates** (FR-04.6). | Closed |
| Q-10 | **RESOLVED: newest first, 20 per page, no search** (FR-04.7). No other filters on the list page. | Closed |
| Q-11 | **RESOLVED: show all tied categories** (FR-05.4). | Closed |
| Q-12 | **RESOLVED: monthly chart covers 6 months, category chart covers the current month** (FR-05.5, FR-05.6). The category chart is a **pie chart [Confirmed]**; the monthly chart is a **bar chart [Confirmed]**. | Closed |
| Q-13 | **RESOLVED: expense date, then creation time, descending** (FR-05.7). | Closed |
| Q-14 | **RESOLVED: default to Asia/Kolkata.** Still open: whether users may later choose their own timezone (not in v1). | Asia/Kolkata for all users |
| Q-15 | **RESOLVED: single category or "All"; both dates required; opens on the current month; trend over the selected range only** (FR-06.2, FR-06.5, FR-06.10). | Closed |
| Q-16 | **RESOLVED: no maximum range; matching transactions paginated** (FR-06.6, FR-06.10). Report page size is **20 per page [Confirmed]**. | Closed |

### 12.3 Can be deferred
| # | Question |
|---|---|
| Q-17 | Title and description length limits? (Full name ≤ 100 confirmed in the M1 spec; expense title and description limits are proposed in the M3 spec.) |
| Q-18 | Should deleted expenses be recoverable? |
| Q-19 | Account deletion and data retention policy (privacy law applicability)? |
| Q-20 | Login protection: lockout/rate limits, "remember me", concurrent sessions? (Partly resolved in the M1 spec: concurrent sessions allowed, remember-me not offered, rate limits as in M1 spec Section 7.3.) |
| Q-21 | Which browsers/devices must be formally supported? |
| Q-22 | Hosting, deployment, backup, and CI/CD expectations (only Git/GitHub stated)? |
| Q-23 | Charts library, branding, and accessibility target? |
| Q-24 | Is the "Expense Title" free text, or should it support suggestions/reuse? |

### 12.4 Conflicts, ambiguities, and gaps found in the source
| # | Finding | Suggested resolution |
|---|---|---|
| G-1 | **Resolved:** FR-03 did not define handling on category deletion; now reassign or block. | Q-05 |
| G-2 | **Accepted gap:** FR-02 has no password recovery and there is no admin. The requester decided not to add any (Q-03). Consequence: forgotten passwords permanently lock the account (R-4). | Q-03 |
| G-3 | **Ambiguity:** "Minimum security requirements" and "appropriate error message" are untestable as written. | Q-01; this SRS defines testable defaults |
| G-4 | **Ambiguity:** Dashboard charts and "recent" have no stated period or ordering. | Q-12, Q-13 |
| G-5 | **Ambiguity:** "Monthly spending trends" in a report with a date-range filter: whole history or selected range? | Q-15 |
| G-6 | **Resolved:** Timezone was undefined; now Asia/Kolkata by default. | Q-14 |
| G-7 | **Gap:** Acceptance criterion "dashboard displays accurate summaries" is not measurable. | Section 9 makes it checkable (AC-15, AC-16) |
| G-8 | **Gap:** No requirement says whether the UI is a single-page app or how sessions behave on expiry. | Resolve with Q-04 in technical design |
| G-9 | **Consistency:** The data model holds `User ID` on both Expense and Category; the source does not require the two to agree. | Add the owner-match constraint (Section 8 note, AC-23) |
| G-10 | **Gap:** NFR-02 "3 seconds under normal development/demo conditions" has no data volume. | Section 5 assumes 5,000 expenses per user |

---

## 13. Traceability Summary

| Objective | Requirements | Acceptance criteria |
|---|---|---|
| BO-1 Record expenses | FR-04 | AC-10 to AC-14 |
| BO-2 Categorize | FR-03 | AC-07 to AC-09 |
| BO-3 Monthly overview | FR-05 | AC-15 to AC-18 |
| BO-4 Top categories | FR-05.4, FR-06.4 | AC-15, AC-20 |
| BO-5 Reports | FR-06 | AC-19 to AC-21 |
| BO-6 Security/privacy | FR-01, FR-02, NFR-01, NFR-06 | AC-02 to AC-06, AC-13, AC-23 |

---

## 14. Document Control
| Version | Date | Change |
|---|---|---|
| 0.1 | 2026-12-14 | First draft inferred from a one-line brief (superseded) |
| 1.0 | 2026-12-14 | Rewritten from the supplied SRD v1.0: requirements traced, gaps and questions added |
| 1.1 | 2026-12-14 | Decisions: JWT authentication (Q-04); default timezone Asia/Kolkata (Q-14) |
| 1.14 | 2026-12-14 | Database design written and confirmed (docs/database-design.md v1.1): five tables, composite owner-match foreign key, case-insensitive unique indexes on email and category name, no triggers, cascade only on session and idempotency rows. Technical design email uniqueness aligned |
| 1.13 | 2026-12-14 | Technical design v1.1: all decisions and recommendations confirmed (merged Ledger module, Argon2id, same-origin hosting, 30-second token clock tolerance, PostgreSQL sessions and idempotency keys, in-memory login throttling for one instance, deployment and backup baseline). Q-19 and Q-22 remain deferred with the baseline adopted |
| 1.12 | 2026-12-14 | Technical design written (docs/technical-design.md). Stack changed to Angular, ASP.NET Core, PostgreSQL (Section 1, C-1); test tooling updated (Section 11, AC-25); Session and IdempotencyKey entities noted (Section 8) |
| 1.11 | 2026-12-14 | Specifications for M2 to M5 written. Recommendations applied: "recent transactions" excludes future-dated expenses (FR-05.7); expense dates limited to 1900-2100 (FR-04.6); optional idempotency key on add (FR-04.9); no category cap (FR-03.10); long report ranges stay a plain monthly list. New AC-35 to AC-38 reference the module acceptance criteria |
| 1.10 | 2026-12-14 | M1 specification approved and its assumptions confirmed: BR-21 to BR-23, AC-34, FR-02.3 note (session expiry goes to login, logout goes to home screen); Q-17 and Q-20 partly resolved |
| 1.9 | 2026-12-14 | Decisions: dashboard monthly chart is a bar chart (FR-05.5); dashboard category chart is a pie chart (FR-05.6); report page size 20 per page (FR-06.10, Q-16) |
| 1.8 | 2026-12-14 | Decisions: all defaults accepted for Q-07 to Q-13, Q-15, Q-16 (category names, amount limits, future dates, list sort and paging, tie rule, dashboard windows and ordering, report filters and defaults). Section 12.2 questions closed |
| 1.7 | 2026-12-14 | Decisions (Q-04): home screen = public landing page with Log in and Register; refresh token keeps users signed in. Token design approved (in-memory access token, HttpOnly refresh cookie, 7-day sliding / 30-day cap, rotation with reuse detection, session revocation on logout). Adds a server-side session/refresh-token record beyond the three SRS entities |
| 1.6 | 2026-12-14 | Decisions (Q-04): JWT lifetime 60 minutes; logout redirects to the home screen (FR-02.4, UC-03) |
| 1.5 | 2026-12-14 | Reset/recovery flow removed entirely (FR-02.7 to FR-02.12, UC-11, BR-16, BR-17, AC-26 to AC-30, token entity, risks, Q-25). FR-02.13 renumbered FR-02.7; new FR-02.8 states there is no recovery flow. New risk R-4 |
| 1.4 | 2026-12-14 | Decisions: no email verification; no email service anywhere; max password length 128 |
| 1.3 | 2026-12-14 | Decisions: auto-login after registration (Q-02); no in-app profile edit or password change (Q-03); password needs letters and numbers (Q-01); any category deletable, including "Other" and the last one (Q-05, Q-06) |
| 1.2 | 2026-12-14 | Decisions: category deletion = reassign or block (Q-05); password min 8 characters (Q-01); forgot/reset password added (Q-03); per-user default categories (Q-06); JWT reconfirmed (Q-04) |

**Next step:** get answers to Section 12.1 and 12.2, update this document, and baseline it. Then proceed with Module-wise Specification (M1 first) per the SDD workflow.