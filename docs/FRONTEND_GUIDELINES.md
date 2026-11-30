# EduScope — Frontend Architecture & UI Guidelines

## 1. Frontend Principles

EduScope uses an **ASP.NET Core MVC Razor + Modern TypeScript Modules** architecture.
- **Server Responsibilities**: Razor layouts handle initial HTML shell, routing, authenticated user state, anti-forgery tokens, and high-level page scaffolding.
- **Client Responsibilities**: TypeScript modules orchestrate rich client-side interactivity, asynchronous data fetching via `/api/v1/`, dynamic tables, modals, rubric tree editing, autosave, and responsive view switching.
- **No Heavy SPA Framework Overhead**: Avoids heavy full-SPA setup while retaining the responsiveness, speed, and polish of an interactive single-page app.

---

## 2. Design System Tokens & Classes

Preserved directly from the approved prototype:

```css
:root {
  --ink: #18263e;
  --muted: #6c7890;
  --line: #e7ebf2;
  --nav: #12233d;
  --nav2: #1d3455;
  --blue: #2863e6;
  --blue2: #ebf1ff;
  --white: #fff;
  --bg: #f5f7fb;
  --green: #16866a;
  --amber: #b67812;
  --red: #bf4351;
  --purple: #7556b7;
  --radius: 15px;
  --shadow: 0 5px 25px rgba(28,51,93,.055);
}
```

### Core UI Components:
1. **Sidebar Navigation (`.sidebar`)**: Sticky, dark navy background, collapsible on mobile, brand emblem, active menu state with accent bar, notification badges.
2. **Topbar Header (`.topbar`)**: School and branch name, active session, mobile toggle button, notifications counter, role switcher (for dev/demo mode).
3. **Metric Cards (`.card.metric`)**: High-contrast KPI display with icon (`.mi`), label (`.k`), value (`.v`), and description (`.sub`).
4. **Data Tables (`.tbl`)**: Borderless, padded rows, hover highlights, formatted status tags (`.tag.green`, `.tag.blue`, `.tag.amber`, `.tag.red`).
5. **Interactive Rubric Tree (`.rubric-row`, `.rubric-child`)**: Indented tree display for criteria hierarchy, rating buttons (1–5), Yes/No chips, live score calculation.
6. **Modal Overlays (`.modal-cover`, `.modal`)**: Accessible dialogs with animated entry, scrollable body, and distinct action footers.
7. **Mobile Simulation & Phone Preview**: Built-in phone preview frame mode for simulating coordinator handheld field use.

---

## 3. TypeScript Architecture

The frontend TypeScript code is structured inside `src/EduScope.Web/TypeScript/`:

```
TypeScript/
├── api/
│   ├── apiClient.ts         # Central typed fetch client with error handling & CSRF
│   ├── authApi.ts
│   ├── tasksApi.ts
│   ├── assessmentsApi.ts
│   ├── templatesApi.ts
│   └── reportsApi.ts
├── components/
│   ├── modal.ts             # Dynamic modal lifecycle manager
│   ├── toast.ts             # Non-intrusive toast notification system
│   ├── dataTable.ts         # Searchable, filterable client table
│   └── rubricScorer.ts      # Rubric scoring & real-time calculation engine
├── modules/
│   ├── overview.ts
│   ├── myTasks.ts
│   ├── planner.ts
│   ├── assessmentExecution.ts
│   ├── templateBuilder.ts
│   ├── reviews.ts
│   └── reports.ts
└── main.ts                  # Application entry point, global event delegation
```

---

## 4. Autosave & Resilience
- Assessment execution forms automatically save drafts to `/api/v1/assessments/draft` every 15 seconds of inactivity after user input.
- Input changes reflect immediately in the UI score summary.
- If a network error occurs, the user is notified with an inline alert without losing entered data.

---

## 5. Form Binding & Event Handling Standards

### A. Boolean Checkbox Binding
- HTML forms do NOT submit anything when a checkbox is unchecked.
- To prevent DTO defaults from silently preserving `true`:
  1. Add a hidden fallback input directly preceding the checkbox: `<input type="hidden" name="IsActive" value="false" />`.
  2. In C# MVC controllers, explicitly parse `Request.Form.ContainsKey(name)` and split on commas (e.g. `raw.Split(',').Any(v => v.Equals("true", StringComparison.OrdinalIgnoreCase))`).
  3. Ensure DTO properties do not force `= true` defaults on update request models.

### B. Event Delegation & Request Deduplication
- For interactive calculation forms (such as rubric previews), avoid attaching duplicate `change` and `input` listeners to each input element.
- Bind a single delegated listener to the parent container (`#preview-form`):
  - Listen for `change` on discrete controls (radio buttons, checkboxes, `<select>`).
  - Listen for `input` on continuous inputs (text, number, textarea) debounced with `setTimeout` (250ms).
- Cancel in-flight HTTP requests using `AbortController` and tag requests with a sequence counter (`currentCalculationId`) to discard stale responses.
