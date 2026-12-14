# Module Specification: M3 Expense Management

| Field | Value |
|---|---|
| Version | 1.0 (Draft for review) |
| Date | 2026-12-14 |
| Module | M3 Expense Management |
| Sources | docs/requirements.md (SRS v1.10), docs/module-breakdown.md, docs/specifications/authentication.md, docs/specifications/category-management.md |
| Role | Senior Business Analyst |
| Scope of this document | Functional specification only. No code, no database schema. |

**Labels.** **[Confirmed]** stated in the SRS or approved in this project. **[Assumption]** working default, not yet confirmed. **[Recommendation]** BA suggestion. **[Open]** needs a decision (Section 12).
New IDs use the prefix **EXP-** and are proposed additions to the SRS.

---

## 1. Module Overview

### 1.1 Objective
**[Confirmed]** Let users record and maintain their daily expenses accurately (BO-1).

### 1.2 Actors
| Actor | Role |
|---|---|
| Regular User | Adds, lists, views, updates and deletes their own expenses. |
| M2 Category Management | Source of categories; calls M3 to count and reassign expenses when a category is deleted. |
| M4 Dashboard, M5 Reports | Read expense data (through the shared calculation core C2). |

### 1.3 Scope
| In scope | Out of scope |
|---|---|
| Add, list, view, update, delete expenses; field validation; category ownership check; paginated list; delete confirmation; counting and reassignment for M2; Expenses screens | Recurring expenses, income, multiple currencies, bank integration, automatic imports, attachments or receipts, split or shared expenses, export (SRS Section 1). List search and extra filters (Q-10). Recovery of deleted expenses (Q-18 deferred). Bulk edit or bulk delete |

### 1.4 Dependencies
| Depends on | Why |
|---|---|
| M1 | Authenticated user identity |
| M2 | Category ownership check; "does the user have any category" |
| C1 | Exact decimal money type, database constraints, timezone, error format |
| C3 | Expense list, add and edit forms, delete confirmation |

---

## 2. Decisions Applied (Confirmed)

| Decision | Source |
|---|---|
| Fields: Expense Title, Amount (INR), Category, Expense Date mandatory; Description optional | FR-04, FR-04.2, BR-07 |
| Add, view list, view details, update, delete own expenses | FR-04.1 |
| Amount greater than zero, at most 2 decimal places, maximum 9,999,999.99 | FR-04.3, BR-07, Q-08 |
| Category must exist and belong to the same user | FR-04.4, BR-08, AC-12 |
| Users see and manage only their own expenses | FR-04.5, BR-04, AC-13 |
| Future-dated expenses allowed; no lower limit on past dates; only a valid date required; counted in the month of their date | FR-04.6, Q-09 |
| List: newest first (by expense date), 20 per page, no search | FR-04.7, Q-10 |
| Delete requires user confirmation, takes effect immediately in all totals, is permanent | FR-04.8, A-4 |
| A user with no categories cannot add an expense; told to create a category first | FR-03.9, AC-33 |
| Currency is INR; totals are exact decimal sums shown with 2 decimals | BR-12, BR-14 |
| Dates are calendar dates (no time); IST is the authoritative timezone | A-3, Q-14 |

---

## 3. Functional Requirements

| ID | Requirement | Traces to |
|---|---|---|
| EXP-FR-01 | A user can add an expense with title, amount, category and expense date (mandatory) and an optional description. | FR-04.1, FR-04.2 |
| EXP-FR-02 | A user can list their own expenses, newest first by expense date, then newest created first, with 20 per page. | FR-04.1, FR-04.7, Q-10 |
| EXP-FR-03 | A user can view the details of one of their own expenses. | FR-04.1 |
| EXP-FR-04 | A user can update their own expense. Update uses the same validation as add. | FR-04.1, UC-07 |
| EXP-FR-05 | A user can delete their own expense after confirming in the interface. Deletion is permanent and immediate. | FR-04.8, UC-08 |
| EXP-FR-06 | Title, amount, category and expense date are mandatory on add and update; description is optional. | FR-04.2, BR-07 |
| EXP-FR-07 | Amount must be greater than 0, have at most 2 decimal places, and not exceed 9,999,999.99. | FR-04.3, Q-08 |
| EXP-FR-08 | The category must exist and belong to the logged-in user, on add and on update. | FR-04.4, BR-08, AC-12 |
| EXP-FR-09 | A user can never view, change or delete another user's expense. The response reveals nothing about its existence. | FR-04.5, AC-13 |
| EXP-FR-10 | Expense date is a valid calendar date. Future dates are allowed. | FR-04.6, Q-09 |
| EXP-FR-11 | If the user has no category, adding an expense is blocked with the message "Create a category first", and nothing is saved. | FR-03.9, AC-33 |
| EXP-FR-12 | Totals shown elsewhere (M4, M5) reflect an add, update or delete on the next read, with no stale values. | FR-04.8, BR-10, AC-17 |
| EXP-FR-13 | The server sets the owner, id, created time and updated time. Any such value in a request is ignored. | NFR-01 |
| EXP-FR-14 | Amounts are held and returned as exact decimals, never as floating-point values. They are displayed as INR with 2 decimals. | BR-12, BR-14, NFR-06 |
| EXP-FR-15 | M3 provides M2 with (a) the number of a user's expenses in a category, and (b) the transactional reassignment of all of a user's expenses from one category to another. | FR-03.6 |
| EXP-FR-16 | A failed add, update or delete leaves the data unchanged and tells the user why. | NFR-03 |
| EXP-FR-17 | The Expenses screens shall provide: a list with pagination and an Add action; an Add/Edit form with inline errors; a details view; a delete confirmation dialog; an empty state when the user has no expenses. | UC-05 to UC-08, AC-22 |
| EXP-FR-18 | The Add form shall default the date to today in IST and preselect no category unless the user has exactly one. | **[Recommendation]** |
| EXP-FR-19 | The server shall accept an optional idempotency key on add so a retried request after a timeout does not create a second expense. | **[Confirmed]**, see Section 12 |

---

## 4. User Workflows

### 4.1 Add an expense (UC-05)
1. User opens Add Expense. If the user has no category, a message asks them to create one first and links to Categories.
2. User enters title, amount, category, date, optional description.
3. Server validates everything (Section 6). On failure it returns field-level errors and saves nothing.
4. On success the expense is saved, a confirmation is shown, and it appears in the list.

### 4.2 View list and details (UC-06)
1. List shows 20 expenses per page, newest first, with title, amount, category name and date, plus page controls.
2. User selects an item to see its details including the description.
3. No expenses: an empty state with an Add action. Another user's id: "not found".

### 4.3 Update (UC-07)
1. User opens an expense, changes fields, saves.
2. Same validation as add. On success the list and all totals reflect the change.
3. If the expense was deleted meanwhile: an error "This expense no longer exists" and the list refreshes.
4. If the chosen category was deleted meanwhile: field error "Select a valid category"; the form reloads the category list.

### 4.4 Delete (UC-08)
1. User chooses Delete. A confirmation states that deletion is permanent.
2. Cancel: no change. Confirm: the expense is removed and totals update.

### 4.5 Category deletion effect
When M2 deletes a category with a replacement, all affected expenses switch to the replacement atomically (CAT-FR-12). Their other fields are unchanged.

---

## 5. Business Rules

| ID | Rule | Source |
|---|---|---|
| BR-04 | Every expense belongs to exactly one user; users access only their own. | SRS |
| BR-07 | An expense requires title, amount > 0, category, date; description optional. | SRS |
| BR-08 | An expense's category must be valid and owned by the same user. | SRS |
| BR-09 | An expense belongs to the calendar month of its expense date. | SRS |
| BR-12 | Currency is INR. | SRS |
| BR-14 | Totals are exact decimal sums, displayed in INR with 2 decimals. | SRS |
| EXP-BR-01 | Amount precision: 0.01 is the smallest allowed value; more than 2 decimals is rejected, not rounded. | FR-04.3; reject-not-round **[Assumption]** |
| EXP-BR-02 | Amount maximum is 9,999,999.99 per expense. Totals across many expenses may exceed this and must still be shown correctly. | Q-08 |
| EXP-BR-03 | Title is trimmed and must be 1 to 100 characters. Description is trimmed, up to 500 characters; an empty description is stored as no description. | Q-17 deferred; limits **[Assumption]** |
| EXP-BR-04 | Expense date is accepted from 1900-01-01 to 2100-12-31. Within that range any valid date is allowed, past or future. | Q-09; practical bounds **[Confirmed]**, see Section 12 |
| EXP-BR-05 | Duplicate expenses (same title, amount, date, category) are allowed; two real purchases can look identical. | **[Assumption]** |
| EXP-BR-06 | Update replaces the full set of editable fields (title, amount, category, date, description). | **[Recommendation]** |
| EXP-BR-07 | Concurrent edits of one expense: the last saved change wins. | **[Assumption]**, single-user data, low risk |
| EXP-BR-08 | Deleting an expense is permanent; there is no recycle bin in v1. | A-4, Q-18 deferred |
| EXP-BR-09 | Ownership and validation failures leave data unchanged. | NFR-06 |
| EXP-BR-10 | Totals are always computed from stored expenses at read time; no stored totals can go out of date. | BR-10; **[Recommendation]** |

---

## 6. Input Validations

All checks are enforced on the server; frontend validation is not sufficient (AC-11). All failing fields are reported together.

| Field | Rule | Message (suggested) |
|---|---|---|
| title | Required. Trimmed. 1 to 100 characters. No control characters. | "Title is required." / "Title must be at most 100 characters." |
| amount | Required. A decimal number as digits with an optional single decimal point; no sign, no thousands separators, no currency symbol, no exponent form. Greater than 0. At most 2 decimal places. Not above 9,999,999.99. Accepted as a JSON string or a JSON number. | "Amount is required." / "Enter a valid amount." / "Amount must be greater than 0." / "Amount can have at most 2 decimal places." / "Amount cannot exceed 9,999,999.99." |
| categoryId | Required. Must identify a category owned by the user. Missing and foreign give the same message. | "Select a category." / "Select a valid category." |
| expenseDate | Required. Format YYYY-MM-DD. Must be a real calendar date (leap years respected). Between 1900-01-01 and 2100-12-31. | "Date is required." / "Enter a valid date (YYYY-MM-DD)." |
| description | Optional. Trimmed. Up to 500 characters. No control characters other than line breaks. | "Description must be at most 500 characters." |
| expense id (path) | Must identify an expense owned by the user. Any other value, including a malformed id, is "not found". | "Expense not found." |
| page (list) | Whole number, 1 or greater. Default 1. | "Page must be a whole number of 1 or more." |
| Request body | Valid JSON of expected shape; unknown fields ignored; wrong types rejected. | "The request could not be understood." |

**Amount examples (Assumption: accepted/rejected):** "0.01", "100", "100.5", "9999999.99" accepted. "0", "0.00", "-5", "0.001", "100.555", "1e3", "1,000", "₹100", "abc", "", "10000000.00" rejected.

---

## 7. API Requirements

**[Recommendation]** Paths and shapes are a functional contract; naming is finalised in API design. All endpoints require authentication; identity comes only from the token (AUTH-FR-29, AUTH-FR-30). Errors use the shared format `{ error: { code, message, fields? } }`.

| # | Endpoint | Purpose | Success |
|---|---|---|---|
| 1 | GET /api/expenses?page={n} | List own expenses, 20 per page | 200 |
| 2 | GET /api/expenses/{id} | Details | 200 |
| 3 | POST /api/expenses | Add | 201 |
| 4 | PUT /api/expenses/{id} | Update (full replacement of editable fields) | 200 |
| 5 | DELETE /api/expenses/{id} | Delete | 204 |

- Page size is fixed at 20 and is not chosen by the client **[Assumption]**.
- POST accepts an optional `Idempotency-Key` header **[Recommendation]**. A repeat with the same key and the same body returns the original result (201 with the same expense) and creates nothing new. The same key with a different body returns 422 `IDEMPOTENCY_KEY_REUSED`. Keys expire after 24 hours.
- **Internal operations (not public endpoints):** count expenses by category; reassign expenses between categories inside the caller's transaction (used by M2).

### Response conventions **[Recommendation]**
- Amounts are returned as strings with two decimals, for example "1250.00", to avoid floating-point rounding.
- Dates are `YYYY-MM-DD`. Timestamps are ISO 8601 with time zone.
- Responses that contain personal data are not cacheable.

---

## 8. Expected Responses

**Expense object**
```
{ "id": "<id>", "title": "Lunch", "amount": "250.00",
  "categoryId": "<id>", "categoryName": "Food",
  "expenseDate": "2026-12-14", "description": "With team",
  "createdAt": "2026-12-14T08:30:00+05:30", "updatedAt": "2026-12-14T08:30:00+05:30" }
```

**List (200)**
```
{ "items": [ <expense>, ... up to 20 ],
  "page": 1, "pageSize": 20, "totalItems": 47, "totalPages": 3 }
```
No expenses: `items` is empty, `totalItems` 0, `totalPages` 0, status 200. A page beyond the last returns 200 with empty `items`.

| Situation | Status | Code | Message |
|---|---|---|---|
| Add succeeded | 201 | | Expense object |
| Update succeeded | 200 | | Expense object |
| Delete succeeded | 204 | | No body |
| Validation failure | 400 | VALIDATION_ERROR | Field messages (Section 6) |
| User has no categories (add) | 409 | CATEGORY_REQUIRED | "Create a category first." |
| Expense not found or not owned | 404 | NOT_FOUND | "Expense not found." |
| Invalid or foreign category | 400 | VALIDATION_ERROR | Field message on categoryId |
| Idempotency key reused with different body | 422 | IDEMPOTENCY_KEY_REUSED | "This request key was already used." |
| Not authenticated | 401 | UNAUTHENTICATED | "Please log in to continue." |
| Unexpected failure (nothing saved) | 500 | INTERNAL_ERROR | "Something went wrong. Please try again." |

---

## 9. Error Scenarios and Edge Cases

### 9.1 Error scenarios
| # | Scenario | Result | Data change |
|---|---|---|---|
| E-01 | Each mandatory field missing (title, amount, category, date) | 400, that field named | None |
| E-02 | Amount 0, negative, non-numeric, more than 2 decimals, above maximum | 400 | None |
| E-03 | Invalid date (2026-02-30, 2027-02-29, "yesterday", wrong format) | 400 | None |
| E-04 | Category of another user used on add or update (AC-12) | 400 "Select a valid category." | None |
| E-05 | Nonexistent category id | 400, same as E-04 | None |
| E-06 | User with zero categories adds an expense | 409 CATEGORY_REQUIRED | None |
| E-07 | View, update or delete another user's expense (AC-13) | 404 | None |
| E-08 | Update or delete an expense already deleted | 404 | None |
| E-09 | Title over 100 or description over 500 characters | 400 | None |
| E-10 | Invalid page value (0, -1, "abc") | 400 | None |
| E-11 | Unauthenticated | 401 | None |
| E-12 | Server error during save | 500; nothing saved | None |

### 9.2 Edge cases
| # | Edge case | Expected behaviour |
|---|---|---|
| EC-01 | Amount 0.01 and 9,999,999.99 | Accepted. 0.009 and 10,000,000.00 rejected. |
| EC-02 | Amount entered as "100" | Stored and shown as 100.00. |
| EC-03 | Amount with leading zeros ("007.50") | **[Assumption]** accepted as 7.50. |
| EC-04 | Expense dated 29 February in a leap year (2028-02-29) | Accepted; 2027-02-29 rejected. |
| EC-05 | Expense dated on the last day of a month or the first day of the next | Counted in its own month (BR-09, AC-16). |
| EC-06 | Future-dated expense (for example next month) | Accepted (Q-09). It appears in the list and counts in its own month. M4 and M5 treat it by their rules. |
| EC-07 | Very old date (1900-01-01) | Accepted; before it rejected. |
| EC-08 | Expense dated in year 20266 (typing slip) | Rejected as outside the supported range. |
| EC-09 | Form submitted twice quickly (double click) | The client disables the button. Without an idempotency key two identical expenses could be created (EXP-BR-05); with a key only one is. |
| EC-10 | Retry after timeout though the first add succeeded | With the idempotency key, no duplicate. Without it, a duplicate is possible and the user can delete it. |
| EC-11 | Update to the same values | Succeeds; updated time changes **[Assumption]**. |
| EC-12 | Category deleted while the edit form is open | Save returns "Select a valid category"; the form refreshes categories. |
| EC-13 | Category deleted (with reassignment) and the list was already open | The next load shows the replacement's name. |
| EC-14 | Two tabs edit the same expense | Last save wins (EXP-BR-07). |
| EC-15 | Delete confirmed in two tabs | First 204, second 404; the client treats it as already deleted. |
| EC-16 | Many expenses on one day | All shown; ordered by creation time, newest first, then by id for a stable order. |
| EC-17 | Exactly 20, 21, 40, 41 expenses | Pages: 1; 2 (1 item on page 2); 2; 3. |
| EC-18 | Deleting the only expense on the last page | The next list load shows the previous page; the client handles page > totalPages by returning to the last valid page. |
| EC-19 | Title or description with `<script>` or other markup | Stored as data and always displayed escaped. |
| EC-20 | Title with emoji or non-English text | Accepted. |
| EC-21 | Sum of many maximum-value expenses | Exceeds 9,999,999.99 in total; totals remain exact and correctly formatted (EXP-BR-02). |
| EC-22 | Body includes userId or createdAt | Ignored (EXP-FR-13). |
| EC-23 | Connection lost during save | The user is told the result is unknown and is asked to check the list before retrying. With an idempotency key the retry is safe. |
| EC-24 | Session expires while the form is open | Silent refresh and one repeat of the request (AUTH EC-12); typed data is kept. |
| EC-25 | Amount with Indian grouping typed ("1,00,000") | Rejected; the form can hint at the accepted format. |

### 9.3 Failure and recovery
- A failed operation never leaves a partial change.
- The user is always told the reason in plain language.
- After an unknown outcome, the user reviews the list; delete removes any accidental duplicate.

---

## 10. Non-functional Expectations

| Area | Expectation | Source |
|---|---|---|
| Security | Ownership checked on every query; no existence leak; server-side validation | NFR-01, R-2 |
| Data integrity | Database enforces amount > 0, required fields, valid category and owner match | NFR-06, AC-23 |
| Performance | List, add, update and delete respond within the 3-second target with up to 5,000 expenses per user, using indexes on (user, expense date) and (user, category) | NFR-02, AC-24 |
| Usability | Inline errors, confirmation on delete, empty states | NFR-03 |
| Display | ₹ with 2 decimals; Indian digit grouping (for example ₹1,23,456.78) is a **[Recommendation]** for presentation | BR-14, Q-08 |
| Responsive and accessible | Forms and lists usable from 360 px; labelled inputs; keyboard operable | NFR-04 |

---

## 11. Acceptance Criteria

### 11.1 From the SRS
| ID | Summary |
|---|---|
| AC-10 | Adding with all mandatory fields succeeds, appears in list and details; description optional. |
| AC-11 | Missing field, amount 0, negative, non-numeric, or invalid date rejected with field-level messages, also when the frontend is bypassed. |
| AC-12 | Another user's category id on create or update is rejected. |
| AC-13 | User A cannot read, edit or delete user B's expense; nothing is revealed. |
| AC-14 | Updating and deleting work and totals change accordingly. |
| AC-16 | Month-boundary expenses count in their own month. |
| AC-17 | Add, edit, delete are reflected on the next dashboard load. |
| AC-23 | Database rejects amount <= 0, missing user or category, mismatched owner. |
| AC-24 | With 5,000 expenses, pages load within 3 seconds. |
| AC-33 | Zero categories: adding is blocked with a message. |

### 11.2 Proposed additions (Given / When / Then)
| ID | Criteria |
|---|---|
| EXP-AC-01 | **Amount boundaries.** 0.01 and 9999999.99 are accepted; 0, 0.009, 0.001, 100.555 and 10000000.00 are rejected with field messages; nothing is saved for rejected input. |
| EXP-AC-02 | **Exact money.** Given ten expenses of 0.10, then their total is exactly 1.00. |
| EXP-AC-03 | **Date validation.** 2028-02-29 accepted; 2027-02-29, 2026-13-01, "2026-1-5" and 1899-12-31 rejected. |
| EXP-AC-04 | **Future date.** Given an expense dated in a later month, then it is saved, appears in the list, and counts in that later month. |
| EXP-AC-05 | **List order and paging.** Given 45 expenses, then page 1 has 20, page 2 has 20, page 3 has 5; order is expense date descending, then created time descending; pages never repeat or skip an item. |
| EXP-AC-06 | **Empty list.** A user with no expenses gets 200 with empty items and the interface shows an empty state. |
| EXP-AC-07 | **Category label on rename.** After M2 renames a category, the expense list shows the new name. |
| EXP-AC-08 | **Reassignment.** After M2 deletes a category with N expenses, those N expenses show the replacement category and their other fields are unchanged. |
| EXP-AC-09 | **Update validation.** Update rejects every invalid value that add rejects, including a foreign category. |
| EXP-AC-10 | **Delete.** After delete, the expense is gone from list and details (404), and totals no longer include it. |
| EXP-AC-11 | **Delete confirmation.** Cancel in the dialog keeps the expense; confirm removes it. |
| EXP-AC-12 | **Identity.** Request bodies containing userId, id or timestamps do not change ownership or values. |
| EXP-AC-13 | **Idempotent add.** Two identical adds with the same idempotency key produce one expense and the same response. |
| EXP-AC-14 | **No existence leak.** Responses for another user's expense and a nonexistent expense are identical. |
| EXP-AC-15 | **Failure atomicity.** A forced failure during add, update or delete leaves the data unchanged. |
| EXP-AC-16 | **Display.** Amounts are shown as INR with 2 decimals everywhere. |
| EXP-AC-17 | **Responsive.** List, form and dialogs are usable at 360 px without horizontal scrolling. |

---

## 12. Assumptions, Recommendations and Open Items

| # | Item | Label | Impact |
|---|---|---|---|
| 1 | Title at most 100 characters; description at most 500 | Assumption (Q-17 deferred) | Validation, column sizes |
| 2 | Accepted date range 1900-01-01 to 2100-12-31 to catch typing mistakes (slightly narrows Q-09's "no lower limit") | **Confirmed** (recommendation applied) | EXP-BR-04 |
| 3 | Amounts with more than 2 decimals are rejected, never rounded | Assumption | EXP-BR-01 |
| 4 | Amounts accepted as JSON string or number; returned as strings | Recommendation | API contract |
| 5 | Optional idempotency key on add to protect against retries | **Confirmed** (recommendation applied) | EXP-FR-19, EXP-AC-13 |
| 6 | Last write wins on concurrent edits | Assumption | EXP-BR-07 |
| 7 | Page size fixed at 20, not client-controlled | Assumption | API |
| 8 | Duplicate expenses are allowed | Assumption | EXP-BR-05 |
| 9 | Form defaults the date to today in IST | Recommendation | UX |
| 10 | Indian digit grouping for display | Recommendation | UX |

---

## 13. Test Scenarios

Levels: **U** unit, **I** API integration (xUnit and WebApplicationFactory), **E** end-to-end, **S** security, **C** concurrency, **D** database.

### 13.1 Add
| ID | Level | Scenario | Expected |
|---|---|---|---|
| T-EXP-01 | I, E | Valid add, all fields | 201; appears in list and details |
| T-EXP-02 | I | Add without description | 201; description empty |
| T-EXP-03 | I | Each mandatory field missing (4 tests) | 400 naming the field; nothing saved |
| T-EXP-04 | I | Amount values: 0.01, 9999999.99, "100", "007.50" | Accepted |
| T-EXP-05 | I | Amount values: 0, 0.00, -5, 0.001, 100.555, 10000000.00, "abc", "1e3", "1,000", "₹100", "", null | 400 each |
| T-EXP-06 | I | Date values: 2028-02-29, 1900-01-01, 2100-12-31 | Accepted |
| T-EXP-07 | I | Date values: 2027-02-29, 2026-02-30, 2026-13-01, "2026-1-5", "14/12/2026", 1899-12-31, 2101-01-01, "" | 400 each |
| T-EXP-08 | I | Future-dated expense | 201 |
| T-EXP-09 | I | Title lengths 1, 100, 101; spaces only | 201, 201, 400, 400 |
| T-EXP-10 | I | Description length 500, 501 | 201, 400 |
| T-EXP-11 | I | Foreign category id (AC-12) | 400 "Select a valid category."; nothing saved |
| T-EXP-12 | I | Nonexistent category id | 400, same body as T-EXP-11 |
| T-EXP-13 | I | User with zero categories adds (AC-33) | 409 CATEGORY_REQUIRED; nothing saved |
| T-EXP-14 | I | Body with userId, id, createdAt | Ignored; owner is the token user |
| T-EXP-15 | I | Multiple invalid fields at once | 400 listing all of them |
| T-EXP-16 | I, S | Title with `<script>` and SQL text | Stored as data; no side effects |
| T-EXP-17 | I | Malformed JSON; amount as boolean | 400 |
| T-EXP-18 | I | Add with idempotency key twice | One expense; same response |
| T-EXP-19 | I | Same key, different body | 422 |
| T-EXP-20 | I | Two identical adds without key | Two expenses (EXP-BR-05) |
| T-EXP-21 | I | Ten expenses of 0.10 | Total exactly 1.00 (EXP-AC-02) |

### 13.2 List and details
| ID | Level | Scenario | Expected |
|---|---|---|---|
| T-EXP-30 | I | 0 expenses | 200, empty; empty state in UI |
| T-EXP-31 | I | 20, 21, 40, 41 expenses | Pages as in EC-17 |
| T-EXP-32 | I | Order with equal dates | Created descending, then id; stable |
| T-EXP-33 | I | Page 0, -1, "abc", 9999 | 400, 400, 400, 200 empty |
| T-EXP-34 | I | List contains only own expenses | Other users' absent |
| T-EXP-35 | I | Details own / foreign / nonexistent / malformed id | 200 / 404 / 404 / 404; last three identical |
| T-EXP-36 | I | Category rename in M2 | New name shown (EXP-AC-07) |
| T-EXP-37 | I | 5,000 expenses | List responds within 3 seconds (AC-24) |

### 13.3 Update and delete
| ID | Level | Scenario | Expected |
|---|---|---|---|
| T-EXP-40 | I | Valid update | 200; list and totals change (AC-14) |
| T-EXP-41 | I | Update with each invalid value from 13.1 | Same rejections; unchanged |
| T-EXP-42 | I | Update using a foreign category | 400; unchanged |
| T-EXP-43 | S | Update or delete another user's expense (AC-13) | 404; unchanged |
| T-EXP-44 | I | Update or delete after deletion | 404 |
| T-EXP-45 | I | Delete own expense | 204; details 404; totals exclude it |
| T-EXP-46 | E | Delete dialog cancel and confirm | Cancel keeps; confirm removes |
| T-EXP-47 | C | Two simultaneous updates | Both complete; final state equals one of them; no corruption |
| T-EXP-48 | C | Update while its category is deleted (with reassignment) | Either saved into the replacement path or rejected as invalid category; never an orphan |
| T-EXP-49 | I | Failure injected during update and delete | 500; data unchanged |
| T-EXP-50 | I | Last expense on the last page deleted | Next list load returns a valid page |

### 13.4 Interface with M2, database, display
| ID | Level | Scenario | Expected |
|---|---|---|---|
| T-EXP-60 | I | Count by category | Returns correct count per category and user |
| T-EXP-61 | I | Reassign N expenses | All moved; other fields unchanged; total unchanged |
| T-EXP-62 | D | Insert amount <= 0, missing category, foreign category directly (AC-23) | Rejected by constraints |
| T-EXP-63 | D | Amount stored as exact decimal | No rounding differences |
| T-EXP-64 | E | Add form defaults | Date is today (IST); category preselected only when one exists |
| T-EXP-65 | E | Inline errors per field | Displayed beside fields |
| T-EXP-66 | E | Amounts display | INR, 2 decimals, Indian grouping if adopted |
| T-EXP-67 | E | 360 px, tablet, desktop | No horizontal scroll (AC-22) |
| T-EXP-68 | E | Session expiry during form fill | Data kept; request repeated after silent refresh |
| T-EXP-69 | I | Date boundary, IST | Expense dated 2026-12-31 counts in December, 2027-01-01 in January (AC-16) |

---

## 14. Traceability and Impact

| SRS item | Covered by |
|---|---|
| FR-04.1 | EXP-FR-01 to 05; T-EXP-01, 35, 40, 45 |
| FR-04.2, BR-07 | EXP-FR-06; T-EXP-03 |
| FR-04.3, Q-08 | EXP-FR-07; EXP-BR-01, 02; T-EXP-04, 05 |
| FR-04.4, BR-08, AC-12 | EXP-FR-08; T-EXP-11, 12, 42 |
| FR-04.5, BR-04, AC-13 | EXP-FR-09; T-EXP-34, 35, 43 |
| FR-04.6, Q-09 | EXP-FR-10; EXP-BR-04; T-EXP-06, 07, 08 |
| FR-04.7, Q-10 | EXP-FR-02; T-EXP-31, 32 |
| FR-04.8, A-4 | EXP-FR-05; EXP-BR-08; T-EXP-45, 46 |
| FR-03.9, AC-33 | EXP-FR-11; T-EXP-13 |
| BR-09, AC-16 | EC-05; T-EXP-69 |
| BR-12, BR-14, NFR-06 | EXP-FR-14; T-EXP-21, 63 |
| UC-05 to UC-08 | Section 4 |

**Impact on other documents.** M2 relies on Section 7 internal operations. M4, M5 and C2 read expense data and must use the same month rules (EC-05, EC-06) and amount strings. The data model needs an owner-match rule between expense and category, indexes on (user, expense date) and (user, category), and, if EXP-FR-19 is accepted, a short-lived record of idempotency keys. Section 12 items 2 and 5 are confirmed.
