# Module Specification: M4 Dashboard

| Field | Value |
|---|---|
| Version | 1.0 (Draft for review) |
| Date | 2026-12-14 |
| Module | M4 Dashboard |
| Sources | docs/requirements.md (SRS v1.10), docs/module-breakdown.md, docs/specifications/authentication.md, category-management.md, expense-management.md |
| Role | Senior Business Analyst |
| Scope of this document | Functional specification only. No code, no database schema. |

**Labels.** **[Confirmed]** stated in the SRS or approved in this project. **[Assumption]** working default, not yet confirmed. **[Recommendation]** BA suggestion. **[Open]** needs a decision (Section 12).
New IDs use the prefix **DASH-** and are proposed additions to the SRS. Calculation rules shared with Reports live in C2 (Spending Analytics Core).

---

## 1. Module Overview

### 1.1 Objective
**[Confirmed]** Give the user an immediate overview of current spending and their top categories (BO-3, BO-4).

### 1.2 Actors
| Actor | Role |
|---|---|
| Regular User | Opens the dashboard after login and whenever they choose. Read-only. |
| M3, M2 | Source of expense and category data. |
| C2 | Performs the totals, grouping, month boundaries, top category and recent selection. |

### 1.3 Scope
| In scope | Out of scope |
|---|---|
| Seven dashboard items of FR-05, empty states, month boundaries in IST, refresh on each load | Budgets, goals, forecasts, alerts, advice (C-4). Income or net balance. Custom date ranges (M5). Export. Percentage change between months (not requested). Per-user timezone (Q-14). Drill-down from charts to filtered lists (not requested) |

### 1.4 Dependencies
| Depends on | Why |
|---|---|
| M1 | Authenticated identity |
| M3, M2 | Expenses and category names (read through C2) |
| C2 | All calculations |
| C1 | Timezone (Asia/Kolkata), decimal money, error format |
| C3 | Layout, bar chart, pie chart, empty-state components |

---

## 2. Decisions Applied (Confirmed)

| Decision | Source |
|---|---|
| Show for the logged-in user only: current-month total, previous-month total, current-month transaction count, current-month highest-spending category, monthly summary chart, category-wise chart, five most recent transactions | FR-05.1 to 05.7 |
| Months are calendar months by expense date; the dashboard updates when expenses are added, edited, deleted; appropriate empty-state messages | FR-05 rules, BR-09, BR-10 |
| Timezone Asia/Kolkata for month boundaries and "today" | Q-14, A-3 |
| Highest category ties: show all tied; "none" when no expenses | Q-11, FR-05.4 |
| Monthly summary chart: last 6 calendar months including the current month; bar chart | Q-12, FR-05.5 |
| Category chart: current month; pie chart | Q-12, FR-05.6 |
| Five most recent: expense date descending, then creation time descending | Q-13, FR-05.7 |
| Future-dated expenses count in the month of their date | Q-09, FR-04.6 |
| Amounts are INR, exact decimals, shown with 2 decimals | BR-12, BR-14 |
| Dashboard values must equal values computed independently; month boundary cases are testable | AC-15, AC-16 |
| No stale data after changes | AC-17 |
| Empty-state messages, not errors | AC-18 |

---

## 3. Functional Requirements

| ID | Requirement | Traces to |
|---|---|---|
| DASH-FR-01 | The dashboard shall show the **total of the user's expenses for the current calendar month**, where the current month is determined from the current date in IST. | FR-05.1, Q-14 |
| DASH-FR-02 | The dashboard shall show the **total for the previous calendar month**. For January, the previous month is December of the previous year. | FR-05.2, AC-16 |
| DASH-FR-03 | The dashboard shall show the **number of transactions** (expenses) in the current month. | FR-05.3 |
| DASH-FR-04 | The dashboard shall show the **highest-spending category** for the current month: the category with the largest summed amount. If several categories have the same largest sum, all are shown. If there are no expenses in the current month, it shows "none". | FR-05.4, Q-11 |
| DASH-FR-05 | The dashboard shall show a **bar chart** with one bar per calendar month for the last 6 months including the current month, oldest first. Months with no expenses appear with a zero bar. | FR-05.5, Q-12 |
| DASH-FR-06 | The dashboard shall show a **pie chart** of the current month's spending split by category, including only categories with spending above zero. | FR-05.6, Q-12 |
| DASH-FR-07 | The dashboard shall show the **five most recent transactions** ordered by expense date descending, then creation time descending. Only expenses dated today (IST) or earlier are considered; future-dated expenses are excluded from this list **[Confirmed, applied recommendation]**. Each shows title, amount, category name and date. | FR-05.7, Q-13 |
| DASH-FR-08 | Only the logged-in user's data is used in every item. | FR-05, BR-04 |
| DASH-FR-09 | Every load shows current data. An add, edit or delete is reflected the next time the dashboard loads. No value may come from an out-of-date copy. | AC-17, BR-10 |
| DASH-FR-10 | All items on one load shall come from one consistent view of the data, so the pie chart sums to the current-month total and the bar for the current month equals the current-month total. | AC-15; **[Recommendation]** |
| DASH-FR-11 | When the user has no expenses at all, the dashboard shows friendly empty-state messages in every section (for example "No expenses yet. Add your first expense.") with an Add Expense action, and no error. | AC-18 |
| DASH-FR-12 | When the user has expenses but none in the current month, the totals show ₹0.00 and 0 transactions, the highest category shows "none", the pie chart shows an empty-state message ("No expenses this month"), and the bar chart and recent list still show earlier data. | AC-18; **[Assumption]** |
| DASH-FR-13 | Amounts are shown in INR with 2 decimals. | BR-12, BR-14 |
| DASH-FR-14 | The dashboard is the page shown after login and after registration. | FR-01.6, FR-02.6 |
| DASH-FR-15 | If the dashboard cannot be loaded, the user sees an error message with a Retry action, never zeros or an empty chart that could be mistaken for real data. | NFR-03; **[Recommendation]** |
| DASH-FR-16 | The dashboard is read-only. It changes no data. | Scope |

---

## 4. User Workflows

### 4.1 Open the dashboard (UC-09)
1. After login or registration (or via navigation) the user opens the dashboard.
2. The client requests the dashboard data. While loading it shows placeholders.
3. The server computes all items for the token's user from one consistent view.
4. The page shows the figures, two charts and the recent list.

### 4.2 New user (no data)
The page shows empty-state messages and an Add Expense action. No errors.

### 4.3 Month with no spending
As DASH-FR-12: zeros for the month, "none" for highest category, empty pie, but history visible in the bar chart.

### 4.4 After changing data
The user adds, edits or deletes an expense, returns to the dashboard, and sees updated values. There is no manual refresh requirement; the dashboard reloads on each visit.

### 4.5 Load failure
The user sees an error with Retry. Other pages keep working.

---

## 5. Business Rules

| ID | Rule | Source |
|---|---|---|
| BR-09 | An expense belongs to the calendar month of its expense date. | SRS |
| BR-10 | Dashboard includes only expenses (no income) and reflects changes immediately. | SRS |
| BR-14 | Totals are exact decimal sums shown with 2 decimals. | SRS |
| DASH-BR-01 | "Today" and the current month come from the server clock converted to IST. A month starts at 00:00 IST on its first day. The client's clock and timezone are not used. | Q-14 |
| DASH-BR-02 | An expense's date is a calendar date with no time, so its month does not depend on timezone. Only the choice of "current month" depends on IST. | A-3 |
| DASH-BR-03 | A future-dated expense in the current month is included in the current month's figures. A future-dated expense in a later month is outside all dashboard windows but visible in the expense list. | Q-09; **[Assumption]** |
| DASH-BR-04 | "Highest-spending" is by summed amount, not by number of transactions. | FR-05.4; **[Assumption]** |
| DASH-BR-05 | Tied categories are listed alphabetically, ignoring case. | Q-11; ordering **[Recommendation]** |
| DASH-BR-06 | The pie chart lists categories by amount, largest first, with percent of the current-month total shown to the user (calculated for display). | **[Recommendation]** |
| DASH-BR-07 | The monthly chart always shows exactly 6 months even when some are empty. | Q-12 |
| DASH-BR-08 | Recent transactions are limited to 5, regardless of how many expenses exist. | FR-05.7 |
| DASH-BR-09 | Deleted categories do not appear; their expenses were reassigned (CAT-FR-12), so totals are unaffected. | FR-03.6 |
| DASH-BR-10 | Figures are never cached beyond a single request. | AC-17 |

---

## 6. Input Validations

The dashboard takes no user input other than the authenticated identity.

| Input | Rule |
|---|---|
| Access token | Required; verified (AUTH-FR-29). Missing or invalid gives 401. |
| Query parameters | None are supported. Unknown parameters are ignored. A client-supplied date or timezone is never used (DASH-BR-01). |

---

## 7. API Requirements

**[Recommendation]** One read endpoint returns everything, so the page loads in one round trip and the items are consistent (DASH-FR-10).

| # | Endpoint | Purpose | Success |
|---|---|---|---|
| 1 | GET /api/dashboard | All dashboard data for the current user | 200 |

- Requires authentication; identity only from the token.
- Read-only; no body; no side effects.
- Response is marked non-cacheable.
- Errors use the shared format `{ error: { code, message } }`.

---

## 8. Expected Responses

**Success (200)**
```
{
  "asOf": "2026-12-14",                       // current date in IST
  "hasAnyExpenses": true,
  "currentMonth":  { "month": "2026-12", "total": "18450.50", "transactionCount": 23 },
  "previousMonth": { "month": "2026-11", "total": "21200.00" },
  "highestCategory": {                          // null when no expenses this month
    "total": "6200.00",
    "categories": [ { "id": "<id>", "name": "Food" } ]   // all tied categories
  },
  "monthlySummary": [                           // exactly 6, oldest first
    { "month": "2026-07", "total": "0.00" },
    { "month": "2026-08", "total": "15000.00" },
    ... { "month": "2026-12", "total": "18450.50" }
  ],
  "categoryBreakdown": [                        // current month, amount > 0, largest first
    { "categoryId": "<id>", "name": "Food", "total": "6200.00" }
  ],
  "recentTransactions": [                       // up to 5
    { "id": "<id>", "title": "Lunch", "amount": "250.00",
      "categoryName": "Food", "expenseDate": "2026-12-14" }
  ]
}
```
Amounts are strings with two decimals. Months are `YYYY-MM`.

**New user (200):** `hasAnyExpenses` false; both totals "0.00"; `transactionCount` 0; `highestCategory` null; `monthlySummary` six zero entries; empty `categoryBreakdown` and `recentTransactions`.

| Situation | Status | Code | Message |
|---|---|---|---|
| Success | 200 | | Body above |
| Not authenticated | 401 | UNAUTHENTICATED | "Please log in to continue." |
| Data could not be read | 500 or 503 | INTERNAL_ERROR | "The dashboard could not be loaded. Please try again." |

---

## 9. Error Scenarios and Edge Cases

### 9.1 Error scenarios
| # | Scenario | Result |
|---|---|---|
| E-01 | No or invalid token | 401; no data |
| E-02 | Server or database error | 500 or 503; client shows an error with Retry (DASH-FR-15), not zeros |
| E-03 | Session expired on open | Silent refresh and one retry; if refresh fails, login page with "session ended" message |
| E-04 | Slow load | Placeholders remain; the user can navigate elsewhere |

### 9.2 Edge cases
| # | Edge case | Expected behaviour |
|---|---|---|
| EC-01 | Expense dated the last day of a month and one dated the first day of the next | Each counts in its own month (AC-16). |
| EC-02 | Viewing in January | Previous month is December of the prior year; the 6-month window spans the year change (for example 2026-08 to 2027-01). |
| EC-03 | Server time 2026-12-31 18:30 UTC (= 2027-01-01 00:00 IST) | Current month is January 2027. At 18:29 UTC it is still December 2026. |
| EC-04 | User's browser is in another timezone | No effect; IST is used (DASH-BR-01). |
| EC-05 | A user active near midnight IST on the last day of a month | A page opened before midnight shows the old month until reloaded; the next load shows the new month. |
| EC-06 | No expenses in the current month, some earlier | DASH-FR-12. |
| EC-07 | Two categories tie for the highest spend | Both shown (Q-11), alphabetical. |
| EC-08 | Several categories tie and one has only a single transaction | Still tied by amount; count is irrelevant (DASH-BR-04). |
| EC-09 | Only one category has spending | Pie shows one full slice (100%). |
| EC-10 | Many categories with spending (for example 15) | All are listed with the legend; very small slices must stay readable. Layout is a design matter (C3). |
| EC-11 | A category's amounts sum to a very small value (0.01) | Shown; the percent may display as less than 1%. |
| EC-12 | Future-dated expense in the current month (for example 20 days ahead) | Included in current month total, count, pie and bar. It is not shown in recent transactions until its date arrives. |
| EC-13 | Future-dated expense in a later month | Not counted anywhere on the dashboard and not listed in recent transactions (DASH-FR-07). It stays visible in the expense list. |
| EC-14 | Several expenses on the same date | Ordered by creation time descending (Q-13); with equal creation time, by id for a stable order. |
| EC-15 | Fewer than five expenses | The list shows what exists. |
| EC-16 | Expense edited so its date moves to another month | Both months' figures change on the next load. |
| EC-17 | Expense deleted | Totals, count, charts and recent list update on the next load. |
| EC-18 | Category deleted with reassignment | Totals unchanged; the pie shows the spending under the replacement category (AC-09). |
| EC-19 | Category renamed | New name shown everywhere on the next load. |
| EC-20 | Very large totals (sum above 9,999,999.99) | Shown correctly; the layout must not truncate. |
| EC-21 | Sum precision, for example ten expenses of 0.10 | Total is exactly 1.00 (BR-14). |
| EC-22 | Another user's activity at the same moment | No effect on this user's figures (DASH-FR-08). |
| EC-23 | Expense added during the load | The result reflects one consistent moment: either the data before or after, but the pie and totals always agree (DASH-FR-10). |
| EC-24 | 5,000 expenses | Loads within 3 seconds (AC-24). |
| EC-25 | Dashboard opened with an old tab after a data change elsewhere | Shows what was loaded; reloading shows current data. No live push in v1 **[Assumption]**. |

### 9.3 Failure and recovery
- A failure is always shown as an error with Retry, never as zero values.
- Partial dashboards are not shown: either all items load from one consistent read or the error appears.

---

## 10. Non-functional Expectations

| Area | Expectation | Source |
|---|---|---|
| Performance | Loads within 3 seconds with 5,000 expenses per user; one request; aggregates use indexes on (user, expense date) and (user, category) | NFR-02, AC-24 |
| Security | Data scoped to the token user in every aggregate; no other user's data can influence a figure | NFR-01, R-2 |
| Accuracy | Exact decimal arithmetic; independent recomputation must match | R-3, AC-15 |
| Usability | Clear empty states; consistent number format; readable charts | NFR-03 |
| Responsive | Cards stack on small screens; charts resize; no horizontal scroll at 360 px | NFR-04, AC-22 |
| Accessibility | Charts also expose their values as text or a table alternative; sufficient contrast; keyboard reachable Add action | **[Recommendation]** |

---

## 11. Acceptance Criteria

### 11.1 From the SRS
| ID | Summary |
|---|---|
| AC-15 | Dashboard values equal values computed independently from the data: totals, count, highest category, chart data, five recent. |
| AC-16 | Month boundary cases; January's previous month is December. |
| AC-17 | Add, edit, delete are reflected on the next load. |
| AC-18 | A user with no expenses sees empty-state messages, not errors or error-like zeros. |
| AC-22 | Usable at mobile, tablet, desktop without horizontal scrolling. |
| AC-24 | 5,000 expenses load within 3 seconds. |

### 11.2 Proposed additions (Given / When / Then)
| ID | Criteria |
|---|---|
| DASH-AC-01 | **Current and previous totals.** Given expenses in December and November, then the two totals equal the independently computed sums, and the count equals the number of December expenses. |
| DASH-AC-02 | **IST boundary.** Given server time 2026-12-31 18:29 UTC, the current month is 2026-12; at 18:30 UTC it is 2027-01. |
| DASH-AC-03 | **Tie rule.** Given Food and Travel both total 500.00 as the highest, then both are returned, alphabetically. |
| DASH-AC-04 | **No spending this month.** Given no expenses in the current month but some earlier, then totals are 0.00 and count 0, `highestCategory` is null, the pie shows an empty-state message, and the bar chart shows earlier months. |
| DASH-AC-05 | **Six months.** The monthly summary always has exactly 6 entries, oldest first, ending with the current month, with zero entries for empty months. |
| DASH-AC-06 | **Consistency.** The pie chart's amounts sum to the current-month total, and the current-month bar equals the current-month total. |
| DASH-AC-07 | **Recent five.** Given 8 expenses, exactly the 5 with the latest expense dates are returned, ties broken by newer creation time. Expenses dated after today (IST) are never included. |
| DASH-AC-08 | **Future dates.** A future-dated expense in the current month is included in current-month figures; one in a later month is not in any figure. |
| DASH-AC-09 | **Isolation.** Given user B has expenses, user A's dashboard figures are unchanged by them. |
| DASH-AC-10 | **Reassignment.** After M2 deletes a category with reassignment, totals are unchanged and the pie reflects the replacement category. |
| DASH-AC-11 | **Rename.** After M2 renames a category, the new name appears on the next load. |
| DASH-AC-12 | **Failure display.** When the data cannot be read, the user sees an error with Retry and no zero-value dashboard. |
| DASH-AC-13 | **Client time ignored.** Changing the browser's timezone or clock does not change the figures. |
| DASH-AC-14 | **Number format.** Every amount shows INR with 2 decimals; exact decimal sums (ten of 0.10 give 1.00). |
| DASH-AC-15 | **Chart types.** The monthly summary is a bar chart; the category chart is a pie chart. |
| DASH-AC-16 | **Text alternative.** Chart values are available as text. |

---

## 12. Assumptions, Recommendations and Open Items

| # | Item | Label | Impact |
|---|---|---|---|
| 1 | "Five most recent" excludes future-dated expenses (only expenses dated today IST or earlier), so a later-dated expense does not sit at the top of the list | **Confirmed** (recommendation applied) | DASH-FR-07, DASH-AC-07, T-DASH-31 |
| 2 | Highest category is by summed amount | Assumption | DASH-BR-04 |
| 3 | Tied categories shown alphabetically | Recommendation | DASH-BR-05 |
| 4 | Single read endpoint for the whole dashboard | Recommendation | API design |
| 5 | Pie slices show percent of the month's total (display only) | Recommendation | UI |
| 6 | No live updates; data refreshes on each load | Assumption | EC-25 |
| 7 | Empty-state wording and behaviour in DASH-FR-12 | Assumption | UI text |
| 8 | Chart text alternative for accessibility | Recommendation | NFR-03, NFR-04 |

---

## 13. Test Scenarios

Levels: **I** API integration (xUnit and WebApplicationFactory), **E** end-to-end, **S** security, **U** unit (calculation core C2), **P** performance. Time-dependent tests use a controllable server clock.

### 13.1 Calculation and boundaries
| ID | Level | Scenario | Expected |
|---|---|---|---|
| T-DASH-01 | U, I | Seed expenses across Nov and Dec 2026; recompute independently | Totals, count equal (AC-15) |
| T-DASH-02 | U, I | Expense on 2026-11-30 and on 2026-12-01 | November and December respectively (AC-16) |
| T-DASH-03 | U, I | Clock at 2027-01-15 | Previous month is 2026-12; window 2026-08 to 2027-01 |
| T-DASH-04 | U, I | Clock at 2026-12-31 18:29 UTC and 18:30 UTC | December, then January (DASH-AC-02) |
| T-DASH-05 | I | Browser timezone and client date headers changed | No change in response |
| T-DASH-06 | U | Ten expenses of 0.10 | Total "1.00" |
| T-DASH-07 | U | Sum above 9,999,999.99 | Exact and correctly formatted |
| T-DASH-08 | I | Future-dated expense in current month | Included in totals, count, pie, bar |
| T-DASH-09 | I | Future-dated expense in later month | Not in totals, pie or bar (see T-DASH-31 for recent) |
| T-DASH-10 | I | Expense edited to move month | Both months change on next load |

### 13.2 Highest category
| ID | Level | Scenario | Expected |
|---|---|---|---|
| T-DASH-20 | U, I | One clear winner | That category with its total |
| T-DASH-21 | U, I | Two tied | Both, alphabetical (Q-11) |
| T-DASH-22 | U, I | Three tied including different transaction counts | All three; counts ignored |
| T-DASH-23 | U, I | No expenses this month | `highestCategory` null; UI shows "none" |
| T-DASH-24 | I | Only one category with spending | That category |

### 13.3 Charts and recent
| ID | Level | Scenario | Expected |
|---|---|---|---|
| T-DASH-30 | I | Monthly summary shape | Exactly 6 entries, oldest first, zero-filled |
| T-DASH-31 | I | Recent five with 8 expenses incl. same-date ties; and one future-dated expense | Latest five dated today (IST) or earlier, by expense date then creation time; the future-dated expense is absent |
| T-DASH-32 | I | Fewer than 5 expenses | All shown |
| T-DASH-33 | I | Pie sum | Equals current-month total (DASH-AC-06) |
| T-DASH-34 | I | Pie with one category | One slice, 100% |
| T-DASH-35 | E | Pie with 15 categories | All listed in legend; readable |
| T-DASH-36 | E | Chart types | Bar for months, pie for categories (DASH-AC-15) |
| T-DASH-37 | E | Text alternative | Values available as text |

### 13.4 Empty states, freshness, isolation, failure
| ID | Level | Scenario | Expected |
|---|---|---|---|
| T-DASH-40 | I, E | New user (AC-18) | 200 with zeros, `hasAnyExpenses` false; friendly messages; no error |
| T-DASH-41 | I, E | Expenses only in earlier months | DASH-AC-04 behaviour |
| T-DASH-42 | E | Add, edit, delete then open dashboard (AC-17) | Updated values |
| T-DASH-43 | I | Category delete with reassignment, rename | Totals same; names updated (DASH-AC-10, 11) |
| T-DASH-44 | S | Other user's data present | No effect on figures (DASH-AC-09) |
| T-DASH-45 | S | Request without token or with bad token | 401 |
| T-DASH-46 | I | Concurrent expense creation while loading | Pie and totals agree (DASH-FR-10) |
| T-DASH-47 | I, E | Forced data error | Error with Retry; no zero dashboard (DASH-AC-12) |
| T-DASH-48 | E | Access token expired on open | Silent refresh; dashboard loads |
| T-DASH-49 | I | Response caching headers | Not cacheable |

### 13.5 Non-functional
| ID | Level | Scenario | Expected |
|---|---|---|---|
| T-DASH-50 | P | 5,000 expenses (AC-24) | Loads within 3 seconds |
| T-DASH-51 | E | 360 px, tablet, desktop (AC-22) | No horizontal scroll; charts resize |
| T-DASH-52 | E | Keyboard and contrast checks | Actions reachable; sufficient contrast |
| T-DASH-53 | E | Amount format on all items | INR, 2 decimals |

---

## 14. Traceability and Impact

| SRS item | Covered by |
|---|---|
| FR-05.1, 05.2 | DASH-FR-01, 02; T-DASH-01 to 04 |
| FR-05.3 | DASH-FR-03; T-DASH-01 |
| FR-05.4, Q-11 | DASH-FR-04; T-DASH-20 to 24 |
| FR-05.5, Q-12 | DASH-FR-05; T-DASH-30, 36 |
| FR-05.6, Q-12 | DASH-FR-06; T-DASH-33, 34, 36 |
| FR-05.7, Q-13 | DASH-FR-07; T-DASH-31, 32 |
| Q-14, A-3 | DASH-BR-01, 02; T-DASH-04, 05 |
| BR-09, AC-16 | T-DASH-02, 03 |
| BR-10, AC-17 | DASH-FR-09; T-DASH-42 |
| AC-18 | DASH-FR-11, 12; T-DASH-40, 41 |
| AC-15 | T-DASH-01 |
| AC-24, NFR-02 | T-DASH-50 |
| UC-09 | Section 4 |

**Impact on other documents.** C2 must provide the month window, sums, tie handling and recent selection exactly as stated here, and Reports (M5) reuses the same sums. The data model needs indexes on (user, expense date) and (user, category). Section 12 item 1 is confirmed and FR-05.7 in the SRS has been clarified.
