# Module Specification: M5 Expense Reports

| Field | Value |
|---|---|
| Version | 1.0 (Draft for review) |
| Date | 2026-12-14 |
| Module | M5 Reports |
| Sources | docs/requirements.md (SRS v1.10), docs/module-breakdown.md, docs/specifications/authentication.md, category-management.md, expense-management.md, dashboard.md |
| Role | Senior Business Analyst |
| Scope of this document | Functional specification only. No code, no database schema. |

**Labels.** **[Confirmed]** stated in the SRS or approved in this project. **[Assumption]** working default, not yet confirmed. **[Recommendation]** BA suggestion. **[Open]** needs a decision (Section 12).
New IDs use the prefix **RPT-** and are proposed additions to the SRS. Calculation rules shared with the Dashboard live in C2 (Spending Analytics Core).

---

## 1. Module Overview

### 1.1 Objective
**[Confirmed]** Let users analyse their spending for any chosen period and category (BO-4, BO-5).

### 1.2 Actors
| Actor | Role |
|---|---|
| Regular User | Chooses start date, end date and category, and reads the report. Read-only. |
| M3, M2 | Source of expenses and category names. |
| C2 | Performs totals, grouping, monthly buckets. |

### 1.3 Scope
| In scope | Out of scope |
|---|---|
| Date range and category filters, total, category-wise spending, monthly trend, paginated transaction list, validation, empty result, default filter | PDF and Excel export (SRS Section 1). Saved or scheduled reports. Comparison of two periods. Income or budget-versus-actual. Multi-category filter. Text search. Sorting options. Family or shared reports |

### 1.4 Dependencies
| Depends on | Why |
|---|---|
| M1 | Authenticated identity |
| M3, M2 | Expenses; category names and the category filter options |
| C2 | Calculations |
| C1 | Timezone, exact decimals, error format |
| C3 | Filter form, charts, table, pagination, empty states |

---

## 2. Decisions Applied (Confirmed)

| Decision | Source |
|---|---|
| Filter by start date and end date, both inclusive | FR-06.1, AC-19 |
| Filter by one category or "All" | FR-06.2, Q-15 |
| Both dates are required | Q-15 |
| Show total, category-wise spending, monthly spending trend, list of matching transactions | FR-06.3 to 06.6 |
| Monthly trend covers the selected range only | Q-15, FR-06.5 |
| Start date must not be later than end date; otherwise a validation error | FR-06.7, BR-11, AC-21 |
| Only the user's expenses; all sections reflect the filters | FR-06.8 |
| Empty result shows a message | FR-06.9, AC-21 |
| First opening defaults to the current month and all categories | FR-06.10, Q-15 |
| No maximum range; transactions paginated at 20 per page | Q-16 |
| Report total equals the sum of listed transactions; category breakdown sums to the same total | AC-20 |
| Timezone Asia/Kolkata for "current month" | Q-14 |
| Reports reflect changes immediately | BR-10 |

---

## 3. Functional Requirements

| ID | Requirement | Traces to |
|---|---|---|
| RPT-FR-01 | The user can choose a **start date** and an **end date**. Both are required. Both dates are included in the report. | FR-06.1, Q-15 |
| RPT-FR-02 | The user can choose **one category** or **All categories**. | FR-06.2, Q-15 |
| RPT-FR-03 | The report shall show the **total** of all expenses that match the filters. | FR-06.3 |
| RPT-FR-04 | The report shall show **category-wise spending** for the matching expenses: for each category with matching spending, its summed amount. | FR-06.4 |
| RPT-FR-05 | The report shall show the **monthly spending trend**: one entry for every calendar month from the month of the start date to the month of the end date, with the summed matching amount (zero for months with none). Only expenses inside the selected range count, so partial months at the ends show only the part inside the range. | FR-06.5, Q-15 |
| RPT-FR-06 | The report shall list the **matching transactions**, 20 per page, ordered by expense date descending, then creation time descending. Each shows title, amount, category name, date and description. | FR-06.6, Q-16 |
| RPT-FR-07 | If the start date is later than the end date, the system shows a validation error and produces no report. Equal dates (a single day) are valid. | FR-06.7, BR-11, AC-21 |
| RPT-FR-08 | Only the logged-in user's expenses are ever included. | FR-06.8, BR-04 |
| RPT-FR-09 | Every section reflects the same filters. Changing a filter and applying it updates all sections. | FR-06.8, AC-19 |
| RPT-FR-10 | The date filter and category filter combine (both must match). | AC-19 |
| RPT-FR-11 | If nothing matches, the report shows a message such as "No expenses match your filters", the total shows ₹0.00, and the charts and list show empty states. This is not an error. | FR-06.9, AC-21 |
| RPT-FR-12 | When the Reports page first opens, it applies a default filter of the **first to the last day of the current month in IST** and **All categories**, and shows that report. | FR-06.10, Q-15 |
| RPT-FR-13 | The **total, category breakdown and monthly trend are computed over all matching expenses, not only the current page**. The total equals the sum of all listed transactions across all pages, and also the sum of the category breakdown and the sum of the monthly trend. | AC-20 |
| RPT-FR-14 | Reports reflect any add, edit or delete on the next load, with no stale data. | BR-10, AC-17 |
| RPT-FR-15 | The category selector offers "All" and the user's current categories. If the user has no categories, only "All" is offered. | FR-03.9 |
| RPT-FR-16 | Amounts are shown in INR with 2 decimals. | BR-12, BR-14 |
| RPT-FR-17 | The report page shows the transaction count of the selection. | **[Recommendation]** |
| RPT-FR-18 | The report is read-only and changes no data. | Scope |
| RPT-FR-19 | If the report cannot be produced, the user sees an error with a Retry action, never a zero report that could be mistaken for real data. | NFR-03; **[Recommendation]** |

---

## 4. User Workflows

### 4.1 Open the Reports page (UC-10)
1. User opens Reports. The filters show the current month (first to last day, IST) and All categories.
2. The report for those filters is produced and displayed automatically.

### 4.2 Generate a report with chosen filters
1. User sets start date, end date and optionally a category, then submits.
2. The server validates the filters (Section 6). Invalid: an error is shown, the previous report stays visible **[Assumption]**.
3. Valid: total, category-wise spending, monthly trend and the first page of transactions are shown.

### 4.3 Page through transactions
The user moves between pages of 20. The total, breakdown and trend do not change with the page.

### 4.4 Start after end
The user enters a start date later than the end date. A message "Start date must not be after end date" appears and no report is produced.

### 4.5 No matches
The report shows the message and empty states (RPT-FR-11).

### 4.6 After changing data
The user edits an expense, returns to Reports and applies the filters again (or reopens the page); results reflect the change.

---

## 5. Business Rules

| ID | Rule | Source |
|---|---|---|
| BR-09 | An expense belongs to the month of its expense date. | SRS |
| BR-10 | Reports include only expenses and reflect changes immediately. | SRS |
| BR-11 | Start date must not be later than end date. | SRS |
| BR-14 | Totals are exact decimal sums shown with 2 decimals. | SRS |
| RPT-BR-01 | Expense dates are calendar dates, so inclusion in a range does not depend on timezone. Only the default "current month" uses IST. | A-3, Q-14 |
| RPT-BR-02 | A start date equal to the end date selects exactly that day. | FR-06.1 |
| RPT-BR-03 | There is no maximum range and no restriction to past dates. A range may include future dates and will include future-dated expenses within it. | Q-16, Q-09 |
| RPT-BR-04 | Dates in a filter follow the same supported range as expenses, 1900-01-01 to 2100-12-31. | EXP-BR-04; **[Confirmed]** |
| RPT-BR-05 | The category filter matches an expense by its category at the time of the report. Because category deletion reassigns expenses, filtering by the replacement category includes the moved expenses. | FR-03.6 |
| RPT-BR-06 | The category breakdown lists only categories with spending above zero in the selection, largest first, ties alphabetical. | **[Recommendation]** |
| RPT-BR-07 | The monthly trend lists every month in the range in date order, including empty months with zero. | Q-15 |
| RPT-BR-08 | Totals, breakdown and trend use all matching expenses regardless of the page. | AC-20 |
| RPT-BR-09 | Transaction order is expense date descending, then creation time descending, then id. | Q-10 consistency; **[Assumption]** |
| RPT-BR-10 | Reports are never cached beyond one request. | BR-10 |

---

## 6. Input Validations

All checks are enforced on the server; frontend validation is not sufficient. All failing fields are reported together.

| Input | Rule | Message (suggested) |
|---|---|---|
| startDate | Required. Format YYYY-MM-DD. A real calendar date. Within 1900-01-01 to 2100-12-31. | "Start date is required." / "Enter a valid start date (YYYY-MM-DD)." |
| endDate | Required. Same format rules. | "End date is required." / "Enter a valid end date (YYYY-MM-DD)." |
| startDate and endDate together | startDate must not be after endDate. | "Start date must not be after end date." |
| categoryId | Optional. Absent or the value "all" means All categories. Otherwise it must identify a category owned by the user. Missing and foreign give the same message. | "Select a valid category." |
| page | Optional. Whole number, 1 or greater. Default 1. | "Page must be a whole number of 1 or more." |
| Other parameters | Unknown parameters are ignored. A client-supplied timezone is never used. | |

---

## 7. API Requirements

**[Recommendation]** One read endpoint returns the whole report so all sections come from one consistent view of the data. Authentication is required; identity comes only from the token (AUTH-FR-29, AUTH-FR-30). Errors use the shared format `{ error: { code, message, fields? } }`.

| # | Endpoint | Purpose | Success |
|---|---|---|---|
| 1 | GET /api/reports?startDate=YYYY-MM-DD&endDate=YYYY-MM-DD&categoryId={id or all}&page={n} | Report for the filters | 200 |

- Both dates are required in the API. The default filter of RPT-FR-12 is supplied by the client when the page opens **[Recommendation]**, which keeps the API explicit and testable.
- Page size is fixed at 20.
- Response is not cacheable; the request has no side effects.

---

## 8. Expected Responses

**Success (200)**
```
{
  "filters": { "startDate": "2026-10-01", "endDate": "2026-12-14", "categoryId": null },
  "total": "54320.75",
  "transactionCount": 87,
  "categoryBreakdown": [                      // all matching expenses, amount > 0, largest first
    { "categoryId": "<id>", "name": "Food",   "total": "18000.00" },
    { "categoryId": "<id>", "name": "Travel", "total": "12000.50" }
  ],
  "monthlyTrend": [                           // every month in range, in order
    { "month": "2026-10", "total": "19000.00" },
    { "month": "2026-11", "total": "21200.00" },
    { "month": "2026-12", "total": "14120.75" }
  ],
  "transactions": {
    "items": [ { "id": "<id>", "title": "Lunch", "amount": "250.00",
                 "categoryId": "<id>", "categoryName": "Food",
                 "expenseDate": "2026-12-14", "description": "With team" } ],
    "page": 1, "pageSize": 20, "totalItems": 87, "totalPages": 5
  }
}
```
`categoryId` in `filters` is null for All.

**No matches (200):** `total` "0.00", `transactionCount` 0, `categoryBreakdown` empty, `monthlyTrend` still lists each month in the range with "0.00", `transactions.items` empty with `totalItems` 0 and `totalPages` 0.

| Situation | Status | Code | Message |
|---|---|---|---|
| Success, including no matches | 200 | | Body above |
| Missing or invalid dates, start after end, invalid category, invalid page | 400 | VALIDATION_ERROR | Field messages (Section 6) |
| Not authenticated | 401 | UNAUTHENTICATED | "Please log in to continue." |
| Report could not be produced | 500 or 503 | INTERNAL_ERROR | "The report could not be generated. Please try again." |

A page beyond the last returns 200 with empty items and the same totals.

---

## 9. Error Scenarios and Edge Cases

### 9.1 Error scenarios
| # | Scenario | Result |
|---|---|---|
| E-01 | Start date missing, end date missing, or both | 400 naming the fields |
| E-02 | Malformed dates ("14-12-2026", "2026-13-01", "2026-02-30", "abc") | 400 |
| E-03 | Start date after end date | 400 "Start date must not be after end date." |
| E-04 | Category belongs to another user or does not exist | 400 "Select a valid category." (identical) |
| E-05 | Invalid page (0, -1, "abc") | 400 |
| E-06 | Dates outside 1900 to 2100 | 400 |
| E-07 | Not authenticated | 401 |
| E-08 | Server error | 500 or 503; error with Retry, not a zero report |
| E-09 | Session expires while the page is open | Silent refresh and one repeat; if refresh fails, login page with "session ended" message |

### 9.2 Edge cases
| # | Edge case | Expected behaviour |
|---|---|---|
| EC-01 | Start date equals end date | A one-day report; one trend entry. |
| EC-02 | Expense exactly on the start date or end date | Included (AC-19). One day before start or after end: excluded. |
| EC-03 | Range crosses a year end (2026-11-15 to 2027-02-10) | Trend has 2026-11, 2026-12, 2027-01, 2027-02; partial months contain only in-range expenses. |
| EC-04 | Range inside one month | Trend has one entry equal to the total. |
| EC-05 | Range with no expenses | RPT-FR-11; the trend still lists each month with zero. |
| EC-06 | Very long range (for example 1900 to 2100) | Allowed (Q-16). The trend can have up to 2,412 monthly entries; the page must stay usable (scrolling or compact chart) and the response must still meet the performance target. Raised in Section 12. |
| EC-07 | Range includes future dates | Matching future-dated expenses are included. |
| EC-08 | Category filter and a range where that category has no expenses | Empty result message; trend months zero. |
| EC-09 | Single category chosen | Breakdown has at most one row; its amount equals the total. |
| EC-10 | Category deleted (with reassignment) after the user chose it in the filter | The stale id is no longer valid: 400 "Select a valid category."; the client reloads the category list and resets to All. |
| EC-11 | Category deleted with reassignment, filter set to the replacement | Includes the moved expenses (RPT-BR-05). |
| EC-12 | 45 matching expenses | Pages of 20, 20, 5; total and breakdown unchanged on every page (RPT-FR-13). |
| EC-13 | Data changes while the user pages | Page contents may shift; each response is internally consistent. The total reflects the moment of that request **[Assumption]**. |
| EC-14 | Totals above 9,999,999.99 | Exact and correctly formatted. |
| EC-15 | Ten expenses of 0.10 | Total exactly 1.00. |
| EC-16 | Rounding: breakdown and trend each sum to the total | Exact decimal arithmetic guarantees equality (no per-row rounding). |
| EC-17 | Client sets browser timezone to another zone | No effect on results. Only the default range uses IST (set on the server clock). |
| EC-18 | Page opened at 23:59 IST on the last day of a month and used after midnight | The default range stays as loaded; reloading applies the new month. |
| EC-19 | User with no categories | Selector offers only All; result empty or shows existing expenses if any (none can exist without categories unless deleted via reassignment, which prevents it). |
| EC-20 | Description with markup | Displayed escaped. |
| EC-21 | Applying filters twice quickly | Both succeed; the later response is shown; no side effects. |
| EC-22 | Another user's activity | No effect on this user's report. |
| EC-23 | 5,000 expenses in range | Responds within 3 seconds (AC-24). |
| EC-24 | Filter state when navigating away and back | Page reopens with the default filter (no saved filters in v1) **[Assumption]**. |

### 9.3 Failure and recovery
- Validation errors name the field and keep the user's input in the form.
- A server failure is shown with Retry; the user never sees a misleading zero report.
- A report never changes data, so a retry is always safe.

---

## 10. Non-functional Expectations

| Area | Expectation | Source |
|---|---|---|
| Performance | Report completes within 3 seconds with up to 5,000 expenses per user; filters use indexes on (user, expense date) and (user, category) | NFR-02, AC-24 |
| Security | Every aggregate and list is scoped to the token user | NFR-01, R-2 |
| Accuracy | Exact decimals; total equals list sum, breakdown sum and trend sum | R-3, AC-20 |
| Usability | Clear filters, inline validation, empty states, pagination controls | NFR-03 |
| Responsive | Filters, charts and table usable from 360 px; the table adapts (for example stacked rows) | NFR-04, AC-22 |
| Accessibility | Labelled date inputs; chart values also available as text | **[Recommendation]** |

---

## 11. Acceptance Criteria

### 11.1 From the SRS
| ID | Summary |
|---|---|
| AC-19 | Date range inclusive of start and end; category filter returns only that category; filters combine. |
| AC-20 | Report total equals the sum of listed transactions; category-wise spending sums to the same total. |
| AC-21 | Start after end shows a validation error; no results shows a message. |
| AC-22 | Usable at mobile, tablet, desktop widths. |
| AC-24 | 5,000 expenses within 3 seconds. |

### 11.2 Proposed additions (Given / When / Then)
| ID | Criteria |
|---|---|
| RPT-AC-01 | **Default filter.** Given the date is 2026-12-14 in IST, when the Reports page first opens, then the filters are 2026-12-01 to 2026-12-31 with All categories, and that report is shown. |
| RPT-AC-02 | **Inclusive boundaries.** Given expenses on 2026-12-01 and 2026-12-31 and on 2026-11-30 and 2027-01-01, when filtering 2026-12-01 to 2026-12-31, then only the first two are included. |
| RPT-AC-03 | **Single day.** Start equal to end returns only that day's expenses. |
| RPT-AC-04 | **Totals across pages.** Given 45 matching expenses, then the total equals the sum of all 45, and page 1, 2 and 3 show the same total, breakdown and trend. |
| RPT-AC-05 | **Four-way agreement.** The total equals the sum of all matching transactions, the sum of the category breakdown, and the sum of the monthly trend. |
| RPT-AC-06 | **Trend range.** For 2026-11-15 to 2027-02-10, the trend lists exactly 2026-11, 2026-12, 2027-01, 2027-02, counting only in-range expenses; months without spending show 0.00. |
| RPT-AC-07 | **Combined filters.** Given a range and a category, only expenses matching both are in every section. |
| RPT-AC-08 | **Validation.** Missing dates, malformed dates, start after end, invalid page are rejected with field messages, also when the frontend is bypassed. |
| RPT-AC-09 | **Category ownership.** A foreign or nonexistent category returns 400 with identical responses. |
| RPT-AC-10 | **Empty result.** No matches returns 200 with zero total, the message "No expenses match your filters", empty list and breakdown, and trend months at zero. |
| RPT-AC-11 | **Isolation.** Another user's expenses never affect any section. |
| RPT-AC-12 | **Freshness.** After add, edit or delete, the next report reflects it. |
| RPT-AC-13 | **Reassignment.** After M2 deletes a category with reassignment, the report total for a range is unchanged and filtering by the replacement includes the moved expenses. |
| RPT-AC-14 | **Failure display.** When the report cannot be produced, an error with Retry is shown and no zero report. |
| RPT-AC-15 | **Format.** All amounts are INR with 2 decimals; ten expenses of 0.10 total 1.00. |
| RPT-AC-16 | **Client time ignored.** Changing the browser timezone or clock does not change results. |
| RPT-AC-17 | **Long range.** A 1900 to 2100 range returns within the performance target and the page remains usable. |

---

## 12. Assumptions, Recommendations and Open Items

| # | Item | Label | Impact |
|---|---|---|---|
| 1 | Filter dates limited to 1900-01-01 to 2100-12-31 (same as expenses) | **Confirmed** (recommendation applied) | RPT-BR-04 |
| 2 | Very long ranges are allowed (Q-16) and the trend stays a plain monthly list with no grouping or cap; the interface handles long lists by scrolling or a compact chart | **Confirmed** (recommendation applied) | EC-06, RPT-AC-17 |
| 3 | Single endpoint returns the whole report | Recommendation | API design |
| 4 | API requires both dates; client supplies the default filter | Recommendation | RPT-FR-12 |
| 5 | After a validation error the previous report stays visible | Assumption | UX |
| 6 | Transaction order: expense date, creation time, id | Assumption | RPT-BR-09 |
| 7 | Transaction count shown with the total | Recommendation | RPT-FR-17 |
| 8 | Filters are not remembered between visits | Assumption | EC-24 |
| 9 | Category breakdown lists only categories with spending above zero | Recommendation | RPT-BR-06 |

---

## 13. Test Scenarios

Levels: **U** unit (calculation core C2), **I** API integration (xUnit and WebApplicationFactory), **E** end-to-end, **S** security, **P** performance. Time-dependent tests use a controllable server clock.

### 13.1 Filters and validation
| ID | Level | Scenario | Expected |
|---|---|---|---|
| T-RPT-01 | E, I | Open Reports on 2026-12-14 IST | Filters 2026-12-01 to 2026-12-31, All; report shown (RPT-AC-01) |
| T-RPT-02 | I | Boundary dates: expenses on 11-30, 12-01, 12-31, 01-01; filter Dec | Only 12-01 and 12-31 (AC-19) |
| T-RPT-03 | I | Start = end | Only that day |
| T-RPT-04 | I | Start after end (AC-21) | 400 "Start date must not be after end date." |
| T-RPT-05 | I | Missing startDate; missing endDate; both missing | 400 each, fields named |
| T-RPT-06 | I | Malformed dates: "14-12-2026", "2026-13-01", "2026-02-30", "2027-02-29", "abc", "" | 400 each |
| T-RPT-07 | I | Dates 1899-12-31 and 2101-01-01 | 400 |
| T-RPT-08 | I | Category filter: own category / "all" / absent | Only that category / all / all |
| T-RPT-09 | I | Foreign category, nonexistent category | 400, identical bodies |
| T-RPT-10 | I | Invalid page 0, -1, "abc"; page 999 | 400, 400, 400; 200 empty items |
| T-RPT-11 | I | Date and category combined | Only expenses matching both (AC-19) |
| T-RPT-12 | I | Unknown query parameters; client timezone parameter | Ignored |
| T-RPT-13 | I | Several invalid fields at once | 400 listing all |

### 13.2 Calculations and consistency
| ID | Level | Scenario | Expected |
|---|---|---|---|
| T-RPT-20 | U, I | Total vs independent calculation | Equal (RPT-AC-05) |
| T-RPT-21 | I | Total equals sum of all transactions across all pages (AC-20) | Equal |
| T-RPT-22 | I | Breakdown sum and trend sum | Both equal the total |
| T-RPT-23 | I | 45 matching expenses, pages 1 to 3 | 20, 20, 5 items; identical total, breakdown, trend on each page (RPT-AC-04) |
| T-RPT-24 | U, I | Trend for 2026-11-15 to 2027-02-10 | Four months; partial months only in-range amounts (RPT-AC-06) |
| T-RPT-25 | U, I | Trend within one month | One entry equals total |
| T-RPT-26 | I | Months in range with no expenses | Present with "0.00" |
| T-RPT-27 | U | Ten expenses of 0.10 | Total "1.00" |
| T-RPT-28 | U | Totals above 9,999,999.99 | Exact; correct format |
| T-RPT-29 | I | Breakdown ordering | Largest first; ties alphabetical |
| T-RPT-30 | I | Single category selected | Breakdown one row equal to total |
| T-RPT-31 | I | Transaction ordering with same-date expenses | Created descending, then id; stable |
| T-RPT-32 | I | Future-dated expense inside the range | Included |

### 13.3 Empty, freshness, isolation, failure
| ID | Level | Scenario | Expected |
|---|---|---|---|
| T-RPT-40 | I, E | No matching expenses (AC-21) | 200; zero total; message; empty list and breakdown; trend months zero |
| T-RPT-41 | I, E | New user with no expenses | Same empty result; no error |
| T-RPT-42 | E | Add, edit, delete, then apply filters | Updated results (RPT-AC-12) |
| T-RPT-43 | I | Category deleted with reassignment | Total unchanged; replacement filter includes moved expenses (RPT-AC-13) |
| T-RPT-44 | E | Category deleted while selected in the filter | 400; client reloads categories, resets to All |
| T-RPT-45 | S | Other user's data present | No effect (RPT-AC-11) |
| T-RPT-46 | S | No token, bad token | 401 |
| T-RPT-47 | I, E | Forced data error | Error with Retry; no zero report (RPT-AC-14) |
| T-RPT-48 | E | Validation error in UI | Inline message; previous report stays; input kept |
| T-RPT-49 | E | Session expires on open or during use | Silent refresh and repeat |
| T-RPT-50 | I | Cache headers | Not cacheable |

### 13.4 Non-functional
| ID | Level | Scenario | Expected |
|---|---|---|---|
| T-RPT-60 | P | 5,000 expenses, wide range (AC-24) | Within 3 seconds |
| T-RPT-61 | P | Range 1900-01-01 to 2100-12-31 | Responds within target; UI usable (RPT-AC-17) |
| T-RPT-62 | I | Browser timezone changed | Same results (RPT-AC-16) |
| T-RPT-63 | E | 360 px, tablet, desktop (AC-22) | No horizontal scroll; table adapts |
| T-RPT-64 | E | Keyboard operation; labelled inputs; chart text alternative | Accessible |
| T-RPT-65 | E | Amount format | INR, 2 decimals everywhere |

---

## 14. Traceability and Impact

| SRS item | Covered by |
|---|---|
| FR-06.1 | RPT-FR-01; RPT-BR-02; T-RPT-02, 03 |
| FR-06.2, Q-15 | RPT-FR-02, 15; T-RPT-08, 09 |
| FR-06.3 | RPT-FR-03; T-RPT-20 |
| FR-06.4 | RPT-FR-04; T-RPT-22, 29, 30 |
| FR-06.5, Q-15 | RPT-FR-05; T-RPT-24 to 26 |
| FR-06.6, Q-16 | RPT-FR-06; T-RPT-23, 31 |
| FR-06.7, BR-11 | RPT-FR-07; T-RPT-04 |
| FR-06.8 | RPT-FR-08, 09; T-RPT-45 |
| FR-06.9 | RPT-FR-11; T-RPT-40 |
| FR-06.10, Q-15 | RPT-FR-12; T-RPT-01 |
| AC-19 | T-RPT-02, 11 |
| AC-20 | RPT-FR-13; T-RPT-21, 22 |
| AC-21 | T-RPT-04, 40 |
| AC-24 | T-RPT-60 |
| BR-10 | RPT-FR-14; T-RPT-42 |
| UC-10 | Section 4 |

**Impact on other documents.** C2 must provide the month series, sums and grouping exactly as stated here, shared with the Dashboard. The data model needs indexes on (user, expense date) and (user, category). Section 12 items 1 and 2 are confirmed.
