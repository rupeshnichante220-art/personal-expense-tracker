# Technical Design: Personal Expense Tracker

| Field | Value |
|---|---|
| Version | 1.1 (Decisions confirmed 2026-12-14) |
| Date | 2026-12-14 |
| Role | Senior Software Architect |
| Based on | docs/requirements.md (SRS v1.11), docs/module-breakdown.md, docs/specifications/ (authentication, category-management, expense-management, dashboard, expense-reports) |
| Technology stack | Frontend: Angular. Backend: ASP.NET Core Web API. Database: PostgreSQL. API: REST over HTTPS and JSON |
| Scope | Design only. No application code. |

**Labels.** **[Confirmed]** approved requirement or decision. **[Decision]** architectural choice made in this document, with reasons, open to your review. **[Recommendation]** advice that can be changed without affecting requirements. **[Open]** needs your input (Section 15).

**Stack change to record.** The SRS (Section 1) listed React, Node.js/Express, Jest and Supertest as preferences "to be validated in technical design" (C-1). You have chosen Angular, ASP.NET Core and PostgreSQL. This design follows that choice, and the SRS testing and technology lines are updated accordingly (Section 14.3).

---

## 1. Design Drivers

These approved requirements most strongly shape the design.

| # | Driver | Source | Architectural consequence |
|---|---|---|---|
| 1 | Strict per-user data isolation | BO-6, BR-04, NFR-01, R-2, AC-13 | User identity only from the verified token; every query scoped by user; database enforces owner match; 404 for foreign ids; automated cross-user tests |
| 2 | Exact money and correct month boundaries | BR-14, R-3, AC-15, AC-16 | `numeric` decimals end to end; money as strings in JSON; one server clock in IST; calendar dates without time |
| 3 | Atomic multi-step operations | FR-01.7, FR-03.6, AC-09 | One database, one transaction scope across modules; row locking for category deletion |
| 4 | Concurrency safety | AUTH-AC-04, CAT-AC-05, CAT-AC-13 | Database constraints are the source of truth; conditional updates; deterministic lock order |
| 5 | JWT with immediate logout, refresh, rotation | Q-04, AC-05, AUTH-FR-16 to 28 | Server-side session record checked on every request; hashed refresh tokens; compare-and-swap rotation |
| 6 | Consistent dashboards and reports | DASH-FR-10, RPT-FR-13, AC-20 | Aggregates computed in the database, in one read snapshot per request |
| 7 | Performance within 3 s at 5,000 expenses per user | NFR-02, AC-24 | Targeted indexes; no cross-request caching; one request per page |
| 8 | Small, personal-scale product | A-6, C-2, C-6 | Modular monolith, no message broker, no email service, no admin tooling |
| 9 | Maintainability and testability | NFR-05, SRS Section 11 | Clear module boundaries, injectable clock, real-database integration tests |

---

## 2. Architecture Decisions

| ID | Decision | Reason and trade-off |
|---|---|---|
| D-01 | **[Decision]** Modular monolith: one ASP.NET Core Web API process, three internal modules, one database | The SRS requires atomic operations across what would otherwise be separate services (registration plus default categories; category deletion plus reassignment). Microservices would add distributed transactions, deployment and tracing cost with no business benefit at this scale (SRS Section 8 instruction). Trade-off: modules share a process and database, so boundaries are enforced by project structure and tests, not by the network. |
| D-02 | **[Decision]** Merge the SRS modules M2 and M3 into one backend module, **Ledger** (Categories and Expenses as two feature areas) | M2 and M3 depend on each other (module-breakdown finding 1). In one module the dependency is internal, no circular project reference arises, and the delete-with-reassignment transaction lives in one place. Functional specifications stay separate; only the code module is merged. |
| D-03 | **[Decision]** Three backend modules: **Identity** (M1), **Ledger** (M2 + M3), **Reporting** (C2 + M4 + M5). Cross-cutting C1 becomes a **SharedKernel** and the host | Matches how the requirements actually depend on each other (Section 6.2). |
| D-04 | **[Decision]** Single PostgreSQL database and a single EF Core `DbContext` with per-module entity configuration, one schema | Cross-module atomicity is a plain database transaction. Separate schemas or databases per module would give no benefit and would complicate transactions. |
| D-05 | **[Decision]** Reporting reads the tables directly with its own read-only queries (a query-side "read model" over the same tables) | Aggregation belongs in the database. Routing it through Ledger services would load rows into memory and risk inconsistent figures. Trade-off: Reporting is coupled to the table shape; mitigated by integration tests and keeping all such queries in one place (C2). |
| D-06 | **[Decision]** Entity Framework Core with the Npgsql provider for persistence; hand-written SQL only where EF cannot express a query (for example row locks) | Strong typing and migrations with small effort. Dapper would give more control but more boilerplate for a small schema. |
| D-07 | **[Decision]** Angular single-page application, built to static files, served on the **same origin** as the API through a reverse proxy | Same origin removes CORS, makes `SameSite=Strict` refresh cookies work, and simplifies the CSP. In local development the Angular dev server proxies `/api` to the backend. |
| D-08 | **[Decision]** Password hashing with **Argon2id** (not bcrypt) | Passwords may be up to 128 characters (FR-01.3). bcrypt silently ignores bytes beyond 72, so longer passwords would be only partly checked. Argon2id has no such limit and is the current OWASP first choice. Trade-off: needs a vetted third-party library; parameters must be tuned to the host. |
| D-09 | **[Decision]** Access token: JWT signed with HS256 using a 256-bit secret held in configuration or a secret store | One service both issues and verifies tokens, so an asymmetric key pair adds nothing. The algorithm is pinned so "none" and algorithm confusion are impossible. |
| D-10 | **[Decision]** Sessions stored in PostgreSQL (`sessions` table), checked on each protected request by primary key | Immediate logout (AC-05) requires server-side state. One indexed lookup is acceptable at this scale; Redis would add a second system for no gain. |
| D-11 | **[Decision]** Use ASP.NET Core controllers with FluentValidation, not minimal APIs or full ASP.NET Identity | Controllers give consistent filters and routing for the contract. ASP.NET Identity brings cookie sessions, roles and tables the SRS excludes (no roles, no recovery, no profile edit) and would conflict with the approved token design. |
| D-12 | **[Decision]** Keep the error format approved in the specifications: `{ "error": { "code", "message", "fields?" } }`, with an added `traceId` | Frontend and tests already rely on it. RFC 9457 ProblemDetails was considered; adopting it would change approved specifications for no functional gain. |
| D-13 | **[Decision]** API path prefix `/api`, no version number in v1 | One client, deployed together with the API. A `/v1` can be added if a second client appears. |
| D-14 | **[Decision]** Frontend state with Angular signals and services; no NgRx | Five small features, no cross-feature shared state beyond the session. A store would add ceremony. |
| D-15 | **[Decision]** Integration tests run against a real PostgreSQL instance in a container, not an in-memory substitute | Constraints, row locks, unique violations and isolation levels are central requirements (AC-23, CAT-AC-13) and behave differently in in-memory or SQLite providers. |
| D-16 | **[Recommendation]** Target current long-term-support releases: .NET 10 (LTS), EF Core 10, current stable Angular, PostgreSQL 16 or later | Avoids starting on a runtime that is about to leave support. Exact versions are set at project start. |
| D-17 | **[Recommendation]** Tailwind CSS for styling (carried over from the SRS preference) and Chart.js through an Angular wrapper for the bar and pie charts | Q-23 (library and branding) is deferred; these are sensible defaults, easy to change. |

---

## 3. High-Level Architecture

### 3.1 System context
```
  Visitor / Regular User (browser: desktop, tablet, mobile)
              |
              |  HTTPS
              v
   +----------------------------+
   |   Reverse proxy / web host |   terminates TLS, serves the built Angular files,
   |   (single origin)          |   forwards /api/* to the API
   +-------------+--------------+
        static   |  /api/*
        files    v
   +----------------------------+          +-------------------------+
   |  ASP.NET Core Web API      |  Npgsql  |  PostgreSQL             |
   |  (modular monolith)        +--------->+  users, categories,     |
   |  Identity | Ledger |       |   TLS    |  expenses, sessions,    |
   |  Reporting | SharedKernel  |          |  idempotency_keys       |
   +----------------------------+          +-------------------------+
```
No message broker, cache server, email service or third-party identity provider (C-6, C-2).

### 3.2 Trust boundaries
| Boundary | Rule |
|---|---|
| Browser to server | Everything from the browser is untrusted: validated on the server, never used to decide identity or ownership. |
| Server to database | Application connects with a least-privilege role; all values parameterised. |
| Refresh cookie | Readable only by the server (HttpOnly). The access token lives only in browser memory. |

### 3.3 Typical request flow (protected endpoint)
1. Angular service calls `/api/...`; the HTTP interceptor adds `Authorization: Bearer <access token>`.
2. Proxy forwards to the API. Pipeline: exception handling, security headers, logging with correlation id, rate limiting, authentication.
3. Authentication validates the JWT (signature, algorithm, issuer, audience, lifetime), then loads the session by session id and verifies it is active and belongs to the token's user.
4. Authorization applies the default "authenticated user" policy.
5. Controller validates the request (FluentValidation), then calls the module service with the user id taken from the verified token.
6. The service reads or writes through EF Core, in a transaction where the operation needs one.
7. Result is mapped to a response DTO or to the standard error shape.

### 3.4 Deployment view **[Recommendation]**
Hosting, CI/CD and backup are deferred (Q-22). Suggested baseline: the API in a container; the Angular build as static files behind the same reverse proxy; managed PostgreSQL with automated backups and point-in-time recovery; environments for development, test and production configured through environment variables; GitHub Actions for build, test and vulnerability scanning (SRS names Git and GitHub). Details can change without affecting this design as long as the same-origin rule holds.

---

## 4. Component Architecture

### 4.1 Frontend (Angular)

**Structure**
```
src/app/
  core/            session and infrastructure used by everything
    auth/          AuthService, TokenStore (in memory), RefreshCoordinator,
                   auth interceptor, route guards
    http/          ApiClient base, error interceptor, error-code to message mapping
    time/          IST date helpers
    layout/        AppShell (header, navigation, logout)
  shared/          reusable presentation pieces
    ui/            Money and date pipes, FormFieldError, ConfirmDialog, EmptyState,
                   Pagination, LoadingState, ErrorState (with Retry)
    charts/        BarChart, PieChart (with text alternative)
  features/
    landing/       public landing page (Log in, Register)
    auth/          LoginPage, RegisterPage
    dashboard/     DashboardPage and its cards and charts
    expenses/      ExpenseListPage, ExpenseFormPage (add and edit), ExpenseDetailPage
    categories/    CategoryListPage, DeleteCategoryDialog
    reports/       ReportsPage (filters, charts, table)
```

**Component responsibilities**
| Component | Responsibility | Spec |
|---|---|---|
| AuthService | Register, login, logout, session restore; exposes "signed in" and user as signals | AUTH-FR-08, 13, 24, 25 |
| TokenStore | Holds the access token in memory only; never writes to localStorage, sessionStorage or cookies | AUTH-FR-19, T-TOK-24 |
| RefreshCoordinator | Single in-flight refresh shared by all failed requests; handles `409 REFRESH_IN_PROGRESS` with one retry; schedules a refresh shortly before expiry as well as reacting to 401 | AUTH-FR-23, EC-13, EC-14 |
| Auth interceptor | Adds the bearer token; on 401 asks RefreshCoordinator, then repeats the request once; if refresh fails, clears state and navigates to login with a "session ended" message | AUTH-FR-23, AUTH §4.3 |
| Route guards | `authGuard`: unauthenticated to login. `guestGuard`: signed-in users on landing, login, register go to dashboard | FR-02.3, AUTH-FR-31, 35 |
| App initialiser | Before first render, calls refresh to restore the session; shows a loading state, not the login page | AUTH-FR-24, T-TOK-21 |
| Error interceptor | Converts the standard error shape to a typed error: field errors go to forms; 5xx and network errors go to a retry message; never swallows errors | Section 11 |
| Money pipe | Displays string amounts as INR with 2 decimals and Indian digit grouping; no arithmetic on floating-point values in the client | BR-14, EXP-AC-16 |
| IST date helper | Computes "today" and the current month in Asia/Kolkata for the Reports default filter; dates stay as `YYYY-MM-DD` strings, never converted through `Date` objects (avoids timezone shifts) | RPT-FR-12, Q-14 |
| Pages | One page per use case in the specifications; each calls one API service and renders loading, empty, error and success states | UC-01 to UC-10 |
| Forms | Reactive forms with the same rules as the server for fast feedback; server errors are always shown and always win | NFR-03, AC-11 |
| Expense form submission | Generates a new idempotency key when the form opens and reuses it on retries of the same submission | EXP-FR-19 |

**Routes**
| Route | Page | Guard |
|---|---|---|
| `/` | Landing (signed-in users redirected to `/dashboard`) | guest |
| `/login`, `/register` | Login, Register | guest |
| `/dashboard` | Dashboard | auth |
| `/expenses`, `/expenses/new`, `/expenses/:id`, `/expenses/:id/edit` | List, Add, Details, Edit | auth |
| `/categories` | Categories | auth |
| `/reports` | Reports | auth |
| anything else | Not-found page | none |

**Frontend rules**
- Categories are fetched when a form, dialog or filter needs them and not cached for long, so a category deleted in another tab does not linger (EC-10 in Reports, EC-12 in Expenses).
- Every protected screen handles four states: loading, empty, error with Retry, success.
- Charts render values also as text (DASH-AC-16).
- Responsive layout from 360 px; keyboard-operable dialogs (NFR-04).

### 4.2 Backend components

| Component | Kind | Responsibility |
|---|---|---|
| **Api (host)** | Project | Controllers, request and response DTOs, validators, middleware, authentication setup, rate limiting, DI composition, OpenAPI (development only), health endpoints |
| **Identity module** | Project | Registration, login, refresh, logout, password hashing, token issue, session lifecycle, throttling of failed logins |
| **Ledger module** | Project | Categories and Expenses: CRUD, validation rules, category deletion with reassignment, default category provisioning, idempotent add |
| **Reporting module** | Project | Dashboard and report queries (C2 calculation rules), month windows, zero-filling, snapshot reads |
| **SharedKernel** | Project | Money and date types, `IClock`, error types and codes, `ICurrentUser`, paging, unit of work, database exception translation |
| **Persistence** | Project | `AppDbContext`, entity configurations, migrations |
| **Background jobs** | Hosted service in Api | Periodic cleanup of expired sessions and old idempotency keys |

### 4.3 Component interaction
```
 Angular  --HTTP-->  Controllers (Api)
                        |  FluentValidation, DTO mapping
                        v
        +---------------+----------------+-----------------+
        | Identity      | Ledger         | Reporting       |
        | IIdentity...  | ICategory...   | IDashboard...   |
        |               | IExpense...    | IReport...      |
        +-------+-------+-------+--------+--------+--------+
                |               |                 |
       Identity --calls--> Ledger.ICategoryProvisioning   (registration)
                |               |                 |
                +------ SharedKernel (clock, errors, current user) ------+
                                |
                          Persistence (AppDbContext, one transaction scope)
                                |
                           PostgreSQL
```
Only one cross-module call exists in code: Identity calls Ledger's `ICategoryProvisioning` to create the seven defaults inside the registration transaction. Reporting and Ledger share no code, only tables.

---

## 5. Backend Structure

### 5.1 Solution layout
```
ExpenseTracker.sln
  src/
    ExpenseTracker.Api/                 host, composition root
      Controllers/                      AuthController, CategoriesController,
                                        ExpensesController, DashboardController,
                                        ReportsController
      Contracts/                        request and response DTOs per controller
      Validation/                       FluentValidation validators
      Middleware/                       exception handler, correlation id, security headers,
                                        status-code-to-JSON mapping
      Authentication/                   JWT setup, session validation event, current-user accessor
      BackgroundJobs/                   cleanup service
    ExpenseTracker.Identity/            Domain (User, Session), Services, TokenService,
                                        PasswordHasher, LoginThrottle
    ExpenseTracker.Ledger/              Domain (Category, Expense, IdempotencyKey), Services
                                        (CategoryService, ExpenseService),
                                        public ICategoryProvisioning
    ExpenseTracker.Reporting/           DashboardQuery, ReportQuery, MonthWindow, zero-fill helpers
    ExpenseTracker.SharedKernel/        Money, IClock, AppError and error codes, ICurrentUser,
                                        Paging, IUnitOfWork, DbExceptionTranslator
    ExpenseTracker.Persistence/         AppDbContext, entity configurations, migrations
  tests/
    ExpenseTracker.UnitTests/           validators, hashing, month windows, money, tokens
    ExpenseTracker.IntegrationTests/    API tests over a real PostgreSQL container
    ExpenseTracker.ConcurrencyTests/    parallel scenarios (may live in IntegrationTests)
  frontend/                             Angular workspace
```

### 5.2 Mapping from the SRS modules
| SRS / breakdown module | Backend module | Frontend feature |
|---|---|---|
| M1 Authentication | Identity | features/auth, features/landing, core/auth |
| M2 Category Management | Ledger (Categories) | features/categories |
| M3 Expense Management | Ledger (Expenses) | features/expenses |
| M4 Dashboard | Reporting | features/dashboard |
| M5 Reports | Reporting | features/reports |
| C1 Platform and Data Integrity | SharedKernel, Persistence, Api middleware | core/http, shared |
| C2 Spending Analytics Core | Reporting (shared query and window code) | n/a |
| C3 Web Client Shell | n/a | core/layout, shared/ui |

### 5.3 Layering and dependency rules
| Rule | Reason |
|---|---|
| Api references all modules; modules reference only SharedKernel and Persistence | Keeps the host as the only place that wires things together |
| Identity references Ledger only through `ICategoryProvisioning` (declared in SharedKernel, implemented in Ledger) | One narrow, intentional dependency; keeps Identity from knowing about expenses |
| Reporting never references Identity or Ledger code | It reads tables only |
| Controllers contain no business rules: map, call, return | Rules stay testable without HTTP |
| Services never read user ids from DTOs; they receive `userId` from `ICurrentUser` | AUTH-FR-30, AUTH-AC-20 |
| All time comes from `IClock`; no direct system clock calls | Deterministic boundary tests (DASH-AC-02, T-TOK-04) |
| An architecture test fails the build when these rules are broken | Enforces boundaries (D-01 trade-off) |

### 5.4 Request pipeline order
Forwarded headers, exception handler, HTTPS redirection and HSTS, security headers, status-code mapping to JSON, correlation id and request logging, rate limiter, routing, authentication, authorization, controllers.

### 5.5 Cross-cutting backend services
| Service | Design |
|---|---|
| `IClock` | Returns UTC now; helper converts to IST date and month window using the IANA zone `Asia/Kolkata` (time-zone data must be available on the host; ICU or tz database installed in the container). Tests use a fake clock. |
| Money | Amounts are `decimal` in code and `numeric(12,2)` in the database. JSON input accepts a string or number matching a strict pattern (digits, one optional decimal point, no sign, exponent, separators or currency symbol); output is always a string with 2 decimals. Parsing uses the invariant culture. |
| Validation | FluentValidation validators per request DTO, collecting all failures into one `VALIDATION_ERROR` response (all fields reported together, per the specifications). Server rules mirror the specifications exactly. |
| Current user | Reads `sub` and `sid` claims from the validated token only. |
| Unit of work | Wraps `AppDbContext` transactions; Identity and Ledger share one transaction during registration. |
| DB exception translator | Maps PostgreSQL error codes and constraint names to application errors (Section 11.3). |
| Retry policy | For deadlock (`40P01`) and serialization failure (`40001`) only: up to 2 retries with short delay, then a 503. |
| Throttle | In-memory sliding counters for failed logins per email and IP (see 10.7). |
| Background cleanup | Hosted service, runs daily: deletes sessions expired or revoked more than 7 days ago and idempotency keys older than 24 hours. |

### 5.6 Configuration (environment variables or secret store)
| Setting | Value / note |
|---|---|
| ConnectionStrings:Default | Least-privilege application role, TLS required |
| Jwt:SigningKey | At least 256 bits, from secret store; never in source control |
| Jwt:Issuer, Jwt:Audience | Fixed strings |
| Auth:AccessTokenMinutes | 60 |
| Auth:RefreshSlidingDays | 7 |
| Auth:RefreshAbsoluteDays | 30 |
| Auth:RefreshGraceSeconds | 10 |
| Auth:ClockSkewSeconds | 30 |
| Auth:Argon2 parameters | Memory, iterations, parallelism, tuned so a hash takes roughly 100 to 250 ms on the host |
| RateLimit:* | Values from Section 10.7 |
| Cookies:Secure | True except an explicit local-development override |
| TimeZone | Asia/Kolkata |
| Cors | Not enabled (same origin) |

---

## 6. Database Design (PostgreSQL)

### 6.1 Conventions
- Tables plural snake_case; columns snake_case.
- Primary keys: `uuid`, generated by the application as time-ordered (version 7) values for index locality. Identifiers are opaque to clients.
- All timestamps are `timestamptz` stored in UTC. `expense_date` is `date` (calendar date, no time, per A-3).
- Money is `numeric(12,2)`, never floating point (NFR-06).
- Database encoding UTF-8; one deterministic collation for the database.
- Every business rule that protects integrity is enforced in the database as well as in the application (NFR-06, AC-23).

### 6.2 Entity relationship diagram
```mermaid
erDiagram
    USERS ||--o{ CATEGORIES : owns
    USERS ||--o{ EXPENSES : owns
    USERS ||--o{ SESSIONS : has
    USERS ||--o{ IDEMPOTENCY_KEYS : has
    CATEGORIES ||--o{ EXPENSES : classifies

    USERS {
        uuid id PK
        varchar full_name
        varchar email UK
        varchar password_hash
        timestamptz created_at
        timestamptz updated_at
    }
    CATEGORIES {
        uuid id PK
        uuid user_id FK
        varchar name
        timestamptz created_at
        timestamptz updated_at
    }
    EXPENSES {
        uuid id PK
        uuid user_id FK
        uuid category_id FK
        varchar title
        numeric amount
        date expense_date
        varchar description
        timestamptz created_at
        timestamptz updated_at
    }
    SESSIONS {
        uuid id PK
        uuid user_id FK
        bytea refresh_token_hash UK
        bytea previous_refresh_token_hash
        timestamptz rotated_at
        timestamptz created_at
        timestamptz last_refreshed_at
        timestamptz expires_at
        timestamptz absolute_expires_at
        timestamptz revoked_at
    }
    IDEMPOTENCY_KEYS {
        uuid user_id PK
        varchar idempotency_key PK
        bytea request_hash
        uuid expense_id
        timestamptz created_at
    }
```
The first three entities are those in SRS Section 8 (User, Category, Expense). `sessions` is required by the approved token design (Q-04). `idempotency_keys` is required by FR-04.9.

### 6.3 Tables

**users**
| Column | Type | Constraints |
|---|---|---|
| id | uuid | Primary key |
| full_name | varchar(100) | Not null; check: equals its trimmed form and not empty |
| email | varchar(254) | Not null; check: trimmed, no whitespace; stored lower-case by the application; **unique on lower(email)** (BR-01, BR-23). See database-design.md |
| password_hash | varchar(255) | Not null; holds the encoded Argon2id hash with its parameters and salt, so parameters can be raised later |
| created_at, updated_at | timestamptz | Not null, default now |

**categories**
| Column | Type | Constraints |
|---|---|---|
| id | uuid | Primary key |
| user_id | uuid | Not null; foreign key to users (restrict on delete) |
| name | varchar(50) | Not null; check: trimmed, length 1 to 50, no control characters |
| created_at, updated_at | timestamptz | Not null |
| | | **Unique (id, user_id)**: target of the composite foreign key from expenses |
| | | **Unique index on (user_id, lower(name))**: per-user, case-insensitive uniqueness (FR-03.4, Q-07, NFR-06) |

**expenses**
| Column | Type | Constraints |
|---|---|---|
| id | uuid | Primary key |
| user_id | uuid | Not null; foreign key to users (restrict) |
| category_id | uuid | Not null |
| title | varchar(100) | Not null; check: trimmed, length 1 to 100 |
| amount | numeric(12,2) | Not null; **check amount > 0 and amount <= 9999999.99** (FR-04.3, Q-08) |
| expense_date | date | Not null; check between 1900-01-01 and 2100-12-31 (EXP-BR-04) |
| description | varchar(500) | Null allowed; empty text stored as null |
| created_at, updated_at | timestamptz | Not null |
| | | **Composite foreign key (category_id, user_id) references categories (id, user_id)**, restrict on delete. An expense can therefore never point to a missing category or another user's category (FR-03.7, FR-04.4, G-9, AC-23) |

**sessions**
| Column | Type | Constraints |
|---|---|---|
| id | uuid | Primary key; this is the session id (`sid` claim) |
| user_id | uuid | Not null; foreign key to users |
| refresh_token_hash | bytea | Not null; **unique**; SHA-256 of the current refresh token |
| previous_refresh_token_hash | bytea | Null; hash of the token replaced by the latest rotation |
| rotated_at | timestamptz | Null; time of the latest rotation (for the 10-second grace window) |
| created_at | timestamptz | Not null; login time |
| last_refreshed_at | timestamptz | Not null |
| expires_at | timestamptz | Not null; sliding limit (last refresh + 7 days, never after absolute) |
| absolute_expires_at | timestamptz | Not null; created_at + 30 days |
| revoked_at | timestamptz | Null; set on logout, reuse detection |
| | | Check: expires_at <= absolute_expires_at |

Refresh tokens are 256-bit random values; storing a plain SHA-256 hash is sufficient because they cannot be guessed or brute-forced, unlike passwords.

**idempotency_keys**
| Column | Type | Constraints |
|---|---|---|
| user_id | uuid | Part of the primary key; foreign key to users |
| idempotency_key | varchar(128) | Part of the primary key |
| request_hash | bytea | Not null; SHA-256 of the normalised request body |
| expense_id | uuid | Not null; the expense created. No foreign key, so deleting the expense does not break replay |
| created_at | timestamptz | Not null; rows older than 24 hours are removed |

### 6.4 Indexes
| Index | Columns | Serves |
|---|---|---|
| ix_expenses_user_date | expenses (user_id, expense_date desc, created_at desc, id desc), including amount and category_id | Expense list and its 20-per-page order (FR-04.7); recent five; month sums by date range; report range scans |
| ix_expenses_user_category | expenses (user_id, category_id) | Counting and reassigning a category's expenses; category filter |
| ux_categories_user_lowername | categories (user_id, lower(name)), unique | Uniqueness and lookup |
| ux_users_email | users (lower(email)), unique | Login lookup and duplicate prevention |
| ux_sessions_refresh_hash | sessions (refresh_token_hash), unique | Refresh lookup |
| ix_sessions_previous_hash | sessions (previous_refresh_token_hash) | Reuse detection |
| ix_sessions_user | sessions (user_id) | Housekeeping |
| (primary key) | sessions (id) | Per-request session check |

At 5,000 expenses per user these satisfy NFR-02 and AC-24 comfortably; the covering columns let month and range sums avoid reading the table rows.

### 6.5 Requirement to constraint map
| Requirement | Database enforcement |
|---|---|
| BR-01 unique email, BR-23 normalisation | unique index on lower(email), check trimmed; stored lower-case by the application |
| BR-05 unique category name per user | unique (user_id, lower(name)) |
| FR-03.7, BR-08, G-9 category owner equals expense owner | composite foreign key (category_id, user_id) |
| BR-07, FR-04.3 amount | not null, check > 0 and <= 9999999.99, numeric(12,2) |
| EXP-BR-04 date range | check on expense_date |
| BR-04 ownership | user_id not null with foreign keys on every business table |
| AC-23 | The three checks above reject bad rows even from direct SQL |
| BR-22 session limits | check expires_at <= absolute_expires_at, plus application rules |

### 6.6 Transactions and concurrency

| Operation | Design |
|---|---|
| **Registration** | One transaction: insert user, insert the seven default categories, insert session. A duplicate email raises a unique violation on `ux_users_email`, translated to `409 EMAIL_ALREADY_REGISTERED`. The database, not a pre-check, decides (AUTH-AC-04). Any failure rolls back everything (AUTH-AC-01). |
| **Create or rename category** | Insert or update; a unique violation on the name index becomes `409 CATEGORY_NAME_EXISTS` (CAT-AC-05). Renaming a category to a different-case form of its own name is not a conflict because the index ignores the row itself. |
| **Create or update expense** | Single statement. A foreign-key violation (category deleted meanwhile, or foreign) becomes a `400` field error on the category. A pre-check "user has any category" gives `409 CATEGORY_REQUIRED` first (EXP-FR-11). |
| **Delete category with reassignment** | One transaction, read committed: (1) lock the target and replacement category rows with `SELECT ... FOR UPDATE`, **in id order**, scoped to the user; (2) verify both exist, differ, and belong to the user; (3) if the target has expenses and no replacement was given, stop with `REPLACEMENT_REQUIRED`; (4) update the target's expenses to the replacement; (5) delete the target; (6) commit. The row lock conflicts with the key-share lock that every expense insert or update takes through the foreign key, so a concurrent expense write either finishes first and is moved in step 4, or waits and then fails the foreign key as "invalid category". No orphan is possible (CAT-FR-19, CAT-AC-13). Locking in id order prevents the A-to-B and B-to-A deadlock (EC-08); a deadlock or serialization error, should one still occur, is retried twice. |
| **Refresh rotation** | A single conditional update: set new hash, move current to previous, set rotated_at, extend expiry capped by the absolute limit, **where session id matches, current hash equals the presented token's hash, session is not revoked and not expired**. One affected row means success. Zero rows means the token was not current: if it equals `previous_refresh_token_hash` and `rotated_at` is within 10 seconds, return `409 REFRESH_IN_PROGRESS` without revoking; otherwise treat as reuse, set `revoked_at`, return 401 (AUTH-FR-22, EC-14, EC-15). This compare-and-swap makes two simultaneous refreshes safe. |
| **Logout** | Update `revoked_at` where session id matches and not already revoked; idempotent. |
| **Idempotent add** | In one transaction: insert the idempotency row first, then the expense, then commit. A second request with the same key blocks on the unique key until the first commits, then reads the stored result and returns it. A different request hash with the same key returns `422 IDEMPOTENCY_KEY_REUSED`. |
| **Update expense** | Single `update ... where id and user_id`; zero rows means 404. Last write wins (EXP-BR-07). |
| **Dashboard and report reads** | One **read-only, repeatable-read** transaction per request, so all queries of one response see the same snapshot (DASH-FR-10, RPT-FR-13, AC-20). |

### 6.7 Migrations and operations
- Schema is created and changed only by EF Core migrations, applied by a deployment step with a separate migration role, not at application start in production.
- The application's database role has only select, insert, update and delete on the five tables.
- Backups, retention and recovery follow Q-22 and Q-19 (deferred). **[Recommendation]** daily automated backups with point-in-time recovery, tested restores, and encryption at rest. v1 has no account deletion, so personal data is retained until a policy is agreed (Q-19).

---

## 7. Query Design for Dashboard and Reports (C2)

All amounts are summed with exact decimals in the database. Month windows are half-open date ranges `[first day, first day of next month)`, computed from the IST date, so indexes on `expense_date` are used.

**Dashboard (one snapshot, four queries)**
| Query | Result used for |
|---|---|
| Monthly buckets: sum and count grouped by month over the 6-month window (first day of month minus 5 months up to the end of the current month) | Current-month total and count, previous-month total, monthly bar chart. Empty months are added as zero in the application so exactly 6 entries are returned (DASH-AC-05) |
| Category totals for the current month, joined to category name, only totals above zero, largest first | Pie chart and, in the application, highest category with all ties (Q-11) |
| Five most recent: expenses dated today (IST) or earlier ordered by expense date, created time, id descending, limit 5, joined to category name | Recent list (FR-05.7 as clarified) |
| Existence check: user has any expense | `hasAnyExpenses` flag for empty states (DASH-FR-11) |

**Report (one snapshot, four queries)**
| Query | Result used for |
|---|---|
| Total and count for the selection (date range, optional category) | `total`, `transactionCount` |
| Category totals for the selection | Category-wise spending |
| Totals grouped by month for the selection | Trend; every month between the start and end months is present, zero-filled in the application (RPT-AC-06) |
| One page of matching expenses (20, ordered as in the specification) with category name | Transactions list; `totalItems` comes from the first query's count |

Because total, breakdown and trend are all computed over all matching rows by the database in one snapshot, they always agree with each other and with the sum of all pages (RPT-AC-05).

---

## 8. API Design

### 8.1 Conventions
| Topic | Rule |
|---|---|
| Base path | `/api`, JSON only, UTF-8 |
| Authentication | `Authorization: Bearer <access token>` on every endpoint except those marked public |
| Identity | Taken from the token only (AUTH-FR-30) |
| Money | Strings with 2 decimals in responses |
| Dates and months | `YYYY-MM-DD`, `YYYY-MM`; timestamps ISO 8601 with offset |
| Ids | Opaque strings (uuid). A malformed id is treated as not found |
| Paging | `page` (default 1); fixed size 20 |
| Caching | `Cache-Control: no-store` on all API responses |
| Unknown JSON fields | Ignored; wrong types rejected |
| Content type | `application/json` required for requests with a body; otherwise `415` |
| Body size | Limited (for example 16 KB) |
| Error body | Standard shape (Section 8.4) |
| Unknown routes and methods | 404 and 405 in the standard shape; no profile, password-change or recovery routes exist (AUTH-FR-32, AC-32) |

### 8.2 Endpoint catalogue
Request and response bodies, validation messages and examples are defined in the module specifications and are not repeated here.

| # | Method and path | Module | Auth | Success | Defined in |
|---|---|---|---|---|---|
| 1 | POST /api/auth/register | Identity | Public | 201 | authentication.md §7.2 |
| 2 | POST /api/auth/login | Identity | Public | 200 | authentication.md §7.2 |
| 3 | POST /api/auth/refresh | Identity | Refresh cookie | 200 | authentication.md §7.2 |
| 4 | POST /api/auth/logout | Identity | Refresh cookie or access token | 204 | authentication.md §7.2 |
| 5 | GET /api/categories | Ledger | Required | 200 | category-management.md §7 |
| 6 | GET /api/categories/{id} | Ledger | Required | 200 | same |
| 7 | POST /api/categories | Ledger | Required | 201 | same |
| 8 | PUT /api/categories/{id} | Ledger | Required | 200 | same |
| 9 | DELETE /api/categories/{id}?replacementCategoryId={id} | Ledger | Required | 200 | same |
| 10 | GET /api/expenses?page={n} | Ledger | Required | 200 | expense-management.md §7 |
| 11 | GET /api/expenses/{id} | Ledger | Required | 200 | same |
| 12 | POST /api/expenses (optional `Idempotency-Key` header) | Ledger | Required | 201 | same |
| 13 | PUT /api/expenses/{id} | Ledger | Required | 200 | same |
| 14 | DELETE /api/expenses/{id} | Ledger | Required | 204 | same |
| 15 | GET /api/dashboard | Reporting | Required | 200 | dashboard.md §7 |
| 16 | GET /api/reports?startDate&endDate&categoryId&page | Reporting | Required | 200 | expense-reports.md §7 |
| 17 | GET /health/live, GET /health/ready | Host | Public | 200 / 503 | Operational; reveals no data |

### 8.3 Status codes used
200, 201, 204 for success. 400 validation or malformed input. 401 unauthenticated or invalid credentials. 404 not found (including another user's resource). 405, 415. 409 conflicts. 422 idempotency key reuse. 429 rate limited. 500 unexpected. 503 temporarily unavailable.

### 8.4 Error contract and code catalogue
```
{ "error": { "code": "VALIDATION_ERROR", "message": "...", "fields": [ { "field": "...", "message": "..." } ], "traceId": "..." } }
```
`fields` appears only for validation errors; `traceId` is the correlation id also written to the logs.

| Code | Status | Raised by |
|---|---|---|
| VALIDATION_ERROR | 400 | Any invalid input (all failing fields listed) |
| BAD_REQUEST | 400 | Malformed JSON or wrong types ("The request could not be understood.") |
| INVALID_REPLACEMENT | 400 | Category delete with missing, foreign or same replacement |
| UNAUTHENTICATED | 401 | Missing, invalid, expired, revoked token or session; failed refresh |
| INVALID_CREDENTIALS | 401 | Login failure (identical for unknown email and wrong password) |
| NOT_FOUND | 404 | Missing or not owned resource; unknown route |
| METHOD_NOT_ALLOWED | 405 | Wrong method |
| UNSUPPORTED_MEDIA_TYPE | 415 | Body not JSON |
| EMAIL_ALREADY_REGISTERED | 409 | Registration |
| CATEGORY_NAME_EXISTS | 409 | Category create or rename |
| REPLACEMENT_REQUIRED | 409 | Category delete |
| NO_REPLACEMENT_AVAILABLE | 409 | Category delete |
| CATEGORY_REQUIRED | 409 | Add expense with zero categories |
| REFRESH_IN_PROGRESS | 409 | Benign refresh race |
| IDEMPOTENCY_KEY_REUSED | 422 | Same key, different body |
| RATE_LIMITED | 429 | Throttling, with `Retry-After` |
| INTERNAL_ERROR | 500 | Unexpected failure |
| SERVICE_UNAVAILABLE | 503 | Database unavailable, retries exhausted |

---

## 9. Authentication and Authorization Design

### 9.1 Token model
| Item | Design |
|---|---|
| Access token | JWT, HS256 pinned. Claims: `sub` (user id), `sid` (session id), `iat`, `nbf`, `exp` (60 minutes), fixed `iss` and `aud`. No name or email inside. Returned in the response body; kept in browser memory only |
| Clock tolerance | 30 seconds. With the 60-minute lifetime, a token is accepted up to T+60:30 and rejected at T+61 minutes, which satisfies AUTH-AC-06 and T-TOK-25 **[Decision]** |
| Refresh token | 32 random bytes from a cryptographically secure generator, base64url. Delivered only as a cookie. Stored only as a SHA-256 hash |
| Refresh cookie | Name `rt`; `HttpOnly`; `Secure`; `SameSite=Strict`; `Path=/api/auth`; no `Domain`; `Max-Age` equal to the remaining sliding lifetime, never beyond the absolute limit |
| Session | One row in `sessions` per login or registration (AUTH-FR-16) |

### 9.2 Flows
**Register / login.** Validate input, throttle check, verify credentials or create user, create session, issue access token, set refresh cookie, return user and token. On login failure, always run a password verification against a dummy hash when the email is unknown so response time does not reveal whether the email exists (AUTH-BR-07).

**Protected request.** JwtBearer validates signature, pinned algorithm, issuer, audience, lifetime. An `OnTokenValidated` step then loads the session by `sid` and checks: exists, `user_id` equals `sub`, `revoked_at` is null, `now < expires_at` and `now < absolute_expires_at`. Any failure produces `401 UNAUTHENTICATED`. This makes logout take effect immediately (AUTH-AC-11) and ties access tokens to session limits (AUTH-BR-04).

**Refresh.** Read cookie, hash it, run the compare-and-swap in Section 6.6. Success: new access token, new cookie, extended sliding expiry. Missing, unknown, expired: 401 and clear the cookie. Rotated token within 10 seconds: 409. Rotated token later: revoke session, 401.

**Logout.** Identify the session from the refresh cookie; if absent, from the access token's `sid` (signature checked, expiry ignored). Revoke, clear cookie, return 204. Always 204 (AUTH-FR-28).

**Session end rules.** Earliest of logout, 7 days since last refresh, 30 days since login, reuse detection (AUTH-BR-06).

### 9.3 CSRF and cross-origin protection
- API calls authenticate with a header token, which browsers never attach automatically, so they are not CSRF-prone.
- The only cookie-authenticated endpoints are refresh and logout. They are protected by `SameSite=Strict`, the narrow cookie path, POST-only, and an **Origin header check** that rejects requests from other origins **[Recommendation]** (T-TOK-23).
- No CORS is enabled because the app is same-origin.

### 9.4 Authorization
| Aspect | Design |
|---|---|
| Roles | One implicit role, the authenticated user. No administrator (C-2). No role table |
| Default policy | **Deny by default**: a fallback authorization policy requires an authenticated user on every endpoint. Only register, login, refresh, logout and health are explicitly anonymous |
| Resource ownership | Every query on categories, expenses, sessions or idempotency keys includes `user_id` taken from `ICurrentUser`. A resource that does not match is reported as `404`, identical to a nonexistent resource (AC-13, CAT-AC-14, EXP-AC-14) |
| Defence in depth | Composite foreign key (owner match), per-endpoint cross-user integration tests, architecture test that forbids reading user ids from DTOs. PostgreSQL row-level security was considered and rejected as unnecessary complexity at this scale |
| Reporting | Every aggregate has a user filter; a test seeds a second user and asserts no effect (DASH-AC-09, RPT-AC-11) |

### 9.5 Password handling
Argon2id with a unique random salt per hash; parameters in configuration and encoded in the hash. Password length 8 to 128 characters validated before hashing; passwords over 128 characters are rejected without hashing at login (EC-10). No trimming. A concurrency limit on simultaneous hashing operations protects CPU. Hashes are upgraded on successful login when parameters change **[Recommendation]**.

### 9.6 Rate limiting
| Endpoint | Limit (from authentication.md §7.3, confirmed) | Mechanism |
|---|---|---|
| Login | 10 **failed** attempts per 15 minutes per email and IP, plus a higher cap per IP | Custom in-memory counter that counts failures only, because the built-in limiter counts all requests |
| Register | 5 per hour per IP | Built-in rate limiter |
| Refresh | About 30 per minute per session | Built-in rate limiter |
Exceeded limits return `429 RATE_LIMITED` with `Retry-After`. The in-memory approach is correct for a single API instance; running several instances needs shared counters (database or distributed cache). Hosting is undecided (Q-22), so this is noted as a scaling constraint.

---

## 10. Error Handling Strategy

### 10.1 Principles
1. Every failure produces the standard error body; no HTML error pages or framework default bodies reach the client.
2. Expected failures (validation, conflict, not found) are normal results, not exceptions that are logged as errors.
3. Unexpected failures return a generic message and a `traceId`; details only in logs.
4. A failed operation never leaves partial data (transactions) and never loses the user's input in the interface.
5. A temporary server error is never treated as a credential failure (E-20).

### 10.2 Backend layers
| Layer | Handling |
|---|---|
| Model binding and JSON | Invalid body or wrong types: `BAD_REQUEST`. Custom model-state response factory so the framework default is never returned |
| Validation | FluentValidation collects every failing field into one `VALIDATION_ERROR` |
| Application services | Return typed results for business outcomes (for example category name exists, replacement required) which controllers map to codes |
| Persistence | DB exceptions translated centrally (10.3) |
| Framework statuses (401, 403, 404, 405, 415, 429) | Status-code middleware writes the standard JSON body |
| Global exception handler | Anything else: log with trace id, return `INTERNAL_ERROR` 500 |

### 10.3 Database error translation
| PostgreSQL error | Condition | Result |
|---|---|---|
| 23505 unique violation | `ux_users_email` | 409 EMAIL_ALREADY_REGISTERED |
| 23505 | `ux_categories_user_lowername` | 409 CATEGORY_NAME_EXISTS |
| 23505 | idempotency key primary key | Replay or 422, as in 6.6 |
| 23503 foreign key violation | expense to category | 400 VALIDATION_ERROR on `categoryId` ("Select a valid category.") |
| 23514 check violation | any | 500 (the validators should have prevented it); logged as a defect |
| 40P01 deadlock, 40001 serialization failure | any | Retry up to 2 times, then 503 |
| Connection failure, timeout (57014, 08xxx, 53300) | any | 503 SERVICE_UNAVAILABLE, nothing changed |

### 10.4 Frontend handling
| Error | Behaviour |
|---|---|
| `VALIDATION_ERROR` with fields | Shown next to the fields; entered data kept |
| 401 on a protected call | One silent refresh and one repeat; if refresh fails, clear session, go to login with "Your session has ended. Please log in again." |
| `REFRESH_IN_PROGRESS` | Retry once after the cookie updates |
| `INVALID_CREDENTIALS` | Generic message on the login form |
| 409 and 400 business codes | Specific message from the specification (for example "Create a category first.") |
| `RATE_LIMITED` | Message with the wait time from `Retry-After` |
| 5xx, 503, network failure | Error state with Retry on read pages (never zeros, DASH-FR-15, RPT-FR-19). On a write whose outcome is unknown, tell the user to check the list before retrying; add-expense retries reuse the same idempotency key |
| Unexpected client error | Global Angular error handler shows a generic message and logs to the console in development |

### 10.5 Logging of errors
Structured logs (JSON) with correlation id, route, status, error code, user id and session id (never email, password, token or hash). 4xx at information level, 5xx at error level. `traceId` links the user-visible error to the log entry.

---

## 11. Security Considerations

| # | Area | Measure | Source |
|---|---|---|---|
| S-01 | Transport | HTTPS everywhere in deployed environments; HSTS; HTTP redirected; database connection uses TLS | NFR-01 |
| S-02 | Password storage | Argon2id, per-hash salt, tuned parameters; no plain or reversible storage; hash never returned or logged | FR-01.5, AC-03 |
| S-03 | Token storage | Access token in memory only; refresh token in HttpOnly, Secure, SameSite=Strict, path-limited cookie; refresh hashed in the database | Q-04 |
| S-04 | Token integrity | Pinned algorithm, issuer and audience checked, short lifetime, per-request session check, rotation with reuse detection | AC-31, AC-05 |
| S-05 | Signing key | 256-bit secret from a secret store or environment, not in source control; rotation by supporting two keys with a key id for an overlap period **[Recommendation]**. Rotating only invalidates access tokens; sessions survive through refresh | NFR-01 |
| S-06 | Authorization | Deny by default; ownership filter on every query; composite foreign key; 404 for foreign resources; no existence leaks | BR-04, AC-13 |
| S-07 | Injection | EF Core and parameterised SQL only; no string-built SQL; validated inputs; fixed sort options (no client-chosen sort column) | NFR-01 |
| S-08 | XSS | Angular's template escaping; no `innerHTML` with user data; strict Content-Security-Policy (no inline scripts, same-origin sources); user text stored as plain data | EC-08, EC-17 |
| S-09 | Security headers | CSP, `X-Content-Type-Options: nosniff`, `Referrer-Policy: no-referrer`, `frame-ancestors 'none'` (clickjacking), `Permissions-Policy`, `Cache-Control: no-store` on API responses | NFR-01 |
| S-10 | CSRF | Header-token API; SameSite and Origin check for cookie endpoints | Section 9.3 |
| S-11 | Account enumeration | Identical login responses and similar timing; registration reveals existing email only because AC-02 requires it (accepted trade-off, AUTH-BR-08) | FR-02.2 |
| S-12 | Brute force and abuse | Failed-login throttling, registration and refresh limits, request size limits, concurrency cap on hashing | NFR-01, Q-20 |
| S-13 | Mass assignment | Separate request DTOs; user id, timestamps, ids never bound from the body | EXP-FR-13, CAT-FR-23 |
| S-14 | Information leakage | Generic 500 messages; no stack traces; Swagger/OpenAPI only in development; health endpoints reveal no data; server version header removed | NFR-01 |
| S-15 | Logging | No passwords, tokens, hashes, emails in logs; correlation id; failed logins, reuse detection and rate-limit hits are logged | AUTH-AC-21 |
| S-16 | Database access | Application role limited to DML on five tables; migration role separate; no superuser use; secrets from the secret store | NFR-01 |
| S-17 | Dependencies | Locked versions, automated vulnerability scanning for NuGet and npm packages in CI, regular updates | **[Recommendation]** |
| S-18 | Personal data | Name and email are personal data. Minimised (no extra attributes such as user agent or IP stored), encrypted in transit and at rest (managed database). Retention and deletion policy open (Q-19) | SRS Section 5, Q-19 |
| S-19 | Availability | Pagination bounds, indexed queries, connection pooling, timeouts on database commands | NFR-02 |
| S-20 | Secrets in the client | None: the Angular build contains no secrets, only the same-origin API path | NFR-01 |

---

## 12. Observability, Testing and Delivery

### 12.1 Observability
- Structured logging (for example Serilog) with request logging, correlation id returned as `traceId`.
- Health checks: liveness, and readiness including a database check.
- **[Recommendation]** basic metrics (request rate, error rate, latency, login failures) when hosting is chosen (Q-22).

### 12.2 Test strategy (replaces the Jest/Supertest wording of the SRS)
| Level | Tooling **[Recommendation]** | Covers |
|---|---|---|
| Backend unit | xUnit, fake clock | Validators, month windows, money parsing, token and session rules, password policy |
| Backend integration and API | xUnit with `WebApplicationFactory` over a real PostgreSQL container | All endpoints, error shapes, cross-user isolation, constraints (AC-23), transactions, rollback on injected failure |
| Concurrency | Parallel scenarios in the same harness | Duplicate email, duplicate category, delete versus create, A-to-B and B-to-A deletes, two refreshes, idempotent add |
| Architecture | Dependency rule tests | Section 5.3 rules |
| Frontend unit and component | Jest (as the SRS preferred) with the Angular testing utilities | Forms, pipes, interceptors, RefreshCoordinator, guards |
| End to end | Playwright | Registration to dashboard, session renewal, logout, category delete flow, reports filters, responsive widths |
| Security | Automated checks plus manual review | Headers, cookie flags, token tampering, enumeration |
| Performance | Seed 5,000 expenses, measure dashboard and report | AC-24 |

The test scenario IDs in the module specifications remain the acceptance source; each is implemented at the level shown in its "Level" column (the "Jest and Supertest" label in those files means "automated API test").

### 12.3 Delivery **[Recommendation]**
Pipeline on GitHub: build, unit and integration tests with a PostgreSQL service container, frontend lint and tests, dependency vulnerability scan, container image build. Deploy by applying migrations first, then the API image and static files. Rollback by redeploying the previous image; migrations are written so the previous release still works for one version (expand then contract).

---

## 13. Traceability

| Requirement area | Design element |
|---|---|
| FR-01 Registration | Identity module; one-transaction registration (6.6); Argon2id (D-08); defaults via Ledger `ICategoryProvisioning` |
| FR-02 Login and logout | Token model, session table, per-request session check, logout revocation (9.1, 9.2) |
| FR-03 Categories | Ledger; unique name index; locked delete with reassignment (6.6) |
| FR-04 Expenses | Ledger; constraints and composite foreign key (6.3); idempotency table |
| FR-05 Dashboard | Reporting; four queries in one snapshot (7) |
| FR-06 Reports | Reporting; same query code and snapshot (7) |
| NFR-01 Security | Section 11; Section 9 |
| NFR-02 Performance | Indexes (6.4); aggregate queries (7); no cross-request cache |
| NFR-03, NFR-04 Usability, responsive | Frontend rules (4.1) |
| NFR-05 Maintainability | Modular monolith, dependency rules, tests (D-01, 5.3, 12.2) |
| NFR-06 Data integrity | Constraint map (6.5) |
| BR-09, Q-14 Timezone | `IClock` and IST month windows (5.5, 7) |
| BR-14 Exact money | `numeric(12,2)`, decimal strings (5.5) |
| Q-04 Token design | Sections 9.1 to 9.3 and D-09, D-10 |
| FR-04.9 Idempotency | `idempotency_keys` and transaction design (6.3, 6.6) |
| AC-13, AC-23 | Authorization design (9.4); constraint map (6.5) |

---

## 14. Impact on Other Documents

### 14.1 Entities
The SRS data entities (User, Category, Expense) gain two technical entities, **Session** and **IdempotencyKey**, which exist for approved functional reasons (Q-04, FR-04.9) and carry no user-visible data.

### 14.2 Module breakdown
Backend modules are Identity, Ledger and Reporting; the SRS and specification modules (M1 to M5, C1 to C3) stay the functional view. A mapping is given in Section 5.2.

### 14.3 SRS updates made with this design
| SRS item | Change |
|---|---|
| Section 1 technology preferences | Changed from React, Node.js/Express, Jest and Supertest to Angular, ASP.NET Core, PostgreSQL, REST; Tailwind CSS, Git/GitHub and Claude Code retained |
| C-1 | Notes that the technical design has validated and changed the stack |
| Section 11 and AC-25 | Test tools: xUnit and WebApplicationFactory (backend), Jest (frontend unit), Playwright (end to end) |
| Section 8 entity table | Note on the two technical entities |
| Change log | v1.12 |

---

## 15. Assumptions, Recommendations and Open Items

**Status (2026-12-14): items 1 to 13 are CONFIRMED by the requester, and all recommendations in this document are adopted as written.** For items 10 and 11 this means the baseline recommendations are adopted (deployment baseline in Section 3.4; backups and retention in Section 6.7: retain data until a policy is agreed, no account deletion in v1). The underlying SRS questions Q-22 and Q-19 stay in the deferred list and can be revisited without changing this design. Labels in the table show each item's original status; treat each as a confirmed decision.

| # | Item | Label | Impact if changed |
|---|---|---|---|
| 1 | Merge M2 and M3 into one backend module (Ledger) | Decision D-02 | Only code structure; specifications unaffected |
| 2 | Argon2id rather than bcrypt because of the 72-byte limit versus 128-character passwords | Decision D-08 | Library choice only |
| 3 | Same-origin deployment behind a reverse proxy | Decision D-07 | If a separate domain is needed: add CORS, revisit SameSite and cookie path |
| 4 | Access-token clock tolerance 30 seconds (the specification suggested "for example 60") so a token is rejected at T+61 minutes | Decision | Test values |
| 5 | Sessions and idempotency keys stored in PostgreSQL | Decision D-10 | Redis only needed if scaled out heavily |
| 6 | In-memory failed-login counters, correct for one API instance | Recommendation | Shared store needed before running several instances |
| 7 | No API version segment in v1 | Decision D-13 | Path change later |
| 8 | .NET 10 LTS, current Angular and PostgreSQL 16 or later | Recommendation | Version numbers |
| 9 | Chart.js wrapper and Tailwind CSS | Recommendation (Q-23 deferred) | UI libraries only |
| 10 | Hosting, CI/CD, backup specifics | Open (Q-22 deferred) | Deployment section |
| 11 | Data retention and account deletion | Open (Q-19 deferred) | Policy and possibly a deletion feature |
| 12 | Origin-header check on refresh and logout | Recommendation | Extra defence only |
| 13 | Rehash passwords on login when Argon2 parameters change | Recommendation | Operations |

---

## 16. Next Steps

1. Done: design reviewed and Section 15 confirmed.
2. Produce the detailed API contract (OpenAPI description) and the database migration plan from this design.
3. Define the implementation roadmap and acceptance gates (SRS working sequence step 15).
4. Begin implementation module by module in the order Foundation (SharedKernel, Persistence), Identity, Ledger, Reporting, and the matching frontend features.

---

## 17. Implementation Decisions Log (Phase 1, Authentication)

Decisions made while implementing M1. None changes an approved requirement; each refines or records a detail the design left open.

| # | Decision | Reason |
|---|---|---|
| ID-01 | Target **.NET 9** (the SDK installed on the development machine) instead of .NET 10. D-16 says versions are fixed at project start; moving to .NET 10 later is a framework bump | Only the .NET 9 SDK was available |
| ID-02 | Backend lives in `backend/` (`backend/ExpenseTracker.sln`, `backend/src`, `backend/tests`); `frontend/` and a top-level `tests/` (Playwright, later) sit beside it | Matches the repository folders created for the project |
| ID-03 | Entities `User` and `Session` live in **Persistence** (not in the Identity module) | Persistence must not reference modules, and modules reference Persistence; entities in Identity would create a cycle. Identity keeps the behaviour (services), Persistence holds the shape |
| ID-04 | Services return `Result<T>` with an `AppError` (code, status, message, fields) for expected failures; only unexpected failures throw | Principle 10.1 (2); one mapping point in the API |
| ID-05 | Added error code `FORBIDDEN` (403) for the Origin check on refresh and logout (Section 9.3 recommendation) | The recommendation named no response |
| ID-06 | Per-IP failed-login cap = **50 per 15 minutes** (the specification said "a higher cap"); a successful login clears the email+IP counter but not the IP counter | Numbers were left open; both are configuration (`RateLimit:*`) |
| ID-07 | Login rehashes the password when Argon2 parameters changed (confirmed recommendation 13); this is the only update ever made to a `users` row in v1 | Keeps the hash current without a password-change feature |
| ID-08 | Configuration is read lazily through `IOptions`; development uses an ephemeral JWT signing key generated per process, production refuses to start without a key of at least 32 bytes | No secret is ever committed; fail fast in production |
| ID-09 | `ForwardedHeaders` are trusted only when `Hosting:UseForwardedHeaders=true`, to be set only when the API is reachable solely through the reverse proxy | Otherwise a client could spoof its IP and bypass the throttles |
| ID-10 | Request body limit 16 KB, enforced by a middleware on `Content-Length` and by Kestrel for chunked bodies; oversize returns `BAD_REQUEST` | Section 8.1; no 413 code in the catalogue |
| ID-11 | The refresh compare-and-swap is one raw SQL `UPDATE` (so it can use `LEAST(...)` against the row's absolute expiry); everything else uses EF Core | Section 6.6 requires a single conditional statement |
| ID-12 | Not built in this phase (belong to other phases): Money type, IST month windows, GitHub Actions CI, idempotency-key cleanup | Not needed by Authentication; tracked in the implementation plan |
| ID-13 | Unknown paths, and known paths called with the wrong method, return **404** (a catch-all anonymous fallback), not 401 or 405 | The deny-by-default policy would otherwise answer 401 for non-existent routes such as `/api/auth/change-password`, contradicting AC-32 |
| ID-14 | `backend/nuget.config` pins restore to nuget.org; `DesignTimeDbContextFactory` lets `dotnet ef` run from Persistence (`dotnet tool run dotnet-ef`, local tool manifest) | Reproducible restore; migrations without a startup-project dependency |
| ID-15 | Frontend uses **Angular 21** (not the newest release) and **Vitest** (Angular's built-in `@angular/build:unit-test` runner) instead of Jest | The dev machine's Node 22.20 is too old for Angular CLI 22; Vitest is the CLI default and needs no extra tooling. Move to the latest Angular when Node is upgraded |
| ID-16 | Frontend lives in `frontend/`; the dev server proxies `/api` and `/health` to `http://localhost:5245` (`proxy.conf.json`), keeping the same-origin model with no CORS | Matches Section 4 hosting and the backend Origin check on refresh/logout |
| ID-17 | The auth state is `SessionStore` (signals, in memory only). `AuthService`, `RefreshCoordinator` (single flight, one retry on 409 `REFRESH_IN_PROGRESS`, timer 120 s before expiry, retry every 30 s on temporary failure) and `authInterceptor` (one repeat after 401) build on it | Implements 4.1; a temporary 5xx/network failure never logs the user out |
| ID-18 | Client-side validation (`auth-rules.ts`) mirrors the server rules for fast feedback; server field errors always override and clear when the field is edited | Authentication spec 6.1, AUTH-AC-22 |
| ID-19 | npm 10.9 bundled with this Node fails on this project's tree; installs were done with `npx npm@11 install` | Tooling workaround only; no effect on the code |
| ID-20 | **Phase 2 is being built in the plan's order, not all at once.** M2 Category Management is built first and in full, including delete-with-reassignment. M3 (expense create/edit/list/delete, idempotency) is not started | The user asked for the Category module. Implementation plan 2.2 recommends 2a/2b/2c; the M2 specification's list counts and delete cannot be tested without an expenses table, so only the table is created now |
| ID-21 | The `expenses` table, entity and composite foreign key `fk_expenses_category_owner` are created in the M2 migration (`AddCategoriesAndExpenses`). No expense endpoints, services or validators exist yet. Tests insert expenses directly through the DbContext or SQL | Needed for expense counts, the reassignment and AC-23. M3 adds behaviour on top of a table that already matches database-design.md |
| ID-22 | New backend project `ExpenseTracker.Ledger` (references SharedKernel and Persistence only; enforced by `LayeringTests`). `AddLedgerModule()` is called after `AddIdentityModule()` and replaces the Phase 1 no-op `ICategoryProvisioning` with the real one | Section 5.3; Identity still never references Ledger |
| ID-23 | Default categories are added to the shared DbContext by `CategoryProvisioning` and saved by the registration transaction in Identity, so user, seven categories and session commit or roll back together | AUTH-FR-07, CAT-FR-01 |
| ID-24 | Category delete: one read-committed transaction. Target and replacement rows are locked `FOR UPDATE` in id order (raw SQL through EF), then expenses are moved with `ExecuteUpdate` and the category removed with `ExecuteDelete`. Retried up to twice on deadlock/serialization failure (`DbRetry`) | Section 6.6; proven by the A-to-B / B-to-A and delete-versus-insert tests |
| ID-25 | Delete decision order, where the specification left it open: (1) not found/not owned, 404; (2) no expenses, delete and ignore any replacement; (3) expenses but no other category, 409 `NO_REPLACEMENT_AVAILABLE` (also when a replacement was supplied); (4) no replacement, 409 `REPLACEMENT_REQUIRED`; (5) malformed, foreign, missing or same-as-target replacement, one identical 400 `INVALID_REPLACEMENT`. A non-GUID id in the path is 404; a non-GUID replacement is `INVALID_REPLACEMENT` | CAT-FR-13/14/17, CAT-AC-08, CAT-AC-14 |
| ID-26 | Moving expenses also sets their `updated_at` | The category of an expense changed |
| ID-27 | EF's convention creates two extra non-unique indexes on foreign-key columns (`IX_categories_user_id`, `IX_expenses_category_id_user_id`) that database-design.md does not list. They are kept for now | Harmless at the planned volume. Revisit with the seeding and performance work (Phase 6) |
| ID-28 | A new error-code set was added to `ErrorCodes`: `CATEGORY_NAME_EXISTS`, `REPLACEMENT_REQUIRED`, `NO_REPLACEMENT_AVAILABLE`, `INVALID_REPLACEMENT`. A duplicate-name error also carries a `name` field entry so the UI shows it beside the input | Section 8.4 |
| ID-29 | Frontend Categories screen: `/categories` (auth), reached from the dashboard placeholder. The delete dialog is a custom accessible dialog (role=dialog, aria-modal, focus moved in, Tab kept inside, Escape cancels) rather than the native `<dialog>` element | The native element's `showModal` is not implemented in the jsdom test environment; behaviour is the same |
| ID-30 | After every successful change the list is reloaded from the server rather than patched locally | Expense counts and names then always reflect the server (EC-10, EC-12) |
