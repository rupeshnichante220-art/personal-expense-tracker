# Test Cases: Personal Expense Tracker

| Field | Value |
|---|---|
| Version | 1.0 (Draft for review) |
| Date | 2026-12-14 |
| Role | Senior QA Engineer |
| Sources | docs/requirements.md (SRS), docs/module-breakdown.md, docs/specifications/*.md (M1 to M5) |
| Scope | Functional, validation, boundary, authorization and integration test cases for modules M1 to M5 and the cross-cutting rules C1 to C3 that are observable |
| Not in scope | Application code, automated test code, performance tooling scripts |

---

## 1. How to read this document

### 1.1 Test case ID format

`TC-<MODULE>-<TYPE>-<nn>`

| Part | Values |
|---|---|
| MODULE | `AUTH` (M1), `CAT` (M2), `EXP` (M3), `DASH` (M4), `RPT` (M5), `INT` (cross-module) |
| TYPE | `POS` positive, `NEG` negative, `BND` boundary, `VAL` validation, `AUT` authorization, `INT` integration |

### 1.2 Priority

| Priority | Meaning |
|---|---|
| High | Core business rule, security, data integrity or money calculation. A failure blocks release. |
| Medium | Important behaviour or a common alternate path. Fix before release unless accepted. |
| Low | Cosmetic, rare, or convenience behaviour. |

### 1.3 Conventions

- **API vs UI.** Steps say "API" when the request is sent directly to the backend (for example with an HTTP client), which also proves server-side validation. Steps say "UI" when performed in the browser.
- **Authenticated API calls** send `Authorization: Bearer <access token>` for the user named in the preconditions.
- **Clock.** Time-dependent tests need a controllable server clock. Unless a test says otherwise, "today" is **2026-12-14 (IST)**.
- **Spec references** in the Scenario column (for example `AC-02`, `CAT-FR-09`) trace the case to its requirement.
- Expected results that say "nothing saved" mean no row was created or changed in the database.

### 1.4 Common test data

| Name | Value |
|---|---|
| User A | Full name "Asha Rao", email `asha@example.com`, password `Passw0rd1` |
| User B | Full name "Bala Iyer", email `bala@example.com`, password `Passw0rd2` |
| Default categories | Food, Travel, Shopping, Bills, Entertainment, Healthcare, Other (created per user at registration) |
| `A.Food`, `B.Food` | The "Food" category belonging to user A and user B respectively (different ids) |
| Base URL | `/api` (for example `POST /api/auth/register`) |

---

## 2. Test case summary

| Module | POS | NEG | BND | VAL | AUT | INT | Total |
|---|---|---|---|---|---|---|---|
| M1 Authentication | 10 | 9 | 6 | 8 | 7 | 4 | 44 |
| M2 Category Management | 8 | 7 | 4 | 5 | 5 | 5 | 34 |
| M3 Expense Management | 8 | 6 | 8 | 10 | 5 | 5 | 42 |
| M4 Dashboard | 8 | 4 | 6 | 1 | 3 | 5 | 27 |
| M5 Reports | 7 | 3 | 6 | 7 | 3 | 5 | 31 |
| Cross-module integration | | | | | | 14 | 14 |
| **Total** | | | | | | | **192** |

---

## 3. M1 Authentication and Access Control

### 3.1 Positive

| Test case ID | Module | Scenario | Preconditions | Test steps | Expected result | Priority |
|---|---|---|---|---|---|---|
| TC-AUTH-POS-01 | M1 | Register with valid data and be logged in automatically (AC-01, FR-01.6) | Email `asha@example.com` is not registered. | 1. UI: open Register.<br>2. Enter "Asha Rao", `asha@example.com`, `Passw0rd1`, same confirmation.<br>3. Submit. | Account created. User is logged in without a separate login and lands on the dashboard. API response is 201 with `user`, `accessToken`, `tokenType` "Bearer", `expiresIn` 3600. Refresh cookie is set. No password hash in the body. | High |
| TC-AUTH-POS-02 | M1 | Registration creates exactly seven default categories (CAT-AC-01, AUTH-AC-02) | As above. | 1. Register user A.<br>2. `GET /api/categories`. | Exactly seven categories: Food, Travel, Shopping, Bills, Entertainment, Healthcare, Other. Each has `expenseCount` 0. | High |
| TC-AUTH-POS-03 | M1 | Log in later with the registered credentials (AC-01, AC-04) | User A registered, then logged out. | 1. UI: open Login.<br>2. Enter `asha@example.com` and `Passw0rd1`.<br>3. Submit. | 200, tokens issued, redirect to the dashboard. A new session exists. | High |
| TC-AUTH-POS-04 | M1 | Email is case-insensitive and trimmed at login (AUTH-BR-01) | User A registered with `asha@example.com`. | 1. API `POST /auth/login` with email `" ASHA@Example.COM "` and the correct password. | 200 and tokens issued. | Medium |
| TC-AUTH-POS-05 | M1 | Password "abcd1234" is accepted (AC-02) | Email not registered. | 1. API register with password and confirmation `abcd1234`. | 201. | High |
| TC-AUTH-POS-06 | M1 | Silent token renewal (AUTH-AC-07, FR-02.4) | User A logged in. Access token expired (advance clock 61 min). Valid refresh cookie. | 1. UI: perform any action (for example open Expenses). | Client calls refresh once, gets a new token, repeats the request. The user does not see the login screen and the page loads. | High |
| TC-AUTH-POS-07 | M1 | Session restored after page reload (AUTH-AC-16) | User A logged in. | 1. UI: reload the browser page on the dashboard. | A loading state is shown, not the login page. The user stays signed in. | High |
| TC-AUTH-POS-08 | M1 | Logout ends the session and shows the home screen (UC-03, AUTH-AC-12) | User A logged in. | 1. UI: click Logout. | `POST /auth/logout` returns 204. Refresh cookie cleared. Public landing page with Log in and Register is shown. | High |
| TC-AUTH-POS-09 | M1 | Two sessions for one user; logout ends only one (AUTH-AC-13, BR-21) | User A logged in on browser 1 and browser 2. | 1. Log out in browser 1.<br>2. In browser 2 perform an action. | Browser 2 still works. Browser 1 is signed out. | Medium |
| TC-AUTH-POS-10 | M1 | Landing page reachable without login (T-ACC-05) | Not logged in. | 1. Open `/`. | Landing page shows "Log in" and "Register" actions. No redirect. | Low |

### 3.2 Negative

| Test case ID | Module | Scenario | Preconditions | Test steps | Expected result | Priority |
|---|---|---|---|---|---|---|
| TC-AUTH-NEG-01 | M1 | Duplicate email at registration (AC-02) | User A exists. | 1. Register again with `asha@example.com`. | 409 `EMAIL_ALREADY_REGISTERED`, "This email is already registered." No new user, categories or session. | High |
| TC-AUTH-NEG-02 | M1 | Duplicate email differing by case and spaces (AUTH-AC-03) | User A exists. | 1. Register with `" ASHA@Example.COM "`. | 409. Nothing created. | High |
| TC-AUTH-NEG-03 | M1 | Login with wrong password (AC-04) | User A exists. | 1. Login with `asha@example.com` and `Wrong123`. | 401 `INVALID_CREDENTIALS`, "Email or password is incorrect." No session, no tokens. | High |
| TC-AUTH-NEG-04 | M1 | Login with unknown email (AC-04) | `nobody@example.com` not registered. | 1. Login with that email and any password. | 401, same code, message and body shape as TC-AUTH-NEG-03. | High |
| TC-AUTH-NEG-05 | M1 | Generic error does not reveal which accounts exist (AUTH-AC-05) | User A exists. | 1. Capture responses of TC-AUTH-NEG-03 and TC-AUTH-NEG-04.<br>2. Compare status, body and approximate response time. | Identical body shape and message. Response times are similar (no obvious timing difference). | High |
| TC-AUTH-NEG-06 | M1 | Reused (rotated) refresh token revokes the session (AUTH-AC-08, T-TOK-11) | User A logged in. Refresh performed once, giving cookie C2. Old cookie C1 kept. | 1. Wait more than 10 seconds.<br>2. Call `POST /auth/refresh` with C1. | 401, cookie cleared, session revoked. Using C2 afterwards also returns 401. | High |
| TC-AUTH-NEG-07 | M1 | Refresh without a cookie (T-TOK-09) | No refresh cookie. | 1. `POST /auth/refresh` with no cookie. | 401. Cookie cleared. Client would show login with "Your session has ended. Please log in again." | Medium |
| TC-AUTH-NEG-08 | M1 | Failed refresh redirects to login, not the landing page (FR-02.3) | User A logged in. Session revoked server-side. | 1. UI: perform an action. | Refresh fails. User is redirected to the Login page with a "session ended" message. | Medium |
| TC-AUTH-NEG-09 | M1 | Registration failure rolls back everything (AUTH-AC-01, T-REG-13) | Fault injection makes the default-category step fail. | 1. Submit a valid registration. | 500 "Something went wrong. Please try again." No user, no categories, no session exist. The same email can be registered later. | High |

### 3.3 Boundary

| Test case ID | Module | Scenario | Preconditions | Test steps | Expected result | Priority |
|---|---|---|---|---|---|---|
| TC-AUTH-BND-01 | M1 | Password length 7 vs 8 (AC-02) | Fresh emails. | 1. API register with a 7-character password `abcd123`.<br>2. Register with 8-character `abcd1234`. | 7 characters: 400 on `password`, nothing created. 8 characters: 201. | High |
| TC-AUTH-BND-02 | M1 | Password length 128 vs 129 (EC-05) | Fresh emails. | 1. Register with 128 characters (letters and digits).<br>2. Register with 129 characters. | 128: 201. 129: 400 "Password must be at most 128 characters." | High |
| TC-AUTH-BND-03 | M1 | Full name length 100 vs 101 (T-REG-11) | Fresh emails. | 1. Register with a 100-character name.<br>2. Register with a 101-character name. | 100: 201. 101: 400 "Full name must be at most 100 characters." | Medium |
| TC-AUTH-BND-04 | M1 | Email length 254 vs 255 (BR-23) | Fresh emails. | 1. Register with a valid 254-character email.<br>2. Register with a 255-character email. | 254: 201 (stored in lower case). 255: 400. | Medium |
| TC-AUTH-BND-05 | M1 | Access token lifetime 59 vs 61 minutes (AUTH-AC-06, T-TOK-04/05) | User A logged in, no refresh used. | 1. Advance clock to T+59 min, call a protected API.<br>2. Advance to T+61 min, call again with the same token. | 59 min: 200. 61 min: 401. | High |
| TC-AUTH-BND-06 | M1 | Refresh sliding (7 days) and absolute (30 days) limits (AUTH-AC-15, T-TOK-14/15/16) | Login at day 0. | 1. Refresh at day 6, then day 12: both succeed.<br>2. In a separate session, wait 7 days with no refresh, then refresh.<br>3. In a third session refresh daily; attempt refresh at day 30. | Step 1: both 200. Step 2: 401. Step 3: 401 at or after the 30-day cap even though the token was used daily. | Medium |

### 3.4 Validation

| Test case ID | Module | Scenario | Preconditions | Test steps | Expected result | Priority |
|---|---|---|---|---|---|---|
| TC-AUTH-VAL-01 | M1 | Each mandatory registration field missing (FR-01.1, T-REG-02) | None. | 1. API register omitting `fullName`.<br>2. Repeat omitting `email`, `password`, `confirmPassword` in turn. | Four runs, each 400 `VALIDATION_ERROR` naming the missing field. No rows created. | High |
| TC-AUTH-VAL-02 | M1 | Invalid email formats (FR-01.2) | None. | 1. Register with emails `abc`, `a@`, `a@b`, `@b.com`, `a b@c.com`. | Each: 400 "Enter a valid email address." Nothing created. | High |
| TC-AUTH-VAL-03 | M1 | Password composition rules (BR-15) | Fresh emails. | 1. Register with `abcdefgh` (no digit).<br>2. Register with `12345678` (no letter).<br>3. Register with `ab cd 123!` (spaces and symbol). | 1: 400 "must include at least one number". 2: 400 "must include at least one letter". 3: 201. | High |
| TC-AUTH-VAL-04 | M1 | Password and confirmation mismatch (FR-01.4) | None. | 1. Register with `Passw0rd1` and confirmation `Passw0rd2`. | 400 "Passwords do not match." Nothing created. | High |
| TC-AUTH-VAL-05 | M1 | Several errors reported together (E-06, T-REG-10) | None. | 1. Register with a bad email, password `abc`, and a mismatching confirmation. | One 400 response listing all failing fields (email, password, confirmPassword). | Medium |
| TC-AUTH-VAL-06 | M1 | Name of spaces only or with control characters (E-11) | None. | 1. Register with name `"     "`.<br>2. Register with a name containing a control character. | Both 400 on `fullName`. | Medium |
| TC-AUTH-VAL-07 | M1 | Server enforces validation when UI checks are bypassed (AUTH-AC-22) | None. | 1. Send every invalid payload of TC-AUTH-VAL-01 to 06 directly to the API. | Same rejections as in the UI. All failing fields reported. | High |
| TC-AUTH-VAL-08 | M1 | Malformed JSON and wrong types (T-REG-17, E-22) | None. | 1. POST non-JSON text to `/auth/register`.<br>2. POST valid JSON with `password` as a number.<br>3. Login with missing `email`, then missing `password`. | 1 and 2: 400 "The request could not be understood." 3: 400 "Email is required." / "Password is required." No session. | Medium |

### 3.5 Authorization

| Test case ID | Module | Scenario | Preconditions | Test steps | Expected result | Priority |
|---|---|---|---|---|---|---|
| TC-AUTH-AUT-01 | M1 | Protected API with no token (AC-06) | None. | 1. `GET /api/expenses`, `/categories`, `/dashboard`, `/reports` without `Authorization`. | Each returns 401 `UNAUTHENTICATED`. No data. | High |
| TC-AUTH-AUT-02 | M1 | Malformed, tampered, "none" algorithm and wrong-secret tokens (AC-31, T-TOK-03) | User A token available. | 1. Send `Bearer abc.def.ghi`.<br>2. Edit the payload of a valid token and resend.<br>3. Send a token with `alg: none`.<br>4. Send a token signed with a different secret. | Each: 401. | High |
| TC-AUTH-AUT-03 | M1 | Old access token rejected immediately after logout (AC-05, AUTH-AC-11) | User A logged in, access token T1 saved. | 1. Log out.<br>2. One minute later call `GET /api/dashboard` with T1.<br>3. Call refresh with the old cookie. | Step 2: 401 although T1 has not expired. Step 3: 401. | High |
| TC-AUTH-AUT-04 | M1 | Protected pages redirect when unauthenticated (AUTH-AC-17, T-ACC-01) | Not logged in. | 1. UI: open `/dashboard`, `/expenses`, `/categories`, `/reports` directly. | Each redirects to Login. No protected data shown. | High |
| TC-AUTH-AUT-05 | M1 | Back button after logout (T-OUT-08, EC-18) | User A logged in, then logged out. | 1. Press the browser Back button. | Protected page is not shown with data. User is redirected to Login. | Medium |
| TC-AUTH-AUT-06 | M1 | No profile edit, password change or recovery endpoints (AC-32, FR-02.7, FR-02.8) | User A logged in. | 1. Call `PUT /api/users/me`, `POST /api/auth/change-password`, `POST /api/auth/forgot-password`, `POST /api/auth/reset-password`.<br>2. UI: inspect Login page and app navigation. | Each API call returns 404 or 405. Login page has no "Forgot password" link. No profile or change-password screen exists. | High |
| TC-AUTH-AUT-07 | M1 | Identity comes only from the token (AUTH-AC-20, AUTH-FR-30) | Users A and B exist. | 1. As A, call `POST /api/categories` with a body containing `"userId": <B's id>`.<br>2. Check B's categories. | The category is created for A. B's data is unchanged. | High |

### 3.6 Integration

| Test case ID | Module | Scenario | Preconditions | Test steps | Expected result | Priority |
|---|---|---|---|---|---|---|
| TC-AUTH-INT-01 | M1, C1 | Password stored only as a salted hash (AC-03, T-REG-16) | Users A and B registered with the same password `Passw0rd1`. | 1. Inspect the stored password values in the database.<br>2. Inspect all API responses seen so far. | Stored values are hashes, differ from the plain password, and differ between A and B. No response contains a hash. | High |
| TC-AUTH-INT-02 | M1, C1 | Concurrent registration of the same email (AUTH-AC-04) | Email not registered. | 1. Send two identical register requests at the same instant. | Exactly one 201 and one 409. Exactly one user and seven categories exist. | High |
| TC-AUTH-INT-03 | M1, C1 | Refresh cookie flags and session store (AUTH-AC-09, AUTH-AC-10, T-TOK-17/18) | Deployed (HTTPS) environment. | 1. Log in and inspect the `Set-Cookie` header and response body.<br>2. Inspect the session table. | Cookie is HttpOnly, Secure, SameSite=Strict, path-limited to auth endpoints. Refresh token is not in the body, not readable by scripts, and stored only as a hash. | High |
| TC-AUTH-INT-04 | M1, C1 | Rate limiting on login and registration (AUTH-AC-18, T-LOG-08, T-REG-21) | Fresh IP and email. | 1. Make 10 failed logins, then an 11th.<br>2. Attempt a login with the correct password during the block.<br>3. Register 5 users, then a 6th from the same IP within an hour. | 11th login: 429 with `Retry-After`. Correct password during the block is also 429. 6th registration: 429 and no user created. After the window, login works again. | Medium |

---

## 4. M2 Category Management

### 4.1 Positive

| Test case ID | Module | Scenario | Preconditions | Test steps | Expected result | Priority |
|---|---|---|---|---|---|---|
| TC-CAT-POS-01 | M2 | Create a category (AC-07) | User A logged in. | 1. `POST /api/categories` `{"name":"Gym"}`.<br>2. `GET /api/categories`. | 201 with id, name "Gym". List includes it with `expenseCount` 0. | High |
| TC-CAT-POS-02 | M2 | List categories alphabetically, ignoring case (T-CAT-08, CAT-FR-04) | A has the 7 defaults plus "gym". | 1. `GET /api/categories`. | Order: Bills, Entertainment, Food, gym, Healthcare, Other, Shopping, Travel (case-insensitive alphabetical). | Low |
| TC-CAT-POS-03 | M2 | Rename a category; its expenses show the new name (BR-13, CAT-AC-12) | A has "Food" with 2 expenses. | 1. `PUT /api/categories/{Food}` `{"name":"Groceries"}`.<br>2. `GET /api/expenses`. | 200. Both expenses show category name "Groceries". Category id is unchanged. | High |
| TC-CAT-POS-04 | M2 | Rename own category changing only case (CAT-FR-09) | A has "Food". | 1. Rename "Food" to "food", then "food" to "Food". | Both 200. | Medium |
| TC-CAT-POS-05 | M2 | Delete an empty category (CAT-FR-11) | A has "Shopping" with 0 expenses. | 1. `DELETE /api/categories/{Shopping}`. | 200 `{deletedCategoryId, reassignedExpenseCount: 0, replacementCategoryId: null}`. Category no longer listed. | High |
| TC-CAT-POS-06 | M2 | Delete a category with expenses, reassigning (AC-09, CAT-AC-06) | A has "Travel" with 3 expenses totalling 1,500.00 and "Food" with 1 expense. | 1. `DELETE /api/categories/{Travel}?replacementCategoryId={Food}`.<br>2. List expenses and categories. | 200 with `reassignedExpenseCount` 3. Food now has 4 expenses. Travel is gone. Total spend is unchanged. Title, amount, date and description of the 3 expenses are unchanged. | High |
| TC-CAT-POS-07 | M2 | Same category name allowed for two users (AC-08, T-CAT-05) | Users A and B each have a "Food" default. | 1. A creates "Gym". 2. B creates "Gym". | Both 201. | Medium |
| TC-CAT-POS-08 | M2 | Each user's defaults are independent (AC-09b) | Users A and B registered. | 1. A renames "Food" to "Meals". 2. A deletes "Other". 3. B lists categories. | B still has Food and Other with unchanged names. | High |

### 4.2 Negative

| Test case ID | Module | Scenario | Preconditions | Test steps | Expected result | Priority |
|---|---|---|---|---|---|---|
| TC-CAT-NEG-01 | M2 | Duplicate name on create (AC-08) | A has "Food". | 1. Create "Food".<br>2. Create "food", `" FOOD "`, "FOOD". | Each 409 `CATEGORY_NAME_EXISTS` "You already have a category with this name." No new rows. | High |
| TC-CAT-NEG-02 | M2 | Rename to another category's name (CAT-AC-02, T-CAT-23) | A has "Food" and "Travel". | 1. Rename "Travel" to "fOOd". | 409. Both categories unchanged. | High |
| TC-CAT-NEG-03 | M2 | Delete category with expenses, no replacement (CAT-AC-09) | "Travel" has expenses. | 1. `DELETE /api/categories/{Travel}` without the parameter. | 409 `REPLACEMENT_REQUIRED` "Choose a category to move the expenses to." Nothing changes. | High |
| TC-CAT-NEG-04 | M2 | Delete only category that has expenses (AC-09a, CAT-AC-10) | A has deleted all categories but "Food", which has 2 expenses. | 1. Delete "Food". | 409 `NO_REPLACEMENT_AVAILABLE`. Category and expenses unchanged. UI delete dialog explains the block and offers "Create category". | High |
| TC-CAT-NEG-05 | M2 | Replacement is the category itself (T-CAT-36) | "Travel" has expenses. | 1. Delete "Travel" with `replacementCategoryId` = Travel's id. | 400 `INVALID_REPLACEMENT` "Select a valid category." Nothing changes. | High |
| TC-CAT-NEG-06 | M2 | Delete a category twice (EC-07, T-CAT-42) | "Gym" exists and is empty. | 1. Delete "Gym" twice. | First 200, second 404 "Category not found." | Low |
| TC-CAT-NEG-07 | M2 | Atomic failure during reassignment (AC-09, CAT-AC-07, T-CAT-40) | "Travel" has 3 expenses; fault injected mid-reassignment. | 1. Delete "Travel" with a valid replacement.<br>2. Check categories and expense counts per category. | 500 "Something went wrong. Please try again." Counts per category and the category list are exactly as before. | High |

### 4.3 Boundary

| Test case ID | Module | Scenario | Preconditions | Test steps | Expected result | Priority |
|---|---|---|---|---|---|---|
| TC-CAT-BND-01 | M2 | Name length 1, 50 and 51 characters (CAT-AC-04) | A logged in. | 1. Create names of 1, 50 and 51 characters. | 1 and 50: 201. 51: 400 "Category name must be at most 50 characters." | High |
| TC-CAT-BND-02 | M2 | Delete the last category when empty (EC-13, CAT-AC-15) | A has exactly one category, with 0 expenses. | 1. Delete it.<br>2. `GET /api/categories`.<br>3. UI: open Categories. | 200. List is empty. Categories screen shows an empty state with an Add action. App stays usable. | Medium |
| TC-CAT-BND-03 | M2 | Delete "Other" like any category (FR-03.8, T-CAT-39) | "Other" exists, empty. Another case: "Other" has expenses and another category exists. | 1. Delete empty "Other".<br>2. Re-create "Other", add an expense to it, delete it with a replacement. | Both deletions succeed under the normal rules. No category is protected. | Medium |
| TC-CAT-BND-04 | M2 | Delete a category with 5,000 expenses (EC-15, T-CAT-41) | "Travel" has 5,000 expenses. | 1. Delete "Travel" with a replacement.<br>2. Measure response time. | 200, `reassignedExpenseCount` 5000, all moved, completes within 3 seconds. | Medium |

### 4.4 Validation

| Test case ID | Module | Scenario | Preconditions | Test steps | Expected result | Priority |
|---|---|---|---|---|---|---|
| TC-CAT-VAL-01 | M2 | Missing, empty and spaces-only name (FR-03.3, T-CAT-02) | A logged in. | 1. Create with no `name`, `""`, and `"   "`. | Each 400 "Category name is required." | High |
| TC-CAT-VAL-02 | M2 | Control character in name (T-CAT-07) | A logged in. | 1. Create a name containing a control character. | 400. | Low |
| TC-CAT-VAL-03 | M2 | Emoji, non-Latin and markup in names (T-CAT-06, EC-16, EC-17) | A logged in. | 1. Create "🍕 Pizza", "खाना", `<script>alert(1)</script>`.<br>2. UI: open Categories. | All 201. Names stored as data. UI shows the script text escaped; no script runs. | Medium |
| TC-CAT-VAL-04 | M2 | Server-assigned fields are ignored (CAT-FR-23, T-CAT-11) | A logged in. | 1. Create with body `{"name":"Gym","id":"x","userId":"<B>","createdAt":"2000-01-01"}`. | Category created for A with a server id and current timestamps. | Medium |
| TC-CAT-VAL-05 | M2 | Validation enforced with frontend bypassed (CAT-AC-16) | A logged in. | 1. Send every invalid name from TC-CAT-VAL-01 to 03 and TC-CAT-BND-01 directly to the API on create and rename. | Same rejections on both create and rename. | High |

### 4.5 Authorization

| Test case ID | Module | Scenario | Preconditions | Test steps | Expected result | Priority |
|---|---|---|---|---|---|---|
| TC-CAT-AUT-01 | M2 | Every endpoint without a token (T-CAT-50) | None. | 1. Call GET list, GET one, POST, PUT, DELETE without a token and with a tampered token. | Each 401. | High |
| TC-CAT-AUT-02 | M2 | View another user's category (AC-13, FR-03.5) | A and B exist. | 1. As A, `GET /api/categories/{B.Food}`. | 404 "Category not found." No data from B. | High |
| TC-CAT-AUT-03 | M2 | Rename another user's category (T-CAT-25) | As above. | 1. As A, `PUT /api/categories/{B.Food}` `{"name":"Hacked"}`.<br>2. As B, list categories. | 404. B's "Food" is unchanged. | High |
| TC-CAT-AUT-04 | M2 | Delete another user's category (T-CAT-43) | As above. | 1. As A, `DELETE /api/categories/{B.Food}`. | 404. B's category and expenses unchanged. | High |
| TC-CAT-AUT-05 | M2 | Foreign and nonexistent ids look identical (CAT-AC-14, T-CAT-51) | As above. | 1. As A, GET `{B.Food}`, a random valid-format id, and a malformed id `abc`.<br>2. Compare status and body. | All three return identical 404 responses. | High |

### 4.6 Integration

| Test case ID | Module | Scenario | Preconditions | Test steps | Expected result | Priority |
|---|---|---|---|---|---|---|
| TC-CAT-INT-01 | M2, M3 | Foreign or nonexistent replacement category (AC-09, CAT-AC-08) | A's "Travel" has 3 expenses. B's "Food" exists. | 1. Delete Travel with `replacementCategoryId` = B.Food.<br>2. Delete Travel with a nonexistent replacement id.<br>3. Compare bodies. | Both 400 `INVALID_REPLACEMENT` with identical bodies. Travel and all 3 expenses unchanged. | High |
| TC-CAT-INT-02 | M2, M3 | Delete with reassignment loses no expense (CAT-AC-11) | A has 10 expenses across 3 categories. | 1. Record total expense count and total amount.<br>2. Delete a category with a replacement.<br>3. Record again. | Expense count and total amount identical before and after. | High |
| TC-CAT-INT-03 | M2, C1 | Concurrent creates of the same name (CAT-AC-05, T-CAT-46) | A logged in. | 1. Send two `POST` "Gym" requests simultaneously. | One 201 and one 409. Exactly one "Gym" row exists. | High |
| TC-CAT-INT-04 | M2, M3 | Delete A and add an expense into A at the same moment (CAT-AC-13, T-CAT-45) | A has categories X and Y. | 1. Concurrently: delete X (replacement Y) and `POST /expenses` into X.<br>2. Query all expenses afterwards. | The expense is either created then moved to Y, or rejected as an invalid category. No expense references a missing category. | High |
| TC-CAT-INT-05 | M2, M3 | Cross-delete of two categories (EC-08, T-CAT-44) | A has X and Y, both with expenses. | 1. Concurrently delete X (replacement Y) and delete Y (replacement X). | One succeeds, the other fails cleanly (invalid replacement or not found). No orphan expenses. | Medium |

---

## 5. M3 Expense Management

Unless stated otherwise: user A is logged in, has the seven default categories, and today is 2026-12-14.

### 5.1 Positive

| Test case ID | Module | Scenario | Preconditions | Test steps | Expected result | Priority |
|---|---|---|---|---|---|---|
| TC-EXP-POS-01 | M3 | Add an expense with all fields (AC-10) | A has "Food". | 1. UI: Add Expense: title "Lunch", amount 250, category Food, date 2026-12-14, description "With team".<br>2. Save. | 201. Confirmation shown. Expense appears in the list and the details view with amount "250.00" and category "Food". | High |
| TC-EXP-POS-02 | M3 | Add without description | As above. | 1. API `POST /expenses` without `description`. | 201; description empty. | Medium |
| TC-EXP-POS-03 | M3 | Update an expense (AC-14, UC-07) | A has expense "Lunch" 250.00. | 1. `PUT /expenses/{id}` with title "Dinner", amount 400.50, category Travel, date 2026-12-13, description "". | 200. List and details show new values. `updatedAt` changes. | High |
| TC-EXP-POS-04 | M3 | Delete an expense after confirming (EXP-AC-10, EXP-AC-11) | A has one expense. | 1. UI: click Delete, then Cancel.<br>2. Click Delete, then Confirm. | Cancel: expense remains. Confirm: 204, expense gone from the list; details return 404. | High |
| TC-EXP-POS-05 | M3 | Expenses list is newest first, 20 per page (FR-04.7, EXP-AC-05) | A has 45 expenses with varied dates. | 1. `GET /expenses?page=1`, `page=2`, `page=3`. | 20, 20 and 5 items. Order is expense date descending, then creation time descending. No item repeats or is skipped across pages. `totalItems` 45, `totalPages` 3. | High |
| TC-EXP-POS-06 | M3 | Future-dated expense is accepted (FR-04.6, EXP-AC-04) | None. | 1. Add an expense dated 2027-01-20. | 201. Appears in the list. | Medium |
| TC-EXP-POS-07 | M3 | Amount "100" is stored and shown as 100.00 (EC-02) | None. | 1. Add with amount `100`. | Returned and displayed as "100.00". | Medium |
| TC-EXP-POS-08 | M3 | Add form defaults (EXP-FR-18, T-EXP-64) | A has several categories. | 1. UI: open Add Expense. | Date defaults to today in IST (2026-12-14). No category preselected. For a user with exactly one category, it is preselected. | Low |

### 5.2 Negative

| Test case ID | Module | Scenario | Preconditions | Test steps | Expected result | Priority |
|---|---|---|---|---|---|---|
| TC-EXP-NEG-01 | M3 | Add with zero categories (AC-33, EXP-FR-11) | A has deleted all categories. | 1. UI: open Add Expense.<br>2. API `POST /expenses` with any category id. | UI shows "Create a category first" with a link to Categories. API returns 409 `CATEGORY_REQUIRED`. Nothing saved. | High |
| TC-EXP-NEG-02 | M3 | Add using another user's category (AC-12) | B's "Food" id known. | 1. As A, `POST /expenses` with `categoryId` = B.Food. | 400 "Select a valid category." Nothing saved. | High |
| TC-EXP-NEG-03 | M3 | Add using a nonexistent category | None. | 1. `POST /expenses` with a random valid-format category id. | 400, body identical to TC-EXP-NEG-02. | High |
| TC-EXP-NEG-04 | M3 | Update using another user's category (EXP-AC-09, T-EXP-42) | A has an expense. | 1. `PUT` the expense with `categoryId` = B.Food. | 400. Expense unchanged. | High |
| TC-EXP-NEG-05 | M3 | Update or delete an already deleted expense (E-08, T-EXP-44) | Expense deleted. | 1. `PUT` and `DELETE` its id. | Both 404 "Expense not found." | Medium |
| TC-EXP-NEG-06 | M3 | Failure during add, update or delete leaves data unchanged (EXP-AC-15, T-EXP-49) | Fault injected into the save step. | 1. Attempt add, update and delete in turn.<br>2. Check data. | Each returns 500 "Something went wrong. Please try again." Data unchanged. | Medium |

### 5.3 Boundary

| Test case ID | Module | Scenario | Preconditions | Test steps | Expected result | Priority |
|---|---|---|---|---|---|---|
| TC-EXP-BND-01 | M3 | Smallest and largest valid amount (EXP-AC-01) | None. | 1. Add amount `0.01`.<br>2. Add amount `9999999.99`. | Both 201 and stored exactly. | High |
| TC-EXP-BND-02 | M3 | Just outside the amount range (EXP-AC-01) | None. | 1. Add amount `0`, `0.00`, `0.009`, `0.001`, `10000000.00`. | Each 400 with the matching message ("greater than 0", "at most 2 decimal places", "cannot exceed 9,999,999.99"). Nothing saved. | High |
| TC-EXP-BND-03 | M3 | Date range limits (EXP-BR-04, T-EXP-06/07) | None. | 1. Add dates `1900-01-01` and `2100-12-31`.<br>2. Add dates `1899-12-31` and `2101-01-01`. | Step 1: both 201. Step 2: both 400. | Medium |
| TC-EXP-BND-04 | M3 | Leap-day dates (EXP-AC-03) | None. | 1. Add date `2028-02-29`.<br>2. Add date `2027-02-29`. | 2028-02-29: 201. 2027-02-29: 400 "Enter a valid date (YYYY-MM-DD)." | Medium |
| TC-EXP-BND-05 | M3 | Title length 1, 100, 101 (T-EXP-09) | None. | 1. Add titles of 1, 100 and 101 characters. | 1 and 100: 201. 101: 400 "Title must be at most 100 characters." | Medium |
| TC-EXP-BND-06 | M3 | Description length 500 and 501 (T-EXP-10) | None. | 1. Add with 500-character, then 501-character descriptions. | 500: 201. 501: 400 "Description must be at most 500 characters." | Medium |
| TC-EXP-BND-07 | M3 | Pagination at 20, 21, 40, 41 items (EC-17, T-EXP-31) | A has exactly N expenses (run for each N). | 1. List all pages for N = 20, 21, 40, 41. | Pages: N=20 → 1 page (20). N=21 → 2 pages (20, 1). N=40 → 2 pages. N=41 → 3 pages (20, 20, 1). | Medium |
| TC-EXP-BND-08 | M3 | Page beyond last and delete-last-item-on-last-page (EC-18, T-EXP-33/50) | A has 21 expenses. | 1. `GET /expenses?page=999`.<br>2. UI: on page 2 delete its only expense. | Page 999: 200 with empty `items`. After step 2 the UI returns to page 1 and shows a valid page. | Low |

### 5.4 Validation

| Test case ID | Module | Scenario | Preconditions | Test steps | Expected result | Priority |
|---|---|---|---|---|---|---|
| TC-EXP-VAL-01 | M3 | Each mandatory field missing (AC-11, T-EXP-03) | None. | 1. Add with `title` missing, then `amount`, `categoryId`, `expenseDate` in turn (4 runs). | Each 400 naming the missing field with its message. Nothing saved. | High |
| TC-EXP-VAL-02 | M3 | Invalid amount formats (T-EXP-05) | None. | 1. Add amount `-5`, `abc`, `1e3`, `1,000`, `₹100`, `1,00,000`, `""`, `null`, boolean `true`. | Each 400 ("Enter a valid amount." or "Amount is required."). Nothing saved. | High |
| TC-EXP-VAL-03 | M3 | Amount more than 2 decimals is rejected, not rounded (EXP-BR-01) | None. | 1. Add amount `100.555`. | 400 "Amount can have at most 2 decimal places." No row saved. | High |
| TC-EXP-VAL-04 | M3 | Accepted amount formats (EXP-FR / T-EXP-04) | None. | 1. Add amounts `"100"`, `100.5`, `"007.50"` (string and number forms). | All 201. Stored as 100.00, 100.50, 7.50. | Medium |
| TC-EXP-VAL-05 | M3 | Invalid dates (E-03, T-EXP-07) | None. | 1. Add dates `2026-02-30`, `2026-13-01`, `2026-1-5`, `14/12/2026`, `yesterday`, `""`. | Each 400. Nothing saved. | High |
| TC-EXP-VAL-06 | M3 | Title spaces only; title trimmed | None. | 1. Add title `"   "`.<br>2. Add title `"  Lunch  "`. | 1: 400 "Title is required." 2: 201 with title "Lunch". | Medium |
| TC-EXP-VAL-07 | M3 | Multiple invalid fields at once (T-EXP-15) | None. | 1. Add with empty title, amount 0, invalid date, missing category. | One 400 listing all four fields. | Medium |
| TC-EXP-VAL-08 | M3 | Malformed body and invalid page values (E-10, T-EXP-17, T-EXP-33) | None. | 1. POST invalid JSON.<br>2. `GET /expenses?page=0`, `-1`, `abc`. | 1: 400 "The request could not be understood." 2: 400 "Page must be a whole number of 1 or more." | Medium |
| TC-EXP-VAL-09 | M3 | Markup and SQL text stored as data (EC-19, T-EXP-16) | None. | 1. Add title `<script>alert(1)</script>` and description `'; DROP TABLE expenses;--`.<br>2. UI: view list and details. | 201. Text is displayed escaped, no script runs, tables intact. | High |
| TC-EXP-VAL-10 | M3 | Server-assigned fields are ignored (EXP-AC-12, T-EXP-14) | None. | 1. Add with body containing `id`, `userId` = B, `createdAt` = 2000-01-01. | Expense is owned by A with a server-generated id and current timestamps. | High |

### 5.5 Authorization

| Test case ID | Module | Scenario | Preconditions | Test steps | Expected result | Priority |
|---|---|---|---|---|---|---|
| TC-EXP-AUT-01 | M3 | All endpoints require a token (E-11) | None. | 1. Call list, details, add, update, delete without a token or with an invalid one. | Each 401. | High |
| TC-EXP-AUT-02 | M3 | View another user's expense (AC-13) | B has expense `E_B`. | 1. As A, `GET /expenses/{E_B}`. | 404 "Expense not found." No data revealed. | High |
| TC-EXP-AUT-03 | M3 | Update another user's expense (T-EXP-43) | As above. | 1. As A, `PUT /expenses/{E_B}` with valid values.<br>2. As B, read `E_B`. | 404. B's expense unchanged. | High |
| TC-EXP-AUT-04 | M3 | Delete another user's expense | As above. | 1. As A, `DELETE /expenses/{E_B}`. | 404. `E_B` still exists. | High |
| TC-EXP-AUT-05 | M3 | List shows only own expenses; no existence leak (EXP-AC-14, T-EXP-34/35) | A and B each have expenses. | 1. As A, list all pages.<br>2. As A, GET `E_B`, a nonexistent id, and a malformed id. | List contains only A's expenses. The three GETs return identical 404 responses. | High |

### 5.6 Integration

| Test case ID | Module | Scenario | Preconditions | Test steps | Expected result | Priority |
|---|---|---|---|---|---|---|
| TC-EXP-INT-01 | M3, M4 | Add, edit and delete are reflected on the dashboard (AC-17, EXP-FR-12) | A has some December expenses. | 1. Note dashboard current-month total.<br>2. Add an expense of 500.00 in December; reload dashboard.<br>3. Edit it to 700.00; reload.<br>4. Delete it; reload. | Total goes +500.00, then +700.00 vs. original, then back to the original. Transaction count changes accordingly. | High |
| TC-EXP-INT-02 | M3, C1 | Idempotent add (EXP-AC-13, T-EXP-18/19/20) | None. | 1. `POST /expenses` with header `Idempotency-Key: K1`, then repeat the identical request.<br>2. Repeat with key K1 but a different body.<br>3. Send two identical requests with no key. | 1: one expense; second response returns the same expense (201). 2: 422 `IDEMPOTENCY_KEY_REUSED`. 3: two separate expenses. | High |
| TC-EXP-INT-03 | M3, C1 | Exact decimal money (EXP-AC-02, T-EXP-21) | None. | 1. Add ten expenses of 0.10 on the same day.<br>2. Check dashboard and report totals. | Total is exactly "1.00" on both. | High |
| TC-EXP-INT-04 | M3, C1 | Database rejects invalid rows (AC-23, T-EXP-62) | Direct database access in a test environment. | 1. Insert an expense with amount 0, then -1.<br>2. Insert with a missing category id.<br>3. Insert with a category owned by a different user than the expense's user. | All four inserts fail through constraints. No row added. | High |
| TC-EXP-INT-05 | M3, M2 | Concurrent updates and update during category delete (T-EXP-47, T-EXP-48) | A has expense E in category X; Y exists. | 1. Send two `PUT` requests to E at the same time.<br>2. Concurrently update E (category X) and delete X with replacement Y. | 1: both complete; final state equals one of the two with no corruption. 2: update either lands in Y or is rejected as an invalid category; E never references a missing category. | Medium |

---

## 6. M4 Dashboard

Unless stated otherwise: user A is logged in, and today is 2026-12-14 (IST). "Current month" = 2026-12; "previous month" = 2026-11.

### 6.1 Positive

| Test case ID | Module | Scenario | Preconditions | Test steps | Expected result | Priority |
|---|---|---|---|---|---|---|
| TC-DASH-POS-01 | M4 | Current and previous month totals and count (AC-15, DASH-AC-01) | December: Food 1,000.00 and Travel 500.00 (2 expenses). November: Food 2,000.00 (1 expense). | 1. UI/API: open the dashboard. | Current total 1,500.00, count 2; previous total 2,000.00. Values match an independent calculation. | High |
| TC-DASH-POS-02 | M4 | Highest-spending category (FR-05.4) | December: Food 1,000.00, Travel 500.00. | 1. Open the dashboard. | Highest category: Food with 1,000.00. | High |
| TC-DASH-POS-03 | M4 | Tied highest categories are all shown (Q-11, DASH-AC-03) | December: Food 500.00 and Travel 500.00, Bills 100.00. | 1. Open the dashboard. | `highestCategory.categories` contains Food and Travel, alphabetically. Bills is absent. | High |
| TC-DASH-POS-04 | M4 | Monthly chart is a 6-month bar chart (FR-05.5, DASH-AC-05, DASH-AC-15) | Expenses in Aug, Nov and Dec 2026 only. | 1. Open the dashboard. | Bar chart shows 2026-07 to 2026-12, oldest first, exactly 6 bars; months with no spending are 0.00. | High |
| TC-DASH-POS-05 | M4 | Category chart is a current-month pie (FR-05.6) | December: Food 1,000.00, Travel 500.00. | 1. Open the dashboard. | Pie chart shows only Food and Travel, largest first, with percentages 66.7% and 33.3%. | High |
| TC-DASH-POS-06 | M4 | Five most recent transactions (FR-05.7, DASH-AC-07) | 8 expenses with various dates up to 2026-12-14, including two on the same date created at different times. | 1. Open the dashboard. | Exactly 5 shown: expense date descending, ties by creation time descending. Each shows title, amount, category and date. | High |
| TC-DASH-POS-07 | M4 | Pie chart sums to current-month total (DASH-AC-06, T-DASH-33) | Several December expenses in several categories. | 1. Sum the pie amounts. 2. Compare with the current-month total and the December bar. | All three are equal. | High |
| TC-DASH-POS-08 | M4 | Dashboard is shown after login and registration (FR-02.6, DASH-FR-14) | User A exists. | 1. Log in. 2. Register a new user. | Both land on the dashboard. | Medium |

### 6.2 Negative

| Test case ID | Module | Scenario | Preconditions | Test steps | Expected result | Priority |
|---|---|---|---|---|---|---|
| TC-DASH-NEG-01 | M4 | New user with no data shows empty states (AC-18, DASH-FR-11) | Brand-new user. | 1. Open the dashboard. | API 200: `hasAnyExpenses` false, totals "0.00", `highestCategory` null, six zero months, empty breakdown and recent list. UI shows friendly empty messages and an Add Expense action; no error. | High |
| TC-DASH-NEG-02 | M4 | Expenses only in earlier months (DASH-AC-04, DASH-FR-12) | Expenses only in Oct and Nov 2026. | 1. Open the dashboard. | Current total ₹0.00, count 0, highest category "none", pie shows "No expenses this month", bar chart and recent list still show earlier data. | High |
| TC-DASH-NEG-03 | M4 | Load failure shows an error, not zeros (DASH-AC-12, T-DASH-47) | Fault injected into data read. | 1. Open the dashboard. | Error message with Retry. No zero-value dashboard. Other pages still work. | High |
| TC-DASH-NEG-04 | M4 | Expired access token on open (T-DASH-48, E-03) | Access token expired; valid refresh cookie. | 1. Open the dashboard. | Silent refresh and one retry; dashboard loads. If refresh fails, Login page with "session ended" message. | Medium |

### 6.3 Boundary

| Test case ID | Module | Scenario | Preconditions | Test steps | Expected result | Priority |
|---|---|---|---|---|---|---|
| TC-DASH-BND-01 | M4 | Month-end and month-start expenses (AC-16, T-DASH-02) | Expenses dated 2026-11-30 and 2026-12-01. | 1. Open the dashboard. | 2026-11-30 counts in November (previous month); 2026-12-01 counts in December (current month). | High |
| TC-DASH-BND-02 | M4 | January: previous month is December of the prior year (EC-02, T-DASH-03) | Clock at 2027-01-15. Expenses in Dec 2026 and Aug 2026. | 1. Open the dashboard. | Previous month is 2026-12. The 6-month window is 2026-08 to 2027-01. | High |
| TC-DASH-BND-03 | M4 | IST month boundary (DASH-AC-02, T-DASH-04) | Controllable clock. Expense dated 2027-01-05. | 1. Set clock 2026-12-31 18:29 UTC; open dashboard.<br>2. Set clock 2026-12-31 18:30 UTC; reload. | 18:29 UTC: current month 2026-12. 18:30 UTC (= 2027-01-01 00:00 IST): current month 2027-01. | High |
| TC-DASH-BND-04 | M4 | Future-dated expenses (DASH-AC-08, T-DASH-08/09/31) | A future expense dated 2026-12-20 (current month) and another dated 2027-02-10. | 1. Open the dashboard. | 2026-12-20 expense is included in current total, count, pie and bar, but not in recent transactions. 2027-02-10 appears nowhere on the dashboard. | High |
| TC-DASH-BND-05 | M4 | Fewer than five expenses; exactly five; same-day ties (EC-14, EC-15) | Run with 3, 5 and 8 expenses; include several on one date. | 1. Open the dashboard in each case. | 3 → 3 listed; 5 → 5; 8 → 5. Same-day ties ordered by creation time descending, then id (stable). | Medium |
| TC-DASH-BND-06 | M4 | Very large totals and exact sums (EC-20, EC-21) | Expenses totalling more than 9,999,999.99 in the month; also ten of 0.10. | 1. Open the dashboard. | Large total is exact and not truncated in layout. Ten 0.10 expenses give "1.00". | Medium |

### 6.4 Validation

| Test case ID | Module | Scenario | Preconditions | Test steps | Expected result | Priority |
|---|---|---|---|---|---|---|
| TC-DASH-VAL-01 | M4 | Client time, timezone and query parameters are ignored (DASH-AC-13, T-DASH-05) | Data in several months. | 1. Set browser timezone and OS clock to another zone/date.<br>2. Call `GET /dashboard?month=2020-01&tz=UTC`. | Response identical to the baseline; parameters ignored. | Medium |

### 6.5 Authorization

| Test case ID | Module | Scenario | Preconditions | Test steps | Expected result | Priority |
|---|---|---|---|---|---|---|
| TC-DASH-AUT-01 | M4 | Dashboard requires authentication (T-DASH-45) | None. | 1. `GET /api/dashboard` with no token, a malformed token and an expired token. | Each 401 `UNAUTHENTICATED`. | High |
| TC-DASH-AUT-02 | M4 | Other users' expenses never affect figures (DASH-AC-09, T-DASH-44) | B has large expenses in December. A has a few. | 1. Open A's dashboard before and after B adds expenses. | A's figures are identical; B's data never appears in any section. | High |
| TC-DASH-AUT-03 | M4 | Dashboard response is not cacheable (T-DASH-49) | A logged in. | 1. Inspect response headers of `GET /dashboard`. | Headers forbid caching (for example `Cache-Control: no-store`). | Low |

### 6.6 Integration

| Test case ID | Module | Scenario | Preconditions | Test steps | Expected result | Priority |
|---|---|---|---|---|---|---|
| TC-DASH-INT-01 | M4, M3 | Editing an expense's date moves it between months (EC-16, T-DASH-10) | An expense of 300.00 dated 2026-12-05. | 1. Note totals. 2. Edit its date to 2026-11-20. 3. Reload dashboard. | Current-month total falls by 300.00 and count by 1; previous-month total rises by 300.00. | High |
| TC-DASH-INT-02 | M4, M2 | Category delete with reassignment keeps totals (DASH-AC-10, T-DASH-43) | Travel 500.00 and Food 1,000.00 in December. | 1. Delete Travel with replacement Food.<br>2. Reload dashboard. | Current total unchanged (1,500.00). Pie shows one Food slice of 1,500.00. Highest category is Food. | High |
| TC-DASH-INT-03 | M4, M2 | Category rename appears on next load (DASH-AC-11) | Food has expenses; Food is highest category. | 1. Rename Food to Groceries.<br>2. Reload dashboard. | "Groceries" appears in highest category, pie and recent transactions. | Medium |
| TC-DASH-INT-04 | M4, M3 | Consistency under concurrent writes (DASH-FR-10, T-DASH-46) | Load-test harness. | 1. While creating expenses repeatedly, call `GET /dashboard` many times. | In every response the pie sum equals the current-month total and the current-month bar. | Medium |
| TC-DASH-INT-05 | M4, C1 | Performance with 5,000 expenses (AC-24, T-DASH-50) | A has 5,000 expenses over 6+ months. | 1. Open the dashboard; measure time to full render. | Loads within 3 seconds. | Medium |

---

## 7. M5 Reports

Unless stated otherwise: user A is logged in, today is 2026-12-14 (IST), and all categories belong to A.

### 7.1 Positive

| Test case ID | Module | Scenario | Preconditions | Test steps | Expected result | Priority |
|---|---|---|---|---|---|---|
| TC-RPT-POS-01 | M5 | Default filter on first open (FR-06.10, RPT-AC-01) | December expenses exist. | 1. UI: open Reports. | Start 2026-12-01, end 2026-12-31, category All; the report for that filter is shown without any further action. | High |
| TC-RPT-POS-02 | M5 | Report shows total, breakdown, trend, transactions (FR-06.3 to 06.6) | Expenses across Oct, Nov, Dec 2026 in several categories. | 1. Filter 2026-10-01 to 2026-12-14, All.<br>2. Review all four sections. | Total, count, category-wise spending, three monthly trend entries and the first 20 transactions are shown and match independent calculation. | High |
| TC-RPT-POS-03 | M5 | Single-category filter (AC-19, RPT-AC-07) | Food and Travel expenses in range. | 1. Filter by category Food over the range. | Every section includes only Food; breakdown has one row equal to the total. | High |
| TC-RPT-POS-04 | M5 | Pagination keeps aggregates constant (RPT-AC-04, T-RPT-23) | 45 matching expenses. | 1. Open pages 1, 2, 3. | 20, 20, 5 items. Total, breakdown and trend are identical on every page. | High |
| TC-RPT-POS-05 | M5 | Four-way agreement (AC-20, RPT-AC-05) | 45 expenses in several categories and months. | 1. Sum all transactions across all pages.<br>2. Sum the breakdown. 3. Sum the trend. 4. Compare with the total. | All four values are equal. | High |
| TC-RPT-POS-06 | M5 | Trend across a year boundary (RPT-AC-06, T-RPT-24) | Expenses on 2026-11-10, 2026-11-20, 2027-02-05, 2027-02-15 and in Dec and Jan. | 1. Filter 2026-11-15 to 2027-02-10. | Trend has exactly 2026-11, 2026-12, 2027-01, 2027-02. November counts only 11-20 onward; February only up to 02-10. Months with no spending show "0.00". | High |
| TC-RPT-POS-07 | M5 | Results reflect changes on the next run (RPT-AC-12) | Report open for December. | 1. Add, then edit, then delete an expense in December, re-applying filters each time. | Each re-run shows the updated total, count, charts and list. | Medium |

### 7.2 Negative

| Test case ID | Module | Scenario | Preconditions | Test steps | Expected result | Priority |
|---|---|---|---|---|---|---|
| TC-RPT-NEG-01 | M5 | Start date after end date (AC-21, FR-06.7) | None. | 1. UI/API: start 2026-12-20, end 2026-12-10. | 400 "Start date must not be after end date." No report is produced; in the UI the previous report stays visible and inputs are kept. | High |
| TC-RPT-NEG-02 | M5 | No matching expenses (RPT-AC-10, T-RPT-40) | A has no expenses in the chosen range. | 1. Filter 2020-01-01 to 2020-01-31. | 200; total "0.00"; message "No expenses match your filters"; empty list and breakdown; trend lists 2020-01 with "0.00". Not an error. | High |
| TC-RPT-NEG-03 | M5 | Report failure shows an error, not a zero report (RPT-AC-14) | Fault injected. | 1. Run a report. | Error with Retry; no zero-value report displayed. Retry works once the fault is cleared. | Medium |

### 7.3 Boundary

| Test case ID | Module | Scenario | Preconditions | Test steps | Expected result | Priority |
|---|---|---|---|---|---|---|
| TC-RPT-BND-01 | M5 | Inclusive start and end dates (AC-19, RPT-AC-02) | Expenses dated 2026-11-30, 2026-12-01, 2026-12-31, 2027-01-01. | 1. Filter 2026-12-01 to 2026-12-31. | Only 2026-12-01 and 2026-12-31 are included. | High |
| TC-RPT-BND-02 | M5 | Single-day range (RPT-AC-03, EC-01) | Expenses on 12-13, 12-14, 12-15. | 1. Filter start = end = 2026-12-14. | Only the 12-14 expense; trend has one entry equal to the total. | High |
| TC-RPT-BND-03 | M5 | Supported date limits (RPT-BR-04, T-RPT-07) | None. | 1. Filter 1900-01-01 to 2100-12-31.<br>2. Filter start 1899-12-31.<br>3. Filter end 2101-01-01. | 1: 200. 2 and 3: 400. | Medium |
| TC-RPT-BND-04 | M5 | Very long range remains usable (EC-06, RPT-AC-17, T-RPT-61) | A has 5,000 expenses. | 1. Filter 1900-01-01 to 2100-12-31. | Response within the 3-second target. Trend has 2,412 monthly entries; UI remains usable (scroll or compact chart). | Medium |
| TC-RPT-BND-05 | M5 | Range including future dates (EC-07, T-RPT-32) | Expense dated 2027-03-10. | 1. Filter 2027-03-01 to 2027-03-31. | The future-dated expense is included. | Medium |
| TC-RPT-BND-06 | M5 | Page beyond last page (T-RPT-10) | 45 matching expenses. | 1. `GET /reports?...&page=999`. | 200 with empty `items`; total, breakdown and trend unchanged. | Low |

### 7.4 Validation

| Test case ID | Module | Scenario | Preconditions | Test steps | Expected result | Priority |
|---|---|---|---|---|---|---|
| TC-RPT-VAL-01 | M5 | Missing dates (E-01, T-RPT-05) | None. | 1. API without `startDate`; without `endDate`; without both. | Each 400 naming the missing field(s): "Start date is required." / "End date is required." | High |
| TC-RPT-VAL-02 | M5 | Malformed and impossible dates (E-02, T-RPT-06) | None. | 1. Use `14-12-2026`, `2026-13-01`, `2026-02-30`, `2027-02-29`, `abc`, empty. | Each 400 "Enter a valid start/end date (YYYY-MM-DD)." | High |
| TC-RPT-VAL-03 | M5 | Invalid page values (E-05) | None. | 1. Use `page=0`, `-1`, `abc`. | Each 400 "Page must be a whole number of 1 or more." | Medium |
| TC-RPT-VAL-04 | M5 | Category filter values (T-RPT-08, T-RPT-09) | A has category Food. | 1. `categoryId` = Food's id; `all`; omitted; a foreign category id; a nonexistent id. | Food: only Food. `all` and omitted: all categories. Foreign and nonexistent: identical 400 "Select a valid category." | High |
| TC-RPT-VAL-05 | M5 | Several invalid fields reported together (T-RPT-13) | None. | 1. Send a bad `startDate`, missing `endDate`, bad `page` and a foreign category. | One 400 listing every failing field. | Medium |
| TC-RPT-VAL-06 | M5 | Validation enforced with frontend bypassed (RPT-AC-08) | None. | 1. Send every invalid input above directly to the API. | Same rejections as the UI produces. | High |
| TC-RPT-VAL-07 | M5 | Unknown and timezone parameters ignored (T-RPT-12, RPT-AC-16, T-RPT-62) | Data around month boundaries. | 1. Add `tz=UTC&foo=bar` to a valid request.<br>2. Change the browser timezone and re-run. | Results identical to the baseline. | Low |

### 7.5 Authorization

| Test case ID | Module | Scenario | Preconditions | Test steps | Expected result | Priority |
|---|---|---|---|---|---|---|
| TC-RPT-AUT-01 | M5 | Reports require authentication (T-RPT-46) | None. | 1. `GET /api/reports?...` with no token, a bad token, an expired token. | Each 401. | High |
| TC-RPT-AUT-02 | M5 | Another user's expenses never included (RPT-AC-11, T-RPT-45) | B has expenses in the same range and category names. | 1. Run the same report for A before and after B adds expenses. | A's results are identical; no item, total, trend or breakdown row from B. | High |
| TC-RPT-AUT-03 | M5 | Filtering by another user's category id (RPT-AC-09) | B.Food id known. | 1. As A, run a report with `categoryId` = B.Food. | 400 "Select a valid category." with a body identical to a nonexistent id. No B data. | High |

### 7.6 Integration

| Test case ID | Module | Scenario | Preconditions | Test steps | Expected result | Priority |
|---|---|---|---|---|---|---|
| TC-RPT-INT-01 | M5, M2 | Category delete with reassignment (RPT-AC-13, T-RPT-43) | Travel 500.00 and Food 1,000.00 in range. | 1. Delete Travel with replacement Food.<br>2. Run a report for the range, All, then filtered by Food. | Total unchanged (1,500.00). Filter by Food includes the moved expenses (1,500.00). | High |
| TC-RPT-INT-02 | M5, M2 | Selected category deleted while the filter is open (EC-10, T-RPT-44) | Report page open with category Travel selected. | 1. In another tab, delete Travel.<br>2. Apply filters in the first tab. | 400 "Select a valid category."; the client reloads categories and resets the filter to All. | Medium |
| TC-RPT-INT-03 | M5, M3 | Dashboard and report agree (cross-module consistency) | December expenses. | 1. Open the dashboard current-month total.<br>2. Run a report for 2026-12-01 to 2026-12-31, All. | Report total equals the dashboard current-month total; the category breakdown matches the dashboard pie. | High |
| TC-RPT-INT-04 | M5, C2 | Exact decimals and large totals (EC-14, EC-15, T-RPT-27/28) | Ten expenses of 0.10; separately expenses summing above 9,999,999.99. | 1. Run a report covering each set. | 1.00 exactly; large total exact and formatted without truncation. | High |
| TC-RPT-INT-05 | M5, C1 | Performance with 5,000 expenses (AC-24, T-RPT-60) | A has 5,000 expenses. | 1. Run reports across a wide range and paginate. | Each response within 3 seconds. | Medium |

---

## 8. Cross-module integration and end-to-end

These cases span several modules and are the preferred Playwright end-to-end candidates.

| Test case ID | Module | Scenario | Preconditions | Test steps | Expected result | Priority |
|---|---|---|---|---|---|---|
| TC-INT-INT-01 | M1, M2, M3, M4 | New-user journey (UC-01, UC-05, UC-09) | None. | 1. Register user A.<br>2. Open Categories: confirm 7 defaults.<br>3. Add an expense of 250.00 in Food dated today.<br>4. Open Dashboard. | Dashboard shows current total 250.00, count 1, highest category Food, one pie slice, and the expense in recent transactions. | High |
| TC-INT-INT-02 | M1, M5 | Report journey after login (UC-02, UC-10) | A has expenses. | 1. Log in.<br>2. Open Reports (default month).<br>3. Change to a custom range and category.<br>4. Page through results. | Defaults applied; custom filters update all sections; paging keeps totals constant. | High |
| TC-INT-INT-03 | M1, M3 | Session expiry while filling an expense form (EC-24, T-EXP-68) | A logged in. | 1. Open Add Expense and fill the form.<br>2. Advance clock past 60 minutes.<br>3. Submit. | Submit gets 401, the client silently refreshes and repeats once. Typed data kept. Expense saved once. | High |
| TC-INT-INT-04 | M1, M3, M4 | Logout stops access to data (AC-05) | A logged in with data. | 1. Copy the access token.<br>2. Log out.<br>3. Replay the token against `/expenses`, `/dashboard`, `/reports`, `/categories`. | All 401; no data. UI shows the landing page. | High |
| TC-INT-INT-05 | M2, M3, M4, M5 | Category lifecycle with data (AC-09) | A has Travel (3 expenses) and Food. | 1. Rename Travel to Trips.<br>2. Verify expense list, dashboard, report show "Trips".<br>3. Delete Trips with replacement Food.<br>4. Verify all views again. | Step 2 shows "Trips" everywhere. Step 4 shows the 3 expenses under Food; no totals change; Trips is absent from filters and charts. | High |
| TC-INT-INT-06 | M2, M3 | Zero-category lifecycle (AC-33, FR-03.8, FR-03.9) | A has seven empty categories. | 1. Delete all seven categories.<br>2. Open Add Expense.<br>3. Open Reports and Dashboard.<br>4. Create a category and add an expense. | Step 2: "Create a category first". Step 3: pages load with empty states and the report selector offers only "All". Step 4 succeeds. Defaults are not re-created. | Medium |
| TC-INT-INT-07 | M1, M2, M3, M4, M5 | Two-user isolation across all modules (AC-13, R-2) | Users A and B each have categories and expenses. | 1. As A, request every endpoint of M2 to M5 using B's ids (category, expense, replacement, report filter).<br>2. Compare dashboard and report results of A before and after B's activity. | Every foreign id returns 404 (or 400 for foreign category in a payload/filter) identical to a nonexistent id. A's figures never change. B's data is untouched. | High |
| TC-INT-INT-08 | M3, M4, M5 | Date boundary at IST midnight (R-3, EXP T-EXP-69) | Expenses dated 2026-12-31 and 2027-01-01. Controllable clock. | 1. Set clock to 2026-12-31 18:29 UTC; check dashboard and default report.<br>2. Set clock to 18:30 UTC and reload. | Before: December month, default report 2026-12-01 to 2026-12-31. After: January 2027, default report 2027-01-01 to 2027-01-31. Expenses fall in their own months. | High |
| TC-INT-INT-09 | M1, C1 | Registration atomicity with category creation (FR-01.7) | Fault injection into default-category step. | 1. Register; observe failure.<br>2. Remove the fault and register with the same email. | First attempt leaves no user or categories. Second attempt succeeds with exactly 7 categories. | High |
| TC-INT-INT-10 | M1, C1 | Server restart between login and refresh (T-NFR-02) | User A logged in. | 1. Restart the backend.<br>2. Reload the UI page. | Session record survives; refresh works; user stays signed in. | Medium |
| TC-INT-INT-11 | M3, C1 | Retry after timeout with idempotency key (FR-04.9, EC-10) | Network fault between server save and client response. | 1. Submit Add Expense; simulate a lost response.<br>2. Client retries with the same idempotency key. | Only one expense is created. Retry returns the original expense. | High |
| TC-INT-INT-12 | C3 | Responsive layout on every screen (AC-22, NFR-04) | Logged in with data. | 1. At 360 px, tablet and desktop widths open Landing, Register, Login, Dashboard, Expenses (list, form, delete dialog), Categories (list, delete dialog), Reports. | No horizontal scrolling and no hidden controls; charts resize; tables adapt. | Medium |
| TC-INT-INT-13 | C3 | Accessibility baseline (NFR-03, T-NFR-05, DASH-AC-16) | None. | 1. Operate Register, Login, Add Expense and Reports with keyboard only.<br>2. Check labels, focus order, error announcements, chart text alternatives, contrast. | All controls reachable; errors announced; chart values available as text; contrast adequate. | Low |
| TC-INT-INT-14 | C1 | No secrets in logs and responses (AUTH-AC-21, T-NFR-01) | Logging enabled. | 1. Perform register, login success and failure, refresh, logout and an error.<br>2. Inspect application logs and API responses. | No password, token or hash appears in any log line or response (other than the access token where specified in login/register/refresh bodies). | High |

---

## 9. Traceability matrix (summary)

| Requirement | Test cases |
|---|---|
| FR-01 Registration | TC-AUTH-POS-01/02/05, NEG-01/02/09, BND-01 to 04, VAL-01 to 08, INT-02, TC-INT-INT-01/09 |
| FR-02 Login and logout | TC-AUTH-POS-03 to 09, NEG-03 to 08, AUT-01 to 07, BND-05/06, TC-INT-INT-03/04/10 |
| FR-03 Categories | TC-CAT-* |
| FR-04 Expenses | TC-EXP-*, TC-INT-INT-06/11 |
| FR-05 Dashboard | TC-DASH-*, TC-INT-INT-01/05/08 |
| FR-06 Reports | TC-RPT-*, TC-INT-INT-02/05/08 |
| NFR-01 Security | TC-AUTH-AUT-*, TC-CAT-AUT-*, TC-EXP-AUT-*, TC-DASH-AUT-*, TC-RPT-AUT-*, TC-AUTH-INT-01/03/04, TC-INT-INT-07/14 |
| NFR-02 Performance | TC-CAT-BND-04, TC-DASH-INT-05, TC-RPT-BND-04, TC-RPT-INT-05 |
| NFR-03/04 Usability, responsive | TC-INT-INT-12/13 |
| NFR-06 Data integrity | TC-EXP-INT-04, TC-CAT-INT-03/04/05, TC-EXP-INT-03 |
| AC-01 to AC-06, AC-31, AC-32 | TC-AUTH-* |
| AC-07 to AC-09b, AC-33 | TC-CAT-*, TC-EXP-NEG-01 |
| AC-10 to AC-14, AC-23 | TC-EXP-* |
| AC-15 to AC-18, AC-24 | TC-DASH-* |
| AC-19 to AC-21 | TC-RPT-* |

---

## 10. Notes, assumptions and spec observations

| # | Note |
|---|---|
| 1 | **Assumptions used.** Several expected results rely on items the specs label **[Assumption]** or **[Recommendation]** but later mark confirmed: password not trimmed, 100-character title and 500-character description limits, rate-limit thresholds (10 failed logins per 15 minutes, 5 registrations per hour per IP), 10-second refresh race window, and amounts rejected (not rounded) beyond 2 decimals. If any of these change, the linked cases (TC-AUTH-INT-04, TC-EXP-BND-05/06, TC-EXP-VAL-03) must be updated. |
| 2 | **Endpoint paths** (for example `/api/categories`, `/api/reports`) are taken from the module specs, which state that final naming is set in API design. Cases must be re-checked against the final API document. |
| 3 | **Error codes** quoted in expected results (`CATEGORY_NAME_EXISTS`, `REPLACEMENT_REQUIRED`, `NO_REPLACEMENT_AVAILABLE`, `INVALID_REPLACEMENT`, `CATEGORY_REQUIRED`, `IDEMPOTENCY_KEY_REUSED`, `VALIDATION_ERROR`, `UNAUTHENTICATED`) come from the specs. |
| 4 | **Cases that need special setup:** controllable server clock (TC-AUTH-BND-05/06, TC-DASH-BND-02/03, TC-INT-INT-08), fault injection (TC-AUTH-NEG-09, TC-CAT-NEG-07, TC-EXP-NEG-06, TC-DASH-NEG-03, TC-RPT-NEG-03), direct database access (TC-EXP-INT-04, TC-AUTH-INT-01/03), a seeded data set of 5,000 expenses (performance cases) and a deployed HTTPS environment (cookie `Secure` flag, TC-AUTH-INT-03). |
| 5 | **Spec observation: request body test for the 409 refresh race.** The `409 REFRESH_IN_PROGRESS` behaviour (grace window of 10 seconds, T-TOK-12/13) is covered by the M1 spec's own scenarios. It is not repeated here because it requires two tabs or concurrent calls with exact timing; add it to the automated suite rather than manual regression. |
| 6 | **Spec observation: "category deleted while editing".** M3 EC-12 and M5 EC-10 define different recovery behaviours (field error vs. filter reset). Both are covered separately (TC-RPT-INT-02; add a UI case for the edit form when screens are available). |
| 7 | **Spec observation: very long report ranges.** A 1900 to 2100 range yields 2,412 trend rows; the specs accept this but do not set a UI limit. TC-RPT-BND-04 therefore checks usability qualitatively; add a numeric acceptance threshold when design decides one. |
| 8 | **Out of scope in v1** and therefore not tested (should be absent): admin role, profile edit, password reset, email verification, income, budgets, export, recurring expenses, multiple currencies. TC-AUTH-AUT-06 verifies the absence of account-management endpoints. |
