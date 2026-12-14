# Module Specification: M2 Category Management

| Field | Value |
|---|---|
| Version | 1.0 (Draft for review) |
| Date | 2026-12-14 |
| Module | M2 Category Management |
| Sources | docs/requirements.md (SRS v1.10), docs/module-breakdown.md, docs/specifications/authentication.md |
| Role | Senior Business Analyst |
| Scope of this document | Functional specification only. No code, no database schema. |

**Labels.** **[Confirmed]** stated in the SRS or approved in this project. **[Assumption]** working default, not yet confirmed. **[Recommendation]** BA suggestion. **[Open]** needs a decision (Section 12).
New IDs use the prefix **CAT-** and are proposed additions to the SRS.

---

## 1. Module Overview

### 1.1 Objective
**[Confirmed]** Let each user organize their expenses into their own set of categories (BO-2).

### 1.2 Actors
| Actor | Role |
|---|---|
| Regular User | Creates, lists, views, renames and deletes their own categories. |
| M1 Authentication | Calls M2 once at registration to create the seven default categories. |
| M3 Expense Management | Reads categories to validate ownership; provides the expense count and reassignment used by category deletion. |

### 1.3 Scope
| In scope | Out of scope |
|---|---|
| Default categories per user, create, list, view, rename, delete, delete-with-reassignment, deletion blocking, zero-category state, Categories screen | Protected or system categories (FR-03.8). Shared categories across users. Colors, icons, ordering by the user, nesting, budgets (budget planning is out of scope, SRS Section 1). Undoing a deletion. Category import or export |

### 1.4 Dependencies
| Depends on | Why |
|---|---|
| M1 | Authenticated user identity on every request; registration calls M2 to create defaults |
| M3 | Counting a category's expenses and reassigning them to another category during deletion |
| C1 | Transactions, uniqueness constraint, error format |
| C3 | Categories screen, confirmation dialogs |

M2 and M3 form one consistency boundary (module-breakdown finding 1): the delete-with-reassignment operation must be a single atomic transaction.

---

## 2. Decisions Applied (Confirmed)

| Decision | Source |
|---|---|
| Seven default categories: Food, Travel, Shopping, Bills, Entertainment, Healthcare, Other, created as per-user copies at registration | FR-03.1, FR-01.7, Q-06 |
| Create, view, update, delete own categories; name mandatory | FR-03.2, FR-03.3 |
| Names unique per user on create and rename; case-insensitive, trimmed, at most 50 characters | FR-03.4, BR-05, Q-07 |
| A category of another user is not accessible | FR-03.5, BR-04 |
| Deleting a category with expenses: user picks another own category, expenses are reassigned and the category deleted in one atomic operation; blocked if no other category exists; expenses are never deleted; empty category deletes directly | FR-03.6, BR-06, Q-05 |
| No expense may reference a missing or foreign category | FR-03.7 |
| Any category may be deleted (including "Other" and the last one) provided it has no expenses or they are reassigned | FR-03.8 |
| A user with no categories can still use the app; adding an expense is blocked with a message | FR-03.9 |
| Renaming changes the label on all its expenses | BR-13 |

---

## 3. Functional Requirements

| ID | Requirement | Traces to |
|---|---|---|
| CAT-FR-01 | At registration the system shall create exactly seven categories for the new user, named Food, Travel, Shopping, Bills, Entertainment, Healthcare, Other. This is an internal operation called by M1 inside the registration transaction; it is not available as a public API. | FR-03.1, FR-01.7 |
| CAT-FR-02 | After creation, default categories have no special status. They can be renamed and deleted like any other. | FR-03.1, FR-03.8 |
| CAT-FR-03 | A user can list their own categories. Each entry shows id, name, number of expenses, and created and updated times. | FR-03.2; expense count is a **[Recommendation]** |
| CAT-FR-04 | The list is ordered alphabetically by name, ignoring case, and is not paginated. | **[Recommendation]** / **[Assumption]** |
| CAT-FR-05 | A user can view one of their own categories. | FR-03.2 |
| CAT-FR-06 | A user can create a category by giving a name. The name is mandatory. | FR-03.2, FR-03.3 |
| CAT-FR-07 | A user can rename a category. The new name follows the same rules as creation. | FR-03.2 |
| CAT-FR-08 | Within one user, no two categories may have the same name after trimming and ignoring case. The same name may exist for different users. | FR-03.4, AC-08 |
| CAT-FR-09 | Renaming a category to a name that differs only in letter case or surrounding spaces from its own current name is allowed (for example "food" to "Food"). Submitting an unchanged name succeeds without error. | **[Assumption]** |
| CAT-FR-10 | A user can never view, rename or delete a category that belongs to another user. The response reveals nothing about whether it exists. | FR-03.5, AC-13 |
| CAT-FR-11 | Deleting a category with no expenses deletes it directly. | FR-03.6 |
| CAT-FR-12 | Deleting a category with at least one expense requires the user to choose a replacement category of their own. The system then moves all its expenses to the replacement and deletes the category as one atomic operation. Total spend is unchanged. | FR-03.6, BR-06, AC-09 |
| CAT-FR-13 | If the category has expenses and the user has no other category, deletion is blocked with a message. Nothing changes. | FR-03.6, AC-09a |
| CAT-FR-14 | The replacement must exist, belong to the same user, and differ from the category being deleted. Otherwise deletion is rejected and nothing changes. | AC-09 |
| CAT-FR-15 | A category deletion never deletes any expense. | FR-03.6 |
| CAT-FR-16 | "Other" and the user's last remaining category may be deleted under the same rules. | FR-03.8, AC-09a |
| CAT-FR-17 | If the replacement is not needed (category has no expenses), a supplied replacement is ignored. | **[Assumption]** |
| CAT-FR-18 | If the atomic operation fails at any step, no expense is moved and the category is not deleted. | AC-09 |
| CAT-FR-19 | While a deletion is in progress, an expense being created or updated into the same category shall either complete before the deletion (and then be reassigned) or be rejected as an invalid category. No expense may ever reference a missing category. | FR-03.7; **[Recommendation]** |
| CAT-FR-20 | When a user has zero categories, the Categories screen shows an empty state inviting them to create one, and the system provides the signal M3 needs to block adding expenses. | FR-03.9, AC-33 |
| CAT-FR-21 | Renaming a category changes the name shown on all its expenses, because expenses refer to the category, not a copy of its name. | BR-13 |
| CAT-FR-22 | The Categories screen shall show, for each category, its name and expense count with Rename and Delete actions, and an Add form. The Delete dialog shall show how many expenses will move and offer a replacement selector that excludes the category itself. If no replacement exists and the category has expenses, the dialog explains that deletion is blocked. | UC-04; **[Recommendation]** |
| CAT-FR-23 | The server sets ids and timestamps. Any user id, id or timestamp in the request body is ignored. | NFR-01 |

---

## 4. User Workflows

### 4.1 Defaults at registration
Registration (M1) calls the default-category operation inside its transaction. If it fails, the user is not created (AUTH-FR-07). Result: seven categories owned by the new user.

### 4.2 View categories (UC-04)
User opens Categories. The list shows each name with its expense count. An empty list shows an empty state with an Add action.

### 4.3 Create
1. User enters a name and submits.
2. Server trims the name, validates length and uniqueness.
3. On success the category appears in the list. On failure a field error is shown (empty, too long, duplicate).

### 4.4 Rename
1. User chooses Rename on a category and enters a new name.
2. Same validation as create. The category itself is excluded from the duplicate check.
3. On success all of its expenses show the new name.

### 4.5 Delete a category with no expenses
1. User chooses Delete. The dialog asks for confirmation.
2. On confirm the category is deleted.

### 4.6 Delete a category with expenses
1. User chooses Delete. The dialog says "N expenses will be moved to another category" and shows a selector of the user's other categories.
2. User selects a replacement and confirms.
3. Server verifies the replacement, then in one transaction moves all expenses and deletes the category.
4. Result message: "Category deleted. N expenses moved to <replacement>."

### 4.7 Deletion blocked
The category has expenses and no other category exists. The dialog says deletion is not possible until another category is created, and offers Create category. No change is made.

### 4.8 Zero categories
After deleting all categories, the app still opens. The Categories screen shows the empty state. Add Expense shows "Create a category first" (M3, FR-03.9).

### 4.9 Access to another user's category
A direct request for another user's category id returns not found. No data is shown.

---

## 5. Business Rules

| ID | Rule | Source |
|---|---|---|
| BR-04 | Every category belongs to exactly one user; users access only their own. | SRS |
| BR-05 | Category name is required and unique per user. | SRS |
| BR-06 | A category with expenses is deleted only after its expenses are reassigned to another category of the same user; blocked when none exists. | SRS |
| BR-13 | Renaming changes the label on all its expenses. | SRS |
| CAT-BR-01 | Name normalisation: remove leading and trailing spaces; compare ignoring letter case. Spaces inside a name are kept as typed. | Q-07; inner-space handling **[Assumption]** |
| CAT-BR-02 | Name length is 1 to 50 characters after trimming. Control characters are not allowed. Letters of any language, digits, punctuation and emoji are allowed. | Q-07; character policy **[Assumption]** |
| CAT-BR-03 | A user may have any number of categories. No maximum is enforced in v1. | **[Confirmed]**, see Section 12 |
| CAT-BR-04 | Reassignment and deletion are one transaction (all or nothing). | FR-03.6, AC-09 |
| CAT-BR-05 | A category's id never changes. Renaming does not change which expenses belong to it. | BR-13 |
| CAT-BR-06 | Expenses are never deleted by M2. | FR-03.6 |
| CAT-BR-07 | A failed or rejected operation leaves categories and expenses exactly as before. | AC-09 |

---

## 6. Input Validations

All checks are enforced on the server; frontend checks are for convenience only (NFR-01). All failing fields are reported together.

| Input | Rule | Message (suggested) |
|---|---|---|
| name (create, rename) | Required. Trimmed. Not empty after trimming. 50 characters or fewer. No control characters. Not equal (ignoring case) to another category name of the same user, other than itself. | "Category name is required." / "Category name must be at most 50 characters." / "You already have a category with this name." |
| category id (path) | Must identify a category owned by the user. Anything else, including an invalid id format, is "not found". | "Category not found." |
| replacementCategoryId (delete) | Required if the category has expenses. Must identify another category owned by the user and differ from the category being deleted. | "Choose a category to move the expenses to." / "Select a valid category." |
| Request body | Valid JSON of the expected shape; unknown fields ignored; wrong types rejected. | "The request could not be understood." |

---

## 7. API Requirements

**[Recommendation]** Paths and shapes are a functional contract; naming is finalised in API design. All endpoints require authentication (access token); a missing or invalid token returns 401 before anything else (AUTH-FR-29). The user identity comes only from the token (AUTH-FR-30). Errors use the shared format `{ error: { code, message, fields? } }`.

| # | Endpoint | Purpose | Success | Notes |
|---|---|---|---|---|
| 1 | GET /api/categories | List own categories | 200 | Alphabetical; includes expenseCount |
| 2 | GET /api/categories/{id} | View one | 200 | 404 if not owned or missing |
| 3 | POST /api/categories | Create | 201 | Body: name |
| 4 | PUT /api/categories/{id} | Rename | 200 | Body: name |
| 5 | DELETE /api/categories/{id}?replacementCategoryId={id} | Delete, with reassignment when needed | 200 | Returns what was moved |

**Internal operations (not public endpoints):**
- M1 to M2: create the seven defaults for a user, inside the caller's transaction.
- M2 to M3: count a user's expenses in a category; reassign all of a user's expenses from one category to another, inside the caller's transaction.
- M3 to M2: confirm a category exists and belongs to a user; tell whether the user has any category.

**Why DELETE takes a query parameter [Recommendation]:** some clients and proxies drop a body on DELETE. A body-based alternative is acceptable if API design prefers it.

---

## 8. Expected Responses

**List (200)**
```
{ "items": [
    { "id": "<id>", "name": "Bills", "expenseCount": 12, "createdAt": "...", "updatedAt": "..." },
    { "id": "<id>", "name": "Food",  "expenseCount": 31, "createdAt": "...", "updatedAt": "..." }
] }
```

**Create (201) and rename (200):** the category object as above.

**Delete (200)**
```
{ "deletedCategoryId": "<id>", "reassignedExpenseCount": 3, "replacementCategoryId": "<id>" }
```
For a category without expenses, `reassignedExpenseCount` is 0 and `replacementCategoryId` is null.

| Situation | Status | Code | Message |
|---|---|---|---|
| Validation failure on name | 400 | VALIDATION_ERROR | Field messages (Section 6) |
| Duplicate name (create or rename) | 409 | CATEGORY_NAME_EXISTS | "You already have a category with this name." |
| Not found or not owned | 404 | NOT_FOUND | "Category not found." |
| Delete: category has expenses, no replacement supplied | 409 | REPLACEMENT_REQUIRED | "Choose a category to move the expenses to." |
| Delete: category has expenses and no other category exists | 409 | NO_REPLACEMENT_AVAILABLE | "This category has expenses. Create another category first, then move them." |
| Delete: replacement missing, foreign, or same as target | 400 | INVALID_REPLACEMENT | "Select a valid category." |
| Not authenticated | 401 | UNAUTHENTICATED | "Please log in to continue." |
| Unexpected failure (nothing changed) | 500 | INTERNAL_ERROR | "Something went wrong. Please try again." |

Replacement that is missing and replacement that belongs to another user return the identical response, so existence of other users' data is not revealed.

---

## 9. Error Scenarios and Edge Cases

### 9.1 Error scenarios
| # | Scenario | Result | Data change |
|---|---|---|---|
| E-01 | Create or rename with empty or spaces-only name | 400 | None |
| E-02 | Name of 51 characters | 400 | None |
| E-03 | Duplicate name, including different case or surrounding spaces ("food " vs "Food") | 409 | None |
| E-04 | Access, rename or delete another user's category | 404 | None |
| E-05 | Delete category with expenses, no replacement | 409 REPLACEMENT_REQUIRED | None |
| E-06 | Delete category with expenses, replacement belongs to another user | 400 | None |
| E-07 | Delete category with expenses, replacement equals itself | 400 | None |
| E-08 | Delete category with expenses and no other category | 409 NO_REPLACEMENT_AVAILABLE | None |
| E-09 | Failure partway through reassignment | 500 | No expense moved; category not deleted |
| E-10 | Unauthenticated request | 401 | None |

### 9.2 Edge cases
| # | Edge case | Expected behaviour |
|---|---|---|
| EC-01 | Two users each create "Food" | Both succeed (AC-08). |
| EC-02 | Rename "food" to "Food" on the same category | Allowed (CAT-FR-09). |
| EC-03 | Rename category A to the name of category B | 409; nothing changes. |
| EC-04 | Two simultaneous creates of the same name by the same user | Exactly one succeeds; the other gets 409. A database uniqueness rule is required, not only a pre-check (NFR-06). |
| EC-05 | Two simultaneous renames producing the same name | Same: one wins, the other 409. |
| EC-06 | Create double-clicked | Second request gets 409; the client disables the button after the first click. |
| EC-07 | Delete retried after a timeout though the first succeeded | Second call returns 404. The client treats it as already deleted and refreshes the list. Expenses were already moved. |
| EC-08 | Delete category A (replacement B) while B is being deleted (replacement A) | The operations are serialised. One completes; the other fails cleanly (invalid replacement or not found). No expense is left referencing a missing category. |
| EC-09 | An expense is added to category A at the moment A is deleted | Either added then moved, or rejected as invalid category (CAT-FR-19). Never orphaned. |
| EC-10 | Dialog opened when A had no expenses, an expense is added elsewhere, then the user confirms with no replacement | 409 REPLACEMENT_REQUIRED; the client refreshes and asks for a replacement. |
| EC-11 | Delete a category with 0 expenses and a replacement supplied | Replacement ignored; category deleted; `reassignedExpenseCount` 0. |
| EC-12 | Delete the last category when it has expenses | Blocked (E-08). |
| EC-13 | Delete the last category when it has no expenses | Allowed. User is now at zero categories (CAT-FR-20). |
| EC-14 | Delete "Other" | Allowed, same rules. |
| EC-15 | Delete a category with a very large number of expenses (for example 5,000) | Still one atomic operation; completes within the 3-second target under demo conditions (NFR-02). |
| EC-16 | Name with emoji or non-English letters | Accepted if within 50 characters. |
| EC-17 | Name containing script text such as `<script>` | Stored as plain text and always displayed escaped. |
| EC-18 | User deleted all default categories and registers nothing new | Defaults are not recreated. Only registration creates them. |
| EC-19 | A user has hundreds of categories | Works; the list is not paginated, so very large sets reduce usability. Accepted (Section 12 item 8). |
| EC-20 | Total spend before and after a reassignment | Identical (AC-09). |

### 9.3 Failure and recovery
- A failed operation never leaves a partial result.
- The user is always told the reason in plain language; nothing fails silently.
- Recovery for every case is to correct the input and retry, or to create a category first.

---

## 10. Non-functional Expectations

| Area | Expectation | Source |
|---|---|---|
| Security | Ownership checked on every operation; no existence leak; server-side validation | NFR-01, R-2 |
| Data integrity | Unique name per user enforced by the database; expense-to-category owner match enforced by the database | NFR-06, G-9, AC-23 |
| Performance | List and delete respond within the 3-second target with up to 5,000 expenses per user | NFR-02 |
| Usability | Inline errors, confirmation for delete, clear explanation when blocked | NFR-03 |
| Responsive and accessible | Usable at 360 px; keyboard operable dialogs | NFR-04 |

---

## 11. Acceptance Criteria

### 11.1 From the SRS
| ID | Summary |
|---|---|
| AC-07 | User can create, list, rename, delete categories; a new user has the seven defaults. |
| AC-08 | Duplicate create or rename rejected; same name allowed for another user. |
| AC-09 | Category with 3 expenses and another available: all 3 move, category gone, total unchanged; missing or foreign replacement changes nothing; midway failure keeps nothing. |
| AC-09a | Only category with expenses cannot be deleted; empty last category can be; "Other" deletable. |
| AC-09b | Two users each get their own seven; changing one does not affect the other. |
| AC-13 | Access to another user's category is denied and reveals nothing. |
| AC-23 | Database rejects an expense whose category is missing or owned by someone else. |
| AC-33 | Zero categories: adding an expense is blocked with a "create a category first" message. |

### 11.2 Proposed additions (Given / When / Then)
| ID | Criteria |
|---|---|
| CAT-AC-01 | **Defaults list.** Given a new registration, then exactly Food, Travel, Shopping, Bills, Entertainment, Healthcare, Other exist for that user and for no one else. |
| CAT-AC-02 | **Normalised uniqueness.** Given "Food" exists, then creating "food", " FOOD " or renaming another category to "fOOd" returns 409. |
| CAT-AC-03 | **Own-name rename.** Given "food", renaming it to "Food" succeeds. |
| CAT-AC-04 | **Length.** A 50-character name is accepted; 51 characters returns 400. |
| CAT-AC-05 | **Concurrent create.** Two simultaneous creates of the same name for one user produce one success and one 409, and one category row. |
| CAT-AC-06 | **Delete result.** Given a category with N expenses, when deleted with a valid replacement, then the response reports N moved, the replacement's expense count rose by N, and total spend is unchanged. |
| CAT-AC-07 | **Atomic failure.** Given a forced failure during reassignment, then expense counts per category and the category list are exactly as before. |
| CAT-AC-08 | **Replacement rules.** Foreign, nonexistent, and self replacement each return 400 with the same message and change nothing. |
| CAT-AC-09 | **Required replacement.** Category with expenses and no replacement returns 409 REPLACEMENT_REQUIRED. |
| CAT-AC-10 | **Blocked.** Category with expenses and no other category returns 409 NO_REPLACEMENT_AVAILABLE. |
| CAT-AC-11 | **No expense loss.** After any delete, the user's total expense count is unchanged. |
| CAT-AC-12 | **Rename visible.** After a rename, the expense list shows the new name on that category's expenses. |
| CAT-AC-13 | **No orphan under concurrency.** Given simultaneous deletion of category A and creation of an expense in A, then afterwards every expense references an existing category of its owner. |
| CAT-AC-14 | **Existence not leaked.** Responses for another user's category and a nonexistent category are identical. |
| CAT-AC-15 | **Zero-category state.** After deleting all empty categories, the list is empty with an empty-state message and the app remains usable. |
| CAT-AC-16 | **Server validation.** With frontend checks bypassed, every rule in Section 6 is still enforced. |
| CAT-AC-17 | **Responsive.** The Categories screen and Delete dialog are usable at 360 px without horizontal scrolling. |

---

## 12. Assumptions, Recommendations and Open Items

| # | Item | Label | Impact |
|---|---|---|---|
| 1 | List ordered alphabetically, ignoring case; not paginated | Recommendation / Assumption | UI and API |
| 2 | Expense count returned with each category | Recommendation | Delete dialog |
| 3 | Inner spaces kept as typed; control characters rejected; all other characters allowed | Assumption | Validation tests |
| 4 | Renaming to a different-case version of the category's own name is allowed | Assumption | CAT-FR-09 |
| 5 | A supplied replacement is ignored when the category has no expenses | Assumption | CAT-FR-17 |
| 6 | Delete uses a query parameter for the replacement | Recommendation | API design |
| 7 | Foreign and missing replacement return the same 400 | Recommendation | CAT-AC-08, CAT-AC-14 |
| 8 | No maximum number of categories per user | **Confirmed** (recommendation applied) | CAT-BR-03 |

---

## 13. Test Scenarios

Levels: **U** unit, **I** API integration (xUnit and WebApplicationFactory), **E** end-to-end, **S** security, **C** concurrency.

### 13.1 Create, list, view
| ID | Level | Scenario | Expected |
|---|---|---|---|
| T-CAT-01 | I | Create "Gym" | 201; appears in list with expenseCount 0 |
| T-CAT-02 | I | Missing, empty, spaces-only name | 400 each |
| T-CAT-03 | I | Name lengths 1, 50, 51 | 201, 201, 400 |
| T-CAT-04 | I | Duplicate variants: "Food", "food", " FOOD ", "FOOD" | 409 each |
| T-CAT-05 | I | Same name for two different users | Both 201 |
| T-CAT-06 | I | Names with emoji, non-Latin letters, `<script>` | 201; stored as data |
| T-CAT-07 | I | Name with control character | 400 |
| T-CAT-08 | I | List ordering | Alphabetical, case-insensitive |
| T-CAT-09 | I | List contains only own categories | Other user's names absent |
| T-CAT-10 | I | View own category / nonexistent id / malformed id | 200 / 404 / 404 |
| T-CAT-11 | I | Body contains userId, id, createdAt | Ignored |
| T-CAT-12 | I | New registration | Exactly the seven defaults (AC-07, AC-09b) |

### 13.2 Rename
| ID | Level | Scenario | Expected |
|---|---|---|---|
| T-CAT-20 | I | Rename to a new valid name | 200; expenses show new name |
| T-CAT-21 | I | Rename "food" to "Food" (own) | 200 |
| T-CAT-22 | I | Rename unchanged | 200 |
| T-CAT-23 | I | Rename to another category's name (any case) | 409 |
| T-CAT-24 | I | Rename invalid name | 400 |
| T-CAT-25 | S | Rename another user's category | 404; their data unchanged |
| T-CAT-26 | C | Two renames to the same new name | One 200, one 409 |

### 13.3 Delete
| ID | Level | Scenario | Expected |
|---|---|---|---|
| T-CAT-30 | I | Delete empty category, no replacement | 200, moved 0; gone |
| T-CAT-31 | I | Delete empty category with replacement supplied | 200, moved 0; replacement unchanged |
| T-CAT-32 | I | Category with 3 expenses, valid replacement (AC-09) | 200, moved 3; replacement count +3; total spend unchanged |
| T-CAT-33 | I | Category with expenses, no replacement | 409 REPLACEMENT_REQUIRED; unchanged |
| T-CAT-34 | I | Replacement of another user | 400; unchanged |
| T-CAT-35 | I | Replacement nonexistent | 400, same body as T-CAT-34 |
| T-CAT-36 | I | Replacement same as target | 400; unchanged |
| T-CAT-37 | I | Only category, has expenses (AC-09a) | 409 NO_REPLACEMENT_AVAILABLE; unchanged |
| T-CAT-38 | I | Only category, empty | 200; user now has zero categories |
| T-CAT-39 | I | Delete "Other" with and without expenses | Same rules as any category |
| T-CAT-40 | I | Failure injected mid-reassignment | 500; counts and categories identical to before |
| T-CAT-41 | I | 5,000 expenses in category | 200 within 3 seconds; all moved |
| T-CAT-42 | I | Delete twice | 200 then 404 |
| T-CAT-43 | S | Delete another user's category | 404; unchanged |
| T-CAT-44 | C | Delete A (replacement B) and delete B (replacement A) simultaneously | One success, one clean failure; no orphan expenses |
| T-CAT-45 | C | Delete A while creating an expense in A | Expense either moved or rejected; no orphan (CAT-AC-13) |
| T-CAT-46 | C | Two simultaneous creates of the same name | One 201, one 409; one row |
| T-CAT-47 | I | Database check | Expense with foreign or missing category cannot be inserted (AC-23) |

### 13.4 Access, zero state, interface
| ID | Level | Scenario | Expected |
|---|---|---|---|
| T-CAT-50 | I | Every endpoint with no or bad token | 401 |
| T-CAT-51 | S | Existence leak check | Foreign and nonexistent ids give the same response |
| T-CAT-52 | E | Zero categories | Empty state on Categories screen; Add Expense says "Create a category first" (AC-33) |
| T-CAT-53 | E | Delete dialog: with expenses, with replacement options excluding itself | Count shown; selector lacks the category itself |
| T-CAT-54 | E | Delete dialog: blocked case | Explanation and Create category action; Delete disabled |
| T-CAT-55 | E | Inline errors for empty, long, duplicate names | Shown next to the field |
| T-CAT-56 | E | 360 px, tablet, desktop | No horizontal scroll; dialog usable |

---

## 14. Traceability and Impact

| SRS item | Covered by |
|---|---|
| FR-03.1, FR-01.7, Q-06 | CAT-FR-01, 02; T-CAT-12 |
| FR-03.2 | CAT-FR-03 to 07; T-CAT-01, 10, 20 |
| FR-03.3 | CAT-FR-06; T-CAT-02 |
| FR-03.4, BR-05, Q-07 | CAT-FR-08, 09; CAT-BR-01, 02; T-CAT-03, 04, 21 to 23 |
| FR-03.5, BR-04, AC-13 | CAT-FR-10; T-CAT-25, 43, 51 |
| FR-03.6, BR-06, Q-05 | CAT-FR-11 to 15, 18; T-CAT-30 to 36, 40 |
| FR-03.7, AC-23 | CAT-FR-19; T-CAT-45, 47 |
| FR-03.8 | CAT-FR-16; T-CAT-37 to 39 |
| FR-03.9, AC-33 | CAT-FR-20; T-CAT-52 |
| BR-13 | CAT-FR-21; T-CAT-20 |
| UC-04 | Section 4; CAT-FR-22 |

**Impact on other documents.** M3 must expose expense count by category and the in-transaction reassignment (Section 7). M1 registration depends on CAT-FR-01 (already in AUTH-FR-07). The data model needs a database uniqueness rule on (user, normalised name) and an owner-match rule between expenses and categories. Section 12 item 8 is confirmed (no category cap).
