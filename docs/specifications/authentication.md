# Module Specification: M1 Authentication and Access Control

| Field | Value |
|---|---|
| Version | 1.1 (Assumptions confirmed 2026-12-14) |
| Date | 2026-12-14 |
| Module | M1 Authentication and Access Control |
| Sources | docs/requirements.md (SRS v1.9), docs/module-breakdown.md |
| Role | Senior Business Analyst |
| Scope of this document | Functional specification only. No code, no database schema, no implementation design. |

**Labels.** **[Confirmed]** stated in the SRS or approved in this project. **[Assumption]** my working default, not yet confirmed. **[Recommendation]** BA suggestion, to be confirmed in technical design. **[Open]** needs a decision (Section 13).
SRS IDs (FR, BR, AC, UC, NFR, Q, R, C, A) are used as written. New IDs introduced here use the prefix **AUTH-** and are proposed additions to the SRS (see Section 14).

---

## 1. Module Overview

### 1.1 Objective
**[Confirmed]** Let visitors create an account and sign in, let users sign out, and guarantee that every protected request belongs to exactly one authenticated user (BO-6, module-breakdown M1).

### 1.2 Actors
| Actor | Role in this module |
|---|---|
| Visitor | Unauthenticated person. Can open the landing page, register, and log in. |
| Regular User | Authenticated account owner. Can log out. Their identity is attached to every request they make. |
| Other modules (M2 to M5) | Consume the authenticated user identity. M2 is also called once at registration. |

There is no administrator role **[Confirmed]**.

### 1.3 Capabilities in this module
1. Register an account.
2. Log in.
3. Keep the user signed in with a 60-minute access token and a refresh token.
4. Log out.
5. Provide the authenticated identity and enforce authentication on all protected requests.
6. Present the public landing page (Log in and Register entry point).

### 1.4 Scope
| In scope | Out of scope (SRS) |
|---|---|
| Registration, login, logout, token refresh, session revocation, authentication enforcement, landing page, password-cannot-be-recovered warning, login and registration rate limiting | Profile editing (FR-02.7, BR-19). Password change (FR-02.7). Forgot-password, reset or any recovery (FR-02.8, C-7). Email verification and any email sending (FR-01.6, C-6). Administrator role (C-2). Social login, multi-factor authentication, remember-me option (A-7) |

### 1.5 Dependencies
| Depends on | Why |
|---|---|
| C1 Platform and Data Integrity | Storage, unique email constraint, password hashing standard, error format, rate limiting, logging, configuration, timezone |
| M2 Category Management | At registration, creates the seven default categories (FR-01.7) |
| C3 Web Client Shell | Landing, register and login screens, route protection, credential handling in the browser |

| Depended on by | What they receive |
|---|---|
| M2, M3, M4, M5 | The authenticated user identity for every request (BR-04) |

---

## 2. Decisions Applied (Confirmed)

| Decision | Source |
|---|---|
| Registration fields: Full Name, Email, Password, Confirm Password, all mandatory | FR-01.1 |
| Email valid format and unique | FR-01.2, BR-01 |
| Password: 8 to 128 characters, at least one letter and one number, symbols not required | FR-01.3, BR-15, Q-01 |
| Passwords stored only as salted, adaptive hashes | FR-01.5, BR-02 |
| Auto-login after registration, then dashboard. No email verification | FR-01.6, BR-20, Q-02 |
| Seven default categories created per user at registration | FR-01.7, Q-06 |
| Generic login error message | FR-02.2 (recommendation in SRS, adopted here) |
| Unauthenticated access to protected pages and APIs rejected, redirected to login | FR-02.3 |
| After login, redirect to dashboard | FR-02.6 |
| No profile edit, no password change, no recovery of any kind | FR-02.7, FR-02.8, BR-19, Q-03 |
| JWT authentication, 60-minute access token | BR-18, Q-04 |
| Refresh token keeps the user signed in | Q-04 |
| Logout goes to the home screen = public landing page with Log in and Register | Q-04 |
| Token design: access token in memory only; opaque refresh token in HttpOnly, Secure, SameSite=Strict cookie limited to auth endpoints and stored hashed server-side; 7-day sliding lifetime with 30-day absolute cap; rotation on every use with reuse detection; session ID in the access token; logout revokes the session | Q-04, SRS v1.7 |
| Asia/Kolkata is the authoritative timezone | Q-14 |

---

## 3. Functional Requirements

Numbering: AUTH-FR-nn. Each requirement cites the SRS item it refines. Where there is no SRS item, the label shows it is new.

### 3.1 Registration
| ID | Requirement | Traces to |
|---|---|---|
| AUTH-FR-01 | The system shall let a visitor register by providing Full Name, Email, Password and Confirm Password. All four are mandatory. | FR-01.1 |
| AUTH-FR-02 | The system shall reject registration if the email is not a valid format. | FR-01.2 |
| AUTH-FR-03 | The system shall reject registration if the email already belongs to an account, with a specific message. | FR-01.2, BR-01, AC-02 |
| AUTH-FR-04 | The system shall validate the password against the rules in Section 6 and reject it with a specific message when invalid. | FR-01.3, BR-15, AC-02 |
| AUTH-FR-05 | The system shall reject registration when Password and Confirm Password differ. | FR-01.4 |
| AUTH-FR-06 | The system shall store only a salted, adaptive hash of the password and never store or log the plain password. | FR-01.5, BR-02, AC-03 |
| AUTH-FR-07 | On success the system shall create the user and the seven default categories (Food, Travel, Shopping, Bills, Entertainment, Healthcare, Other) as one atomic operation. If either part fails, no user and no categories remain. | FR-01.7, Q-06; atomicity is **[Recommendation]** |
| AUTH-FR-08 | On success the system shall automatically log the user in (issue an access token and a refresh token) and the client shall show the dashboard. | FR-01.6, BR-20, AC-01 |
| AUTH-FR-09 | The Register screen shall warn the user, before submission, that the password cannot be recovered. | R-4 mitigation |
| AUTH-FR-10 | The system shall not send any email at registration and shall not require verification. | FR-01.6, C-6 |

### 3.2 Login
| ID | Requirement | Traces to |
|---|---|---|
| AUTH-FR-11 | A registered user can log in with Email and Password. | FR-02.1 |
| AUTH-FR-12 | On wrong password, unknown email, or any other credential failure, the system shall return the same generic message: "Email or password is incorrect". | FR-02.2, BR-03, AC-04 |
| AUTH-FR-13 | On success the system shall issue an access token and a refresh token and the client shall show the dashboard. | FR-02.1, FR-02.6, AC-04 |
| AUTH-FR-14 | The Login screen shall offer no forgot-password link or similar. | FR-02.8 |
| AUTH-FR-15 | The system shall limit repeated failed login and registration attempts (rate limiting). | NFR-01; limits are **[Recommendation]**, see Section 7.3 |

### 3.3 Sessions and tokens
| ID | Requirement | Traces to |
|---|---|---|
| AUTH-FR-16 | Each successful login or registration shall create a new session. A session is the server-side record that links one access token lineage and one refresh token lineage to one user. | Q-04 approved design |
| AUTH-FR-17 | The access token shall expire 60 minutes after issue. | Q-04 |
| AUTH-FR-18 | The access token shall carry the user identity and the session ID, and shall be sent by the client on every protected request. | Q-04, BR-18 |
| AUTH-FR-19 | The refresh token shall be delivered only in an HttpOnly, Secure, SameSite=Strict cookie limited to the authentication endpoints, shall never be readable by page scripts, and shall be stored on the server only as a hash. | Q-04 |
| AUTH-FR-20 | The refresh token shall have a 7-day sliding lifetime (extended on each use) with an absolute maximum of 30 days from login. When either limit is reached the user must log in again. | Q-04 (limits approved) |
| AUTH-FR-21 | Using a valid refresh token shall return a new access token and a new refresh token (rotation), and the previous refresh token shall stop being valid. | Q-04 |
| AUTH-FR-22 | If a refresh token that was already rotated is presented again outside the grace window (Section 9.4), the system shall treat it as possible theft, revoke the whole session, and require login. | Q-04 |
| AUTH-FR-23 | When the access token is expired or about to expire and the user is active, the client shall obtain a new one using the refresh endpoint without asking the user to log in. | Q-04 |
| AUTH-FR-24 | On page load or reload the client shall restore the signed-in state by calling the refresh endpoint, because the access token is held only in memory. | Q-04 |

### 3.4 Logout
| ID | Requirement | Traces to |
|---|---|---|
| AUTH-FR-25 | A logged-in user can log out. Logout shall revoke the current session, clear the refresh cookie, clear the in-memory access token, and show the home screen (public landing page with Log in and Register). | FR-02.4, UC-03, Q-04 |
| AUTH-FR-26 | After logout, the old access token shall be rejected immediately (not only when it expires), and the old refresh token shall be rejected. | FR-02.4, AC-05 |
| AUTH-FR-27 | Logout shall affect only the current session. Other sessions of the same user stay valid. | **[Assumption]**, see Section 13 |
| AUTH-FR-28 | Logout shall succeed (idempotently) even if the access token has already expired, as long as the request identifies a session; calling it twice shall not produce an error. | **[Recommendation]** |

### 3.5 Authentication enforcement
| ID | Requirement | Traces to |
|---|---|---|
| AUTH-FR-29 | Every protected API shall require a valid access token and shall return 401 when it is missing, malformed, expired, tampered with, or belongs to a revoked session. | FR-02.3, AC-06, AC-31 |
| AUTH-FR-30 | Every protected request shall be bound to the one user identified by the token. No module shall accept a user identity from the request body or URL as a substitute. | FR-02.5, BR-04, R-2 |
| AUTH-FR-31 | Protected screens shall not be shown to an unauthenticated user; the user is redirected to the login page. | FR-02.3 |
| AUTH-FR-32 | The system shall expose no endpoint or screen to edit profile, change password, reset password, or recover an account. Calls to such paths shall return 404 or 405. | FR-02.7, FR-02.8, AC-32 |
| AUTH-FR-33 | The system shall never return the password hash, or any token other than as defined in Section 8, in any response. | NFR-01, AC-03 |

### 3.5.1 Landing page
| ID | Requirement | Traces to |
|---|---|---|
| AUTH-FR-34 | The public landing page shall be reachable without authentication and shall offer Log in and Register. | Q-04 |
| AUTH-FR-35 | A logged-in user who opens the landing page, login page or register page shall be sent to the dashboard. | **[Recommendation]** |

---

## 4. User Workflows

### 4.1 Registration (UC-01)
**Preconditions:** the visitor is not logged in.
1. Visitor opens the landing page and chooses Register.
2. Register screen shows four fields and the warning that the password cannot be recovered.
3. Visitor submits.
4. Server validates all fields (Section 6). If any fail, the server returns field-level errors and nothing is created.
5. Server creates the user and the seven default categories atomically.
6. Server creates a session, returns the access token in the response body and sets the refresh cookie.
7. Client holds the access token in memory and shows the dashboard.

**Alternate paths:** missing field, invalid email, duplicate email, weak password, mismatch, rate limit reached, server error (Section 10).
**Postcondition:** one user, seven categories, one active session.

### 4.2 Login (UC-02)
1. Visitor opens the Login screen (no forgot-password link).
2. Visitor submits email and password.
3. Server checks required fields, then credentials.
4. On success a new session is created, tokens issued, the client shows the dashboard.
5. On failure the generic error is shown and no session is created.

### 4.3 Staying signed in (token renewal)
1. The user works in the app. The access token is valid for 60 minutes.
2. When a protected request returns 401 because the access token expired (or shortly before expiry), the client calls refresh once, using the cookie.
3. If refresh succeeds, the client stores the new access token and repeats the original request. The user notices nothing.
4. If refresh fails (expired, revoked, or reuse detected), the client clears its state and redirects to the login page with the message "Your session has ended. Please log in again." **[Recommendation]**
5. Only one refresh runs at a time in a browser, even if several requests fail together **[Recommendation]**.

### 4.4 Page reload or new tab
1. The page loads. The client has no access token in memory.
2. The client calls refresh. If successful it continues as signed in. While waiting it shows a loading state, not the login page.
3. If it fails, the visitor sees the landing page or login page depending on the URL requested (protected URL goes to login, FR-02.3).

### 4.5 Logout (UC-03)
1. User chooses Logout.
2. Client calls logout. Server revokes the session and clears the refresh cookie.
3. Client clears the in-memory token and shows the landing page.
4. Postcondition: back-button or direct URL access to protected pages redirects to login; protected APIs reject the old token.

### 4.6 Unauthenticated access to a protected page (FR-02.3)
Visitor opens a protected URL directly, sees no data, and is redirected to the login page. After a successful login the user goes to the dashboard (FR-02.6). Returning to the originally requested page is not provided **[Assumption]**.

### 4.7 Landing page
Visitor opens the site, sees a short description and two actions: Log in and Register. A logged-in user opening this page goes to the dashboard (AUTH-FR-35).

---

## 5. Business Rules

| ID | Rule | Source |
|---|---|---|
| BR-01 | Email is unique across users. | SRS |
| BR-02 | Passwords are stored only as hashes; password and confirmation must match. | SRS |
| BR-03 | Only registered users with valid credentials can log in. | SRS |
| BR-04 | Every record belongs to exactly one user; a user accesses only their own. M1 supplies that identity. | SRS |
| BR-15 | Passwords are at least 8 characters with at least one letter and one number. | SRS |
| BR-18 | Authentication uses JWT. | SRS |
| BR-19 | No profile edit, password change, reset or recovery. A password is set once, at registration. | SRS |
| BR-20 | Registration automatically logs the user in. | SRS |
| AUTH-BR-01 | Email comparison for uniqueness and login is case-insensitive and ignores leading and trailing spaces. | **[Assumption]** |
| AUTH-BR-02 | User creation and default category creation succeed or fail together. | FR-01.7; **[Recommendation]** |
| AUTH-BR-03 | A user may have more than one active session (several devices or browsers). Each login creates a separate session. | **[Assumption]** (Q-20 deferred) |
| AUTH-BR-04 | An access token is valid only while its session is active (not revoked, not past the sliding or absolute limit) and it has not expired. | Q-04 |
| AUTH-BR-05 | A refresh token can be used once. Using it issues a replacement. | Q-04 |
| AUTH-BR-06 | A session ends at the earliest of: logout, 7 days without refresh, 30 days from login, or refresh-token reuse detection. | Q-04 |
| AUTH-BR-07 | Login errors never reveal whether the email exists. | FR-02.2 |
| AUTH-BR-08 | Registration does reveal that an email is already registered, because FR-01.2 and AC-02 require a specific message. This is an accepted trade-off. | AC-02; see Section 13 |
| AUTH-BR-09 | Passwords, tokens and hashes are never written to logs, error messages or responses. | NFR-01, SRS Section 5 |
| AUTH-BR-10 | Time limits are measured in real elapsed time on the server clock. IST is used only for calendar logic in other modules and for any date shown to the user. | Q-14 |
| AUTH-BR-11 | The user's identity is taken only from the verified token, never from request input. | NFR-01, R-2 |

---

## 6. Input Validations

All validations are enforced on the server. Frontend checks are for convenience only (NFR-01, AC-11 principle). Server validation reports **all** failing fields in one response, not only the first.

### 6.1 Registration fields
| Field | Rule | Message (suggested) | Label |
|---|---|---|---|
| fullName | Required. Leading and trailing spaces removed before checking. Must not be empty after trimming. Maximum 100 characters. Control characters not allowed. | "Full name is required." / "Full name must be at most 100 characters." | Required: **[Confirmed]**. 100 limit: **[Assumption]** (Q-17 deferred) |
| email | Required. Trimmed. Valid email format. Maximum 254 characters. Stored and compared in lower case. Must not already be registered. | "Email is required." / "Enter a valid email address." / "This email is already registered." | Required, format, unique: **[Confirmed]**. 254 limit and case handling: **[Assumption]** |
| password | Required. Length 8 to 128 characters. At least one letter. At least one number. Symbols allowed but not required. No trimming and no other restriction (spaces allowed). | "Password is required." / "Password must be at least 8 characters." / "Password must be at most 128 characters." / "Password must include at least one letter." / "Password must include at least one number." | Rules: **[Confirmed]**. No trimming, space handling: **[Assumption]** |
| confirmPassword | Required. Must exactly equal password. | "Confirm password is required." / "Passwords do not match." | **[Confirmed]** |

**Definition (Assumption):** "letter" means any Unicode letter; "number" means a digit 0 to 9. Length counts characters, not bytes.

### 6.2 Login fields
| Field | Rule | Response |
|---|---|---|
| email | Required, trimmed. | Missing: 400 with field message "Email is required." |
| password | Required. | Missing: 400 with field message "Password is required." |
| Any other failure | Malformed email, unknown email, wrong password, password longer than 128 characters | 401 with the generic message. The password strength rules are **not** applied at login, so the response never reveals them. |

### 6.3 Token and cookie inputs
| Input | Rule |
|---|---|
| Access token | Sent as `Authorization: Bearer <token>`. Must be well-formed, correctly signed with the expected algorithm, not expired, carry a known user and session, and the session must be active. Tokens that use "none" or any unexpected algorithm are rejected. |
| Refresh cookie | Must be present, match a stored hash of an active session, and be within the sliding and absolute limits. |

### 6.4 General
- Request bodies must be valid JSON with the expected fields; unknown fields are ignored; wrong data types are a validation error **[Recommendation]**.
- Request size is limited to reject oversized input **[Recommendation]**.
- Input is treated as data only; it is never built into queries or displayed unescaped (injection and script safety, NFR-01).

---

## 7. API Requirements

Paths and shapes are a functional contract. Exact naming is finalised in API design. **[Recommendation]** All paths are under a common prefix such as `/api`.

### 7.1 Endpoint summary
| # | Endpoint | Purpose | Auth needed | Success |
|---|---|---|---|---|
| 1 | POST /api/auth/register | Create account and sign in | No | 201 |
| 2 | POST /api/auth/login | Sign in | No | 200 |
| 3 | POST /api/auth/refresh | Renew access token | Refresh cookie | 200 |
| 4 | POST /api/auth/logout | End the current session | Refresh cookie or access token | 204 |

**Not provided (AUTH-FR-32):** profile update, change password, forgot or reset password, email verification, account deletion. Any such path returns 404 or 405.

### 7.2 Request and response contract

**1. POST /api/auth/register**
- Request body: fullName, email, password, confirmPassword.
- Success **201 Created**: body contains `user` (id, fullName, email), `accessToken`, `tokenType` ("Bearer"), `expiresIn` (3600 seconds). Sets the refresh cookie. No hash, no refresh token in the body.
- Failures: 400 validation (field errors), 409 duplicate email, 429 rate limited, 500 unexpected.

**2. POST /api/auth/login**
- Request body: email, password.
- Success **200 OK**: same body shape as registration. Sets the refresh cookie.
- Failures: 400 missing field, 401 generic credentials error, 429 rate limited, 500 unexpected.

**3. POST /api/auth/refresh**
- Request: no body. Browser sends the refresh cookie automatically.
- Success **200 OK**: `accessToken`, `tokenType`, `expiresIn`, `user`. Sets a new refresh cookie (rotation). Old one becomes invalid.
- Failures: 401 (missing, invalid, expired, revoked, or reuse detected; cookie cleared), 409 (benign rotation race, see Section 9.4), 429, 500.

**4. POST /api/auth/logout**
- Request: no body. Identifies the session from the refresh cookie, or from the access token if the cookie is absent.
- Success **204 No Content**. Session revoked. Refresh cookie cleared. Also 204 if the session is already revoked or the credential is already expired (idempotent, AUTH-FR-28).
- Failures: 429, 500. An unidentifiable request still returns 204 and clears the cookie, because the caller's intent is already satisfied **[Recommendation]**.

### 7.3 Rate limiting (AUTH-FR-15)
| Endpoint | Recommended limit | Response when exceeded |
|---|---|---|
| Login | 10 failed attempts per 15 minutes for the same email and IP combination, and a higher cap per IP | 429 with a `Retry-After` value; message "Too many attempts. Try again later." |
| Register | 5 registrations per hour per IP | 429 same message |
| Refresh | Generous cap per session (for example 30 per minute) | 429 |

**[Recommendation]** Q-20 (login protection) is deferred, so these numbers are proposals. A successful login does not reset the per-IP cap. Temporary blocking is time-based, not permanent, and requires no admin because none exists (C-2).

### 7.4 Common response rules
- Error responses use one consistent structure defined in C1: a stable machine-readable `code`, a human `message`, and for validation errors a `fields` list of field name plus message **[Recommendation]**.
- Responses containing tokens are marked non-cacheable **[Recommendation]**.
- Authentication failures on protected APIs are always **401** with a generic message; ownership failures on other modules are covered by their specifications (404 or 403, NFR-01).

### 7.5 Authentication enforcement contract (for all other modules)
- Every protected endpoint of M2 to M5 requires `Authorization: Bearer <access token>`.
- M1 provides the verified user ID and session ID to the handler.
- Failure of verification returns 401 before any business logic or data access runs.
- Token contents used: user ID, session ID, issued-at, expiry. No name, email or other personal data needs to be inside the token **[Recommendation]**.

---

## 8. Expected Responses (Examples)

Illustrative shapes only.

**Registration or login success (201 or 200)**
```
{
  "user": { "id": "<user id>", "fullName": "Asha Rao", "email": "asha@example.com" },
  "accessToken": "<jwt>",
  "tokenType": "Bearer",
  "expiresIn": 3600
}
```
Plus a Set-Cookie header for the refresh token (HttpOnly, Secure, SameSite=Strict, limited to the auth path).

**Validation failure (400)**
```
{
  "error": {
    "code": "VALIDATION_ERROR",
    "message": "Please correct the highlighted fields.",
    "fields": [
      { "field": "password", "message": "Password must include at least one number." },
      { "field": "confirmPassword", "message": "Passwords do not match." }
    ]
  }
}
```

**Duplicate email (409)**: code `EMAIL_ALREADY_REGISTERED`, message "This email is already registered."

**Invalid credentials (401)**: code `INVALID_CREDENTIALS`, message "Email or password is incorrect."

**Unauthenticated protected request (401)**: code `UNAUTHENTICATED`, message "Please log in to continue."

**Rate limited (429)**: code `RATE_LIMITED`, message "Too many attempts. Try again later." with `Retry-After`.

---

## 9. Error Scenarios and Edge Cases

### 9.1 Error scenarios
| # | Scenario | Result | Data change | Message to user |
|---|---|---|---|---|
| E-01 | Registration with a missing field | 400, field errors | None | Field-specific |
| E-02 | Invalid email format | 400 | None | "Enter a valid email address." |
| E-03 | Email already registered | 409 | None | "This email is already registered." |
| E-04 | Password under 8, over 128, no letter, or no number | 400 | None | Specific rule message |
| E-05 | Password and confirmation differ | 400 | None | "Passwords do not match." |
| E-06 | Several rules fail at once | 400 with all failing fields | None | Each field message |
| E-07 | Default category creation fails during registration | 500, whole registration rolled back | No user, no categories, no session | "Something went wrong. Please try again." |
| E-08 | Wrong password | 401 generic | None (failed-attempt count only) | "Email or password is incorrect." |
| E-09 | Unknown email | 401 generic, same response and similar timing as E-08 | None | Same as E-08 |
| E-10 | Login with missing field | 400 | None | "Email is required." / "Password is required." |
| E-11 | Too many attempts | 429 | None | "Too many attempts. Try again later." |
| E-12 | Protected API called without a token | 401 | None | "Please log in to continue." |
| E-13 | Token malformed, wrong signature, tampered, or unexpected algorithm | 401 | None | Same |
| E-14 | Access token expired | 401; client refreshes silently | None | None if refresh works |
| E-15 | Access token of a logged-out or revoked session | 401 | None | Same |
| E-16 | Refresh cookie missing or unknown | 401, cookie cleared | None | Login page, "Your session has ended. Please log in again." |
| E-17 | Refresh token expired (7-day idle or 30-day absolute) | 401 | Session marked ended | Same |
| E-18 | Refresh token reuse detected | 401, session revoked | Session revoked | Same |
| E-19 | Server or database unavailable at registration or login | 503 or 500 | None; no partial user | "We could not complete your request. Please try again." |
| E-20 | Server unavailable at refresh | 503 | None; session unchanged | Client shows a retry message and keeps the user on the page; it must not log the user out only because of a temporary server error **[Recommendation]** |
| E-21 | Call to a profile, change-password or reset path | 404 or 405 | None | Not applicable |
| E-22 | Malformed or non-JSON request body | 400 | None | "The request could not be understood." |

### 9.2 Edge cases
| # | Edge case | Expected behaviour |
|---|---|---|
| EC-01 | Email entered as "Asha@Example.com " when "asha@example.com" exists | Treated as the same email (AUTH-BR-01); registration rejected as duplicate; login works with either case. |
| EC-02 | Two visitors register the same new email at the same instant | Exactly one succeeds. The other receives 409, not a server error. Requires a database-level uniqueness guarantee (NFR-06), not only a pre-check. |
| EC-03 | Visitor double-clicks Register | At most one account. The second request returns 409. The client disables the button after the first click so the user does not see a false error. |
| EC-04 | Registration succeeded but the response was lost (timeout) | The visitor retries and sees "already registered". They can log in with the same credentials. Acceptable, no duplicate data. |
| EC-05 | Password length exactly 8 and exactly 128 | Accepted if it has a letter and a number. 7 and 129 characters rejected. |
| EC-06 | Password "abcd1234" | Accepted. "abcdefgh" (no number) and "12345678" (no letter) rejected. (AC-02) |
| EC-07 | Password with leading or trailing spaces | Stored exactly as typed; not trimmed. Login must use the same characters. |
| EC-08 | Password or name containing Unicode, emoji or script-like text such as `<script>` | Stored and handled as plain data. The client shows names escaped. No script runs. |
| EC-09 | Very long name or email, or very large request body | Rejected with a validation or size error before heavy processing. |
| EC-10 | Password over 128 characters at login | 401 generic, without running the expensive hash. |
| EC-11 | Name made only of spaces | Rejected as empty. |
| EC-12 | Access token expires while the user is filling in a form | The submit gets 401, the client refreshes silently and repeats the request once. The typed data is not lost. |
| EC-13 | Several requests fail with 401 at the same moment | Only one refresh call is made; the others wait for its result. |
| EC-14 | Two tabs refresh at the same time | One rotation wins. The other receives the benign race response (409), reads the new cookie, and retries once. No logout. |
| EC-15 | Refresh token presented after it was rotated, outside the grace window | Treated as possible theft: session revoked (AUTH-FR-22). The legitimate user, if affected, logs in again. |
| EC-16 | User logs out in one tab while another tab is open | The other tab's next request gets 401, its refresh fails, and it goes to the login page. Landing page is shown only for the tab where logout was chosen. |
| EC-17 | User logs out on one device while signed in on another | The other device stays signed in (AUTH-FR-27, **[Assumption]**). |
| EC-18 | Browser back button after logout | Protected pages show no data and redirect to login, because no token is held and the session is revoked. |
| EC-19 | User is idle for more than 7 days | Refresh fails; the user must log in. |
| EC-20 | User stays active for 30 days | At day 30 the absolute limit forces a new login even if the refresh was used daily. |
| EC-21 | User closes the browser and returns within 7 days | Still signed in (persistent cookie), restored by refresh on page load. **[Assumption]** The risk on shared computers is mitigated by the Logout action; remember-me is not offered (A-7). |
| EC-22 | Browser blocks cookies | Login succeeds for the current page but the session cannot be renewed or restored. The client shows a message that cookies must be enabled **[Recommendation]**. |
| EC-23 | User with zero categories (deleted all in M2) logs in | Login works normally. The "create a category first" message belongs to M3 (FR-03.9). |
| EC-24 | Server clock differences | Token validation allows a small tolerance (for example 60 seconds) **[Recommendation]**. |
| EC-25 | Logged-in user opens /register or /login | Sent to the dashboard (AUTH-FR-35). |
| EC-26 | User mistypes their email at registration | Cannot be corrected in-app (C-5). The Register screen should ask the user to check the email carefully **[Recommendation]**. A mistyped email that happens to be unused still works as a login identifier. |
| EC-27 | User forgets the password | No recovery (C-7). The account and data stay inaccessible. They may register a new account with a different email. Accepted by the requester (R-4). |
| EC-28 | Login attempt while the same user already has an active session | Allowed; creates a second session (AUTH-BR-03). |
| EC-29 | Session revoked during an in-flight request | The request already past verification may finish; the next one is rejected. |

### 9.3 Failure and recovery rules
- A failed operation never leaves partial data: a failed registration creates nothing (E-07, E-19).
- Failures are always reported to the user in plain language; no silent failures.
- A temporary server error is never treated as a credential failure.
- Errors are logged with a request identifier but without passwords or tokens (AUTH-BR-09).

### 9.4 Refresh race grace window (Recommendation)
Because several tabs share one cookie, two refresh calls may arrive nearly together. If the presented refresh token was rotated within the last **10 seconds**, the server responds **409** `REFRESH_IN_PROGRESS` without revoking anything; the client retries once using the cookie, which by then holds the new token. A rotated token presented after 10 seconds is treated as reuse (AUTH-FR-22).

---

## 10. Non-functional Expectations for this Module

| Area | Expectation | Source |
|---|---|---|
| Security | Hash with bcrypt or argon2 (salted, adaptive). HTTPS in any deployed environment. Cookie flags as in AUTH-FR-19. Signed tokens with a fixed algorithm. Secrets from environment variables. | NFR-01, FR-01.5 |
| Performance | Login, register and refresh complete within the 3-second page target under demo conditions. Session check on each request is one lightweight lookup. | NFR-02 |
| Usability | Inline field errors, clear messages, password-cannot-be-recovered warning, loading state during session restore. | NFR-03 |
| Responsive | Landing, Register and Login are usable from 360 px width. | NFR-04, AC-22 |
| Accessibility | Labelled fields, keyboard operation, error messages announced. | SRS Section 5 recommendation |
| Auditability | Structured log events for register, login success, login failure, refresh failure, reuse detection, logout, rate-limit hits. Never log secrets. There is no audit-log screen in v1 (C-2). | SRS Section 5 recommendation |

---

## 11. Acceptance Criteria

SRS criteria that apply are repeated by reference. New criteria use the prefix AUTH-AC and are proposed additions.

### 11.1 From the SRS
| ID | Summary |
|---|---|
| AC-01 | Valid registration creates the account, auto-logs in, shows the dashboard; later login works. |
| AC-02 | Duplicate email, invalid format, missing field, short password (7 rejected), no number, no letter, mismatch: each rejected with a specific message and nothing created. "abcd1234" accepted. |
| AC-03 | Database holds only a password hash; API never returns it. |
| AC-04 | Valid login goes to the dashboard; wrong password or unknown email gives an error and no access. |
| AC-05 | After logout, protected APIs reject the old token and protected pages redirect to login. |
| AC-06 | Protected APIs without authentication return 401. |
| AC-09b | Two new users each get their own seven default categories (shared with M2). |
| AC-31 | Protected APIs accept a valid JWT, and reject missing, malformed, expired, or tampered tokens with 401. |
| AC-32 | No screen or API to edit profile or change password; such calls return 404 or 405. |

### 11.2 Proposed additions (Given / When / Then)
| ID | Criteria |
|---|---|
| AUTH-AC-01 | **Atomic registration.** Given the default-category step fails, when a visitor registers, then no user, categories or session exist and the visitor sees an error. |
| AUTH-AC-02 | **Seven defaults.** Given a successful registration, then the new user has exactly the seven named categories. |
| AUTH-AC-03 | **Case-insensitive email.** Given "asha@example.com" is registered, when someone registers "ASHA@Example.com", then 409 is returned. Login with either case succeeds. |
| AUTH-AC-04 | **Concurrent duplicate.** Given two simultaneous registrations with the same email, then exactly one account exists, one request returns 201 and the other 409. |
| AUTH-AC-05 | **Generic login error.** Given an unknown email and a wrong password for a known email, then both return 401 with the identical message and body shape. |
| AUTH-AC-06 | **Token lifetime.** Given a token issued at time T, then it is accepted at T+59 minutes and rejected at T+61 minutes (without refresh). |
| AUTH-AC-07 | **Silent renewal.** Given an expired access token and a valid refresh cookie, when the user performs an action, then the action completes without the user seeing a login screen. |
| AUTH-AC-08 | **Rotation.** Given a refresh call, then a new refresh token is issued and the previous one is rejected on reuse (outside the grace window), and the session is revoked. |
| AUTH-AC-09 | **Cookie flags.** Given any response that sets the refresh cookie, then it is HttpOnly, Secure (in deployed environments), SameSite=Strict, path-limited, and the token is not present in the response body or readable by scripts. |
| AUTH-AC-10 | **Stored hashed.** Given the session store, then no refresh token is stored in plain text. |
| AUTH-AC-11 | **Immediate logout.** Given a user logs out at T, when the old access token (still within 60 minutes) is used at T+1 minute, then 401 is returned. The old refresh token is also rejected. |
| AUTH-AC-12 | **Logout destination.** After logout the public landing page with Log in and Register is shown. |
| AUTH-AC-13 | **Logout scope.** Given two sessions of one user, when one logs out, then the other remains valid. **[Assumption]** |
| AUTH-AC-14 | **Idempotent logout.** Logout called twice, or with an expired token, returns 204 both times. |
| AUTH-AC-15 | **Session limits.** A session with no refresh for 7 days, or older than 30 days, cannot be renewed and the user must log in. |
| AUTH-AC-16 | **Session restore.** After a page reload within a valid session, the user stays signed in with no login screen. |
| AUTH-AC-17 | **Route protection.** An unauthenticated visitor opening a protected URL is redirected to login and sees no protected data. |
| AUTH-AC-18 | **Rate limiting.** After the configured number of failed logins, further attempts return 429 with `Retry-After` and valid credentials are also refused until the window ends. **[Recommendation]** |
| AUTH-AC-19 | **No recovery UI.** The Login screen shows no forgot-password link; the Register screen shows the password-cannot-be-recovered warning. |
| AUTH-AC-20 | **Identity from token only.** A request that includes another user's ID in the body or URL is processed for the token's user only, or rejected; it never returns the other user's data. |
| AUTH-AC-21 | **No secrets in logs.** Given register, login and error cases, then logs contain no password, token or hash. |
| AUTH-AC-22 | **Validation in server.** Given the frontend checks are bypassed, then all rules in Section 6 are still enforced and all failing fields are reported. |
| AUTH-AC-23 | **Responsive.** Landing, Register and Login are usable at 360 px, tablet and desktop widths without horizontal scrolling. |

---

## 12. Test Scenarios

Test levels: **U** unit, **I** integration/API (xUnit and WebApplicationFactory, see technical-design.md Section 12.2), **E** end-to-end through the UI, **S** security. DB column states the expected data outcome.

### 12.1 Registration
| ID | Level | Scenario | Input | Expected API result | Expected DB / state |
|---|---|---|---|---|---|
| T-REG-01 | I, E | Valid registration | "Asha Rao", new email, "abcd1234", same confirm | 201, user object, access token, refresh cookie; no hash in body | 1 user (hash only), 7 categories, 1 session |
| T-REG-02 | I | Missing each field in turn (4 tests) | One field empty or absent | 400 with that field named | No rows created |
| T-REG-03 | I | All fields missing | Empty body | 400 listing all four fields | No rows |
| T-REG-04 | I | Invalid email formats | "abc", "a@", "a@b", "@b.com", spaces inside | 400 on email | No rows |
| T-REG-05 | I | Duplicate email, exact | Existing email | 409 | No new rows |
| T-REG-06 | I | Duplicate email, different case and spaces | " ASHA@Example.COM " | 409 | No new rows |
| T-REG-07 | I | Password boundaries | 7, 8, 128, 129 characters | 7: 400. 8: 201. 128: 201. 129: 400 | Rows only for accepted cases |
| T-REG-08 | I | Password composition | "abcdefgh", "12345678", "abcd1234", "ab cd 123!" | Rejected, rejected, 201, 201 | As expected |
| T-REG-09 | I | Mismatched confirmation | Different confirm | 400 "Passwords do not match." | No rows |
| T-REG-10 | I | Multiple errors at once | Bad email, weak password, mismatch | 400 with all three fields | No rows |
| T-REG-11 | I | Name rules | Spaces only, 100 characters, 101 characters, control characters | 400, 201, 400, 400 | As expected |
| T-REG-12 | I | Defaults are per user (AC-09b) | Register two users | Both 201 | 14 category rows; renaming one user's "Food" leaves the other's unchanged |
| T-REG-13 | I | Atomicity | Force failure in default-category step | 500 | No user, no categories, no session |
| T-REG-14 | I | Concurrency | Two simultaneous registrations, same email | One 201, one 409 | Exactly 1 user, 7 categories |
| T-REG-15 | I | Duplicate submit retry | Same valid request twice in sequence | 201 then 409 | 1 user |
| T-REG-16 | I, S | Hash storage (AC-03) | Register, then read the user row | n/a | Stored value is a salted hash, differs from input; same password for two users gives different hashes |
| T-REG-17 | I | Malformed JSON, wrong types | Body not JSON, password as number | 400 | No rows |
| T-REG-18 | I, S | Injection and script text | Name `<script>alert(1)</script>`, email with SQL text | Name stored as data (201) or rejected; no query manipulation | No side effects |
| T-REG-19 | E | Register screen content | Open screen | Warning about unrecoverable password visible; four fields; inline errors | n/a |
| T-REG-20 | I | No email sent | Register | n/a | No email service called |
| T-REG-21 | I | Rate limit | 6 registrations from one IP in an hour | 6th returns 429 | No 6th user |

### 12.2 Login
| ID | Level | Scenario | Input | Expected | State |
|---|---|---|---|---|---|
| T-LOG-01 | I, E | Valid login | Correct email, password | 200, tokens, dashboard shown | New session |
| T-LOG-02 | I | Case and spaces in email | " ASHA@EXAMPLE.com " | 200 | New session |
| T-LOG-03 | I | Wrong password | Wrong password | 401 generic | No session |
| T-LOG-04 | I | Unknown email | Unregistered email | 401, same body as T-LOG-03 | No session |
| T-LOG-05 | I | Compare T-LOG-03 and T-LOG-04 | Both responses | Identical code, message and shape; similar response time | n/a |
| T-LOG-06 | I | Missing email or password | One missing | 400 field message | No session |
| T-LOG-07 | I | Password over 128 characters | 500 characters | 401 generic, no hashing performed | No session |
| T-LOG-08 | I | Rate limit | 11 wrong attempts in 15 min | 11th returns 429 with Retry-After; correct password during the block also 429 | No session |
| T-LOG-09 | I | Block expiry | Wait past window | Login works again | Session created |
| T-LOG-10 | I | Second login while one is active | Two logins | Two active sessions | 2 sessions |
| T-LOG-11 | E | Login page content | Open | No forgot-password link | n/a |
| T-LOG-12 | I, S | Login with weak-looking password rule | Password "x" for an existing user | 401 generic (rules not revealed) | No session |

### 12.3 Tokens, refresh and session
| ID | Level | Scenario | Expected |
|---|---|---|---|
| T-TOK-01 | I | Protected API with valid token (AC-31) | 200 |
| T-TOK-02 | I | No Authorization header (AC-06) | 401 |
| T-TOK-03 | I, S | Malformed token, bad signature, payload edited, "none" algorithm, wrong secret | 401 each |
| T-TOK-04 | I | Expired token (time control) at T+61 min | 401 |
| T-TOK-05 | I | Token at T+59 min | 200 |
| T-TOK-06 | I | Token whose session is revoked | 401 |
| T-TOK-07 | I | Token for a user that no longer exists | 401 |
| T-TOK-08 | I | Refresh with valid cookie | 200, new access token, new refresh cookie; old refresh cookie rejected afterwards |
| T-TOK-09 | I | Refresh without cookie | 401, cookie cleared |
| T-TOK-10 | I | Refresh with random or altered cookie | 401 |
| T-TOK-11 | I | Reuse of rotated refresh token after 10 s | 401, whole session revoked, and the newest token also fails afterwards |
| T-TOK-12 | I | Reuse within 10 s | 409 `REFRESH_IN_PROGRESS`, session intact, retry with new cookie succeeds |
| T-TOK-13 | I | Two simultaneous refresh calls with the same cookie | One 200, the other 409; session intact |
| T-TOK-14 | I | Sliding limit: no refresh for 7 days (time control) | 401 |
| T-TOK-15 | I | Absolute limit: refresh daily for 30 days, then day 30 | 401 on or after the limit |
| T-TOK-16 | I | Sliding extension: refresh at day 6, then at day 12 | Both succeed (within 30 days) |
| T-TOK-17 | I, S | Cookie attributes | HttpOnly, Secure, SameSite=Strict, path limited; token not in response body |
| T-TOK-18 | S | Session store inspection | Only hashes of refresh tokens present |
| T-TOK-19 | I | Refresh while database unavailable | 503; session not revoked; client does not log out |
| T-TOK-20 | E | Silent renewal during use | User continues after token expiry without login screen |
| T-TOK-21 | E | Page reload within session | Stays signed in; loading state shown; no flash of login page |
| T-TOK-22 | E | Many parallel 401s | Exactly one refresh call is sent |
| T-TOK-23 | S | CSRF attempt | Cross-site request to refresh or logout does not carry the cookie (SameSite=Strict) |
| T-TOK-24 | S | Token in page storage | Access token not found in localStorage, sessionStorage or cookies |
| T-TOK-25 | I | Clock skew of 30 seconds | Token still accepted within tolerance |

### 12.4 Logout
| ID | Level | Scenario | Expected |
|---|---|---|---|
| T-OUT-01 | I, E | Logout with valid session | 204; cookie cleared; landing page shown |
| T-OUT-02 | I | Old access token after logout (AC-05, AUTH-AC-11) | 401 immediately |
| T-OUT-03 | I | Old refresh token after logout | 401 |
| T-OUT-04 | I | Logout twice | 204 both times |
| T-OUT-05 | I | Logout with expired access token but valid cookie | 204; session revoked |
| T-OUT-06 | I | Logout with no credentials | 204; cookie cleared |
| T-OUT-07 | I | Two sessions, logout one | Other session still works |
| T-OUT-08 | E | Back button after logout | Redirect to login; no data shown |
| T-OUT-09 | E | Two tabs, logout in one | Other tab ends at login on next action |

### 12.5 Enforcement, access and unavailable features
| ID | Level | Scenario | Expected |
|---|---|---|---|
| T-ACC-01 | E | Open each protected route unauthenticated | Redirect to login (AC-17) |
| T-ACC-02 | I | Logged-in user opens landing, login, register | Redirect to dashboard |
| T-ACC-03 | I | Update profile, change password, forgot or reset password paths (AC-32) | 404 or 405 for each |
| T-ACC-04 | I, S | Send another user's ID in body or URL to any protected endpoint | Only the token user's data is affected (AUTH-AC-20) |
| T-ACC-05 | E | Landing page | Shows Log in and Register; reachable without login |

### 12.6 Non-functional and failure
| ID | Level | Scenario | Expected |
|---|---|---|---|
| T-NFR-01 | I | Logs inspection after register, login, failure, refresh, logout | No password, token or hash in logs |
| T-NFR-02 | I | Restart the server between login and refresh | Session survives (server-side session record); refresh works |
| T-NFR-03 | I | Restart the server during registration | No partial user; the visitor can retry |
| T-NFR-04 | E | Mobile and tablet widths (AC-22) | Landing, Register, Login usable without horizontal scroll |
| T-NFR-05 | E | Keyboard-only use of Register and Login | All controls reachable; errors announced |
| T-NFR-06 | I | Load: 200 logins and 1,000 protected calls | Within 3 seconds per request under demo conditions |
| T-NFR-07 | I | Time zone: server in a non-IST zone | Token expiry unaffected (uses elapsed time, AUTH-BR-10) |

---

## 13. Assumptions, Recommendations and Open Items

**Status (2026-12-14): items 1 to 12 below are all CONFIRMED by the requester**, including the split in item 9 (explicit logout goes to the landing page; a session that cannot be renewed goes to the login page). Labels in the table show their original status; treat each as a confirmed decision.

| # | Item | Label | Impact | Needs decision by |
|---|---|---|---|---|
| 1 | Full name maximum 100 characters; no other character limits | Assumption (Q-17 deferred) | Validation and column size | Before design |
| 2 | Email maximum 254 characters, stored and compared in lower case | Assumption | Unique rule, AC-02 | Before design |
| 3 | "Letter" means any Unicode letter; passwords are not trimmed; spaces allowed | Assumption | Password validation tests | Before design |
| 4 | Multiple active sessions per user; logout ends only the current one | Assumption (Q-20 deferred) | AUTH-FR-27, AUTH-AC-13 | Before design |
| 5 | Rate limits as in Section 7.3 | Recommendation (Q-20 deferred) | AUTH-AC-18 | Before implementation |
| 6 | 10-second refresh race window, 409 `REFRESH_IN_PROGRESS` | Recommendation | Section 9.4, T-TOK-12 | Technical design |
| 7 | Refresh cookie is persistent (survives browser close) so the user stays signed in up to 7 days | Assumption | EC-21; shared-computer risk | Confirm |
| 8 | Registration shows "email already registered" (reveals existence). Alternative is a neutral message, which would contradict AC-02 and FR-01.2 | Open, trade-off accepted | AUTH-BR-08 | Confirm |
| 9 | Session expiry with failed refresh sends the user to the **login page** with a message (FR-02.3), not the landing page; explicit logout sends the user to the landing page (Q-04) | Recommendation | Client behaviour | Confirm |
| 10 | After login the user always goes to the dashboard; no return to the originally requested page | Assumption (FR-02.6) | UX only | Confirm |
| 11 | Registration is atomic with default-category creation | Recommendation | AUTH-FR-07 | Technical design |
| 12 | Logged-in user opening login or register pages goes to the dashboard | Recommendation | AUTH-FR-35 | Confirm |

---

## 14. Traceability and Impact on Other Documents

### 14.1 SRS traceability
| SRS item | Covered by |
|---|---|
| FR-01.1 | AUTH-FR-01; Section 6.1; T-REG-02, 03 |
| FR-01.2, BR-01 | AUTH-FR-02, 03; AUTH-BR-01; T-REG-04 to 06, 14 |
| FR-01.3, BR-15 | AUTH-FR-04; Section 6.1; T-REG-07, 08 |
| FR-01.4 | AUTH-FR-05; T-REG-09 |
| FR-01.5, BR-02 | AUTH-FR-06; T-REG-16 |
| FR-01.6, BR-20, Q-02 | AUTH-FR-08, 10; T-REG-01, 20 |
| FR-01.7, Q-06 | AUTH-FR-07; T-REG-12, 13 |
| FR-02.1, BR-03 | AUTH-FR-11; T-LOG-01 |
| FR-02.2 | AUTH-FR-12; AUTH-BR-07; T-LOG-03 to 05 |
| FR-02.3 | AUTH-FR-29, 31; T-TOK-02; T-ACC-01 |
| FR-02.4, Q-04 | AUTH-FR-16 to 28; Section 12.3, 12.4 |
| FR-02.5, BR-04 | AUTH-FR-30; AUTH-BR-11; T-ACC-04 |
| FR-02.6 | AUTH-FR-13; T-LOG-01 |
| FR-02.7, FR-02.8, BR-19 | AUTH-FR-14, 32; T-ACC-03; T-LOG-11 |
| BR-18 | AUTH-FR-17, 18 |
| UC-01, UC-02, UC-03 | Sections 4.1, 4.2, 4.5 |
| AC-01 to AC-06, AC-31, AC-32 | Section 11.1; Section 12 |
| R-2, R-4 | AUTH-FR-30; AUTH-FR-09 |
| NFR-01 | AUTH-FR-06, 15, 19, 33; Section 10 |

### 14.2 Proposed changes to docs/requirements.md
Made in SRS v1.10 now that the specification is approved:
1. New acceptance criteria AUTH-AC-01 to AUTH-AC-23 (renumbered into the AC series).
2. A business rule for session limits (AUTH-BR-03 to AUTH-BR-06).
3. In FR-02.3, a note that failed session renewal also redirects to login.
4. Resolutions for the items in Section 13 once confirmed.

### 14.3 Impact on module-breakdown.md
C3 states that the client shows the home screen "on logout or when the 60-minute token expires". With refresh tokens, expiry is renewed silently, and an unrecoverable session end goes to the login page (Section 13, item 9). Item 9 is confirmed and C3 in module-breakdown.md has been aligned.

### 14.4 Affected downstream areas
| Area | Effect |
|---|---|
| Data model (C1) | A session record is needed in addition to User, Category and Expense. |
| M2 | Exposes an operation to create the seven defaults, callable inside the registration transaction. |
| M3 to M5 | Rely on AUTH-FR-29, AUTH-FR-30 and Section 7.5 for identity. |
| C3 | Landing, Register, Login screens; silent refresh; single in-flight refresh; session-restore loading state. |
