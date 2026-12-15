# Architecture

## System overview

```mermaid
flowchart LR
    subgraph Browser["Browser (React 19 + Vite)"]
        UI["Pages per role<br/>Admin · Examiner · Student"]
        Monitor["useExamMonitor<br/>visibility · focus · fullscreen · clipboard"]
        Backup["Answer backup<br/>(localStorage)"]
    end

    subgraph Api["ASP.NET Core 10 Web API"]
        MW["Middleware<br/>errors → ProblemDetails · CORS · rate limit · JWT"]
        Ctrl["Controllers<br/>(thin, DTOs in/out)"]
        Svc["Services<br/>business rules"]
        Auto["AutoSubmitService<br/>(BackgroundService, every 5 s)"]
        Db["AppDbContext<br/>(EF Core)"]
        Hub["MonitorHub (SignalR)<br/>change signals · examiner messages"]
    end

    PG[("PostgreSQL")]

    UI -- "HTTPS JSON + Bearer JWT" --> MW --> Ctrl --> Svc --> Db --> PG
    Monitor -- "activity events" --> MW
    Backup -. "re-sync after refresh / offline" .-> MW
    Auto --> Db
    Svc -- "after commit" --> Hub
    Hub -. "WebSocket" .-> UI
```

- **Frontend** (`frontend/`): a React single-page app. It only displays data and collects input; every rule is checked again on the server.
- **Backend** (`backend/`): a layered ASP.NET Core Web API. It owns authentication, authorization, scheduling, timing, evaluation and logging.
- **Database**: PostgreSQL, accessed only through Entity Framework Core. The schema is created by migrations (see [ER-DIAGRAM.md](ER-DIAGRAM.md)).

## Backend layers

| Layer         | Folder                       | Responsibility                                                                                     |
| ------------- | ---------------------------- | -------------------------------------------------------------------------------------------------- |
| Controllers   | `backend/Controllers`        | Routing, `[Authorize(Roles = ...)]`, model validation, HTTP status codes. No business logic.       |
| DTOs          | `backend/Dtos`               | Request/response records with validation attributes. Entities are never returned directly.         |
| Services      | `backend/Services`           | Business rules: ownership, scheduling, attempts, scoring, results, monitoring, dashboard.          |
| Data access   | `backend/Data`               | `AppDbContext` (EF Core model, indexes, constraints) and `DbSeeder` (demo data).                   |
| Models        | `backend/Models`             | EF Core entities and enums.                                                                        |
| Security      | `backend/Security`           | JWT options and validation, role constants, current-user helpers, login rate limit.                |
| Errors        | `backend/Errors`             | `ApiException` and the central `IExceptionHandler` that turns errors into RFC 7807 ProblemDetails. |
| Hubs          | `backend/Hubs`               | SignalR hub of the live monitor: who may listen to which exam or attempt.                          |
| Configuration | `backend/Configuration`      | `.env` loading and Swagger setup.                                                                  |
| Tests         | `tests/ExamSphere.Api.Tests` | xUnit tests for the pure rules (scoring, scheduling, `.env` parsing).                              |

All services are registered with **dependency injection** in `Program.cs` (scoped per request). Every database call is
**asynchronous** and receives the request's `CancellationToken`.

## Request pipeline

`UseExceptionHandler` → (Development: Swagger) → `UseCors` → `UseRateLimiter` → `UseAuthentication` → `UseAuthorization` → controllers.

- **Authentication**: JWT bearer tokens (HMAC-SHA256, 8-hour lifetime, issuer and audience checked). On every request
  the token is also checked against the database, so a **deactivated user or a changed role is rejected immediately**,
  even with a token that has not expired yet.
- **Authorization**: role-based (`Admin`, `Examiner`, `Student`) on every controller, plus **ownership checks in the
  services** (an examiner only sees and edits their own questions and exams; a student only their own attempts).
  Objects owned by someone else return **404**, so their existence is not revealed.
- **Validation**: data annotations on DTOs (automatic 400 with field errors) plus business validation in services.
- **Errors**: one handler maps `ApiException` (400/401/403/404/409), concurrency conflicts and PostgreSQL unique or
  foreign-key violations (409) to ProblemDetails. Unexpected errors are logged and return a generic 500 without internals.
- **Rate limiting**: the login endpoint allows 10 attempts per minute per IP address (429 after that); camera clip
  uploads and examiner actions (warn, end exam) are limited per user.

## Key design decisions

### 1. The server clock is the only clock

The browser's clock can be wrong or changed by the student, so it is never trusted:

- An exam can only be **started** between `StartAtUtc` and `EndAtUtc` (checked in `AttemptService`).
- The attempt **deadline is stored** when it starts: `min(start + duration, exam end)` (`ExamSchedule.AttemptDeadline`).
- Every save and submit checks the deadline again on the server.
- The React countdown uses `serverNowUtc` from the API to correct for a wrong device clock. Time since the last server
  timestamp is the larger of the monotonic clock (`performance.now()`) and the device clock, so setting the device
  clock back mid-exam cannot add time, and a laptop sleep still counts. It is **display only**.
- An examiner edit, unpublish or delete locks the exam row (`FOR UPDATE`), and a student start holds a shared lock
  (`FOR SHARE`) from its window check to its insert. An edit made at the same moment as a start therefore waits for it
  and then sees the attempt (the exam is frozen), or the start waits and reads the new window. No student can keep a
  deadline from a window that was changed under them.

### 2. Automatic submission without the browser

`AutoSubmitService` is a `BackgroundService` that runs every 5 seconds and finalizes every in-progress attempt whose
deadline has passed. A student who closes the tab, loses the network or refreshes still gets the attempt submitted at
exactly `DeadlineUtc`, and unanswered questions are scored as zero. If a request reaches the API after the deadline but
before the next tick, the attempt is finalized immediately on that request.

### 3. No double submission, no double result

Saving an answer, a manual submit and the automatic submit can happen at the same moment. Each of them opens a
transaction and locks the attempt row first (`SELECT ... FOR UPDATE` in `AttemptFinalizer.LockAsync`), then re-checks
the status. So the operations run one after another, and a submitted attempt can never be changed again. As extra safety
nets, `ExamAttempts` has a row-version (`xmin`) concurrency token, `ExamResults.AttemptId` is unique and
`(ExaminationId, StudentId)` is unique, so a student has exactly one attempt and one result per exam.

### 4. Answers are saved continuously and survive refresh

Each answer is written to `localStorage` first and then sent to the API in small batches. After a refresh or a network
drop, the exam page loads the server copy and re-sends anything still pending, so no answer is lost. Starting an exam
that is already in progress simply resumes it.

**When the internet drops**, the student keeps answering. A banner shows how long the connection has been down and how
many answers are waiting on the device, and says plainly that the timer keeps running and only answers that reach the
server before the end time count. While answers are unsent, the browser asks before the tab is closed or refreshed. When
the connection returns the waiting answers are sent and a "connection restored" message appears; the outage is
recorded as a `ConnectionLost` review signal with its length. If time runs out first, the student is told how many
offline answers could not be counted. The timer is **never paused** for an outage: a pause would let a student gain
time by pulling the network cable, and answers that arrive after the deadline cannot be proven to have been chosen
before it. This keeps the rule that nobody gets time past the exam end.

### 5. Correct answers never leave the server for students

Students only get `AttemptDto` / `AttemptOptionDto`, which have no `IsCorrect` field. The question bank endpoints are
restricted to admins and examiners.

### 6. Browser monitoring is a review signal, not proof

Tab switches (Page Visibility API), focus loss (blur/focus), full-screen exits (Fullscreen API) and
copy/cut/paste/right-click are recorded with the warning shown to the student, the server time and the browser time.
Short tab switches (under 2 seconds) are ignored to reduce noise. These events **never change marks** and the app does
not claim to prevent cheating; examiners see them in the live monitor, the activity log and the dashboard.

**Paper lock and compulsory full screen.** As a deterrent, `usePaperLock` blurs the whole exam behind a blocking
modal `<dialog>` as soon as the student leaves it: another tab or app, or the window losing focus for more than 0.7
seconds. Full screen is compulsory: the paper stays locked whenever full screen is off, including right after a refresh,
and a browser without the Fullscreen API cannot start an exam. The dialog cannot be dismissed with Esc; it lists what is
missing (full screen, camera) and its button returns the student, re-entering full screen inside the click as browsers
require. While it is open the page behind it is inert, so the questions can neither be read nor answered. The timer and
autosave keep running, and time-up still submits the exam. A student whose camera or browser cannot be fixed can still
submit from the dialog.

**Webcam recording (per exam).** When an exam has `RequireCamera`, the student must allow the camera before the attempt
starts (so no time is lost) and consent to the recording. During the exam `useCameraRecorder` records the webcam (video
only, about 320x240 at 120 kbit/s) with `MediaRecorder` in back-to-back clips of about 30 seconds. Each clip is a
complete playable file uploaded as soon as it ends to `POST /api/student/attempts/{id}/camera-clips`, so a lost
connection or a closed tab costs at most one clip; clips recorded offline wait in memory (bounded) and are sent later.
The server checks the owner, the content type, the size and per-attempt caps, and stores clips in PostgreSQL. Examiners
watch them from the live monitor, which also flags students with no recent video. If the camera stops, the paper locks
until it is back and a `CameraOff` event is recorded. Clips are review evidence only and never change marks.

**Watermark, tamper guard and printing.** A faint watermark with the student's name, email and attempt number covers
the paper, so a phone photo of the screen shows whose paper it was. `useTamperGuard` watches the page with a
`MutationObserver`: if the watermark is removed or hidden, or the paper lock is removed or hidden in DevTools while the
paper should be locked, the exam is replaced by a "Paper tampered" screen, a `PaperTampered` event is recorded and the
student reloads the original paper. Text selection is disabled on the paper, and printing shows only a notice. None of
this can stop a determined student with a second device; it raises the effort and leaves evidence.

### 7. Editing rules that protect results

- Question options are updated **in place**, so saved answers keep pointing to the same option ids.
- A question used in an exam cannot be deleted or change its marks; once students attempted an exam with it, it cannot be edited.
- An exam cannot be edited, unpublished or deleted after the first attempt; a student who started cannot be unassigned.

### 8. Live monitor: the hub signals, the REST API answers

The live monitor updates as soon as something changes, over SignalR (`/hubs/monitor`). The hub carries **signals, not
data**: after an attempt starts, answers are saved, an event or camera clip arrives, or an attempt is submitted,
auto-submitted, warned or ended, `MonitorNotifier` sends `MonitorChanged(examId)` to the examiners watching that exam,
and the page re-reads `GET /api/monitoring/exams/{examId}`.

- **One source of truth.** Rows are built by one query with one set of ownership rules; the hub never repeats them,
  and nothing about students travels over it.
- **Who may listen.** The browser cannot send headers on a WebSocket, so the JWT comes in the `access_token` query
  string, accepted on the hub path only. `WatchExam` (examiners and admins) checks `ExamAccess.VisibleTo`;
  `JoinAttempt` (students) checks that the attempt is the caller's. Each joins a SignalR group of that exam or attempt;
  anything else is refused with a `HubException`. The connection closes when the token expires.
- **The request never waits for the push.** Signals are sent after the transaction commits, and a failed send is
  logged, never returned as an error: the data is already saved and the page catches up anyway.
- **Bounded load.** Saves, events and clips signal at most once every 3 seconds per attempt (`SignalThrottle`: the first
  change at once, the last one at the end of the window). The page re-reads at most once a second with one request in
  flight, after every (re)connect, and every 30 seconds as a fallback when the connection is down.
- **Examiner actions.** A warning is a timeline entry (`ExaminerWarning`, with the examiner's id) pushed to the
  student's attempt group, where it covers the paper until the student presses OK. Ending an attempt takes the same
  row lock as a submit, marks the saved answers through `AttemptFinalizer` and sets `EndedByExaminer`; the reason is
  kept in an `ExaminerEndedAttempt` entry, pushed to the student, sent again if their page reconnects later, and
  returned by any later save or submit.
- **Limit.** SignalR groups live in one API process. With several instances behind a load balancer, add a backplane
  (Redis or Azure SignalR Service); polling still works without one.

## Design patterns used

| Pattern                          | Where                                                                                    |
| -------------------------------- | ---------------------------------------------------------------------------------------- |
| Layered architecture             | Controllers → Services → `AppDbContext`                                                  |
| Dependency injection             | All services, `TimeProvider`, `IPasswordHasher<User>`, options                           |
| DTO pattern                      | `backend/Dtos` (records), mapping in services                                            |
| Unit of work                     | `AppDbContext.SaveChangesAsync` per operation, explicit transactions for attempt changes |
| Background worker                | `AutoSubmitService` (`BackgroundService` + `PeriodicTimer`)                              |
| Publish/subscribe                | SignalR groups per exam and per attempt (`MonitorHub`, `MonitorNotifier`)                |
| Pessimistic + optimistic locking | `SELECT ... FOR UPDATE` plus the `xmin` row version on attempts                          |
| Centralized error handling       | `ApiExceptionHandler` (`IExceptionHandler`) → ProblemDetails                             |
| Pure functions for rules         | `Scoring`, `ExamSchedule` (no database, unit tested)                                     |
| Throttle (first and last change) | `SignalThrottle.Next`, unit tested with an injected clock                                |
| Injected clock                   | `TimeProvider` so time-based logic is testable                                           |
| React context + hooks            | `AuthProvider`/`useAuth`, `useApi`, `useExamMonitor`                                     |

## Security measures

- Passwords hashed with PBKDF2 (`PasswordHasher<User>`); hashes are never returned by the API.
- Same error message for unknown email and wrong password; login rate limit.
- JWT secret is read from the environment and must be at least 32 characters; the app refuses to start otherwise.
- No secrets in the repository: `.env` files are git-ignored; only `.env.example` templates are committed.
- EF Core parameterizes every query (the one raw SQL lock uses `FromSql` with an interpolated parameter, not string concatenation).
- CORS allows only the configured frontend origin.
- A token in the URL is accepted on the SignalR hub path only; every other endpoint needs the `Authorization` header.
- Students cannot post the examiner's event types (or undefined ones) as activity; those are written by the server.
- HTTPS redirection and HSTS outside Development.

## Frontend structure

| Folder / file         | Purpose                                                                                |
| --------------------- | -------------------------------------------------------------------------------------- |
| `src/api/client.js`   | `fetch` wrapper: JWT header, JSON, ProblemDetails → readable errors, offline message   |
| `src/auth/`           | `AuthProvider` (session restore via `/auth/me`) and `useAuth`                          |
| `src/components/`     | Layout with role-based navigation, route guard, shared UI (badges, modal, alerts)      |
| `src/hooks/`          | `useApi` data loading and the exam-specific hooks (monitoring, answer sync, countdown) |
| `src/pages/`          | One page per screen; sub-components in `pages/admin`, `pages/exams`, `pages/student`   |
| `src/utils/format.js` | UTC ↔ local time conversion and number formatting                                      |

The route guard only improves the user experience; hiding a page is never relied on for security because every API
endpoint checks the role and ownership itself.

## Technical choices

| Choice                                              | Reason                                                                     |
| --------------------------------------------------- | -------------------------------------------------------------------------- |
| .NET 10 + ASP.NET Core Web API                      | Required stack; long-term-support release                                  |
| PostgreSQL + Npgsql EF Core                         | Required database family; `timestamptz`, row locks and `xmin` row versions |
| JWT bearer                                          | Stateless API authentication, as required                                  |
| React + Vite                                        | Fast development build; `REACT_APP_*` variables kept via Vite `envPrefix`  |
| Plain CSS design system                             | No UI framework needed; small bundle                                       |
| Oxlint + Prettier, .NET analyzers + `dotnet format` | Enforced in CI on every pull request                                       |
