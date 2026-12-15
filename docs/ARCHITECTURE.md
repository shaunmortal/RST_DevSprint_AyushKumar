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
    end

    PG[("PostgreSQL")]

    UI -- "HTTPS JSON + Bearer JWT" --> MW --> Ctrl --> Svc --> Db --> PG
    Monitor -- "activity events" --> MW
    Backup -. "re-sync after refresh / offline" .-> MW
    Auto --> Db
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
| Security      | `backend/Security`           | JWT options and validation, role constants, current-user helpers, configurable rate limits.        |
| Errors        | `backend/Errors`             | `ApiException` and the central `IExceptionHandler` that turns errors into RFC 7807 ProblemDetails. |
| Configuration | `backend/Configuration`      | `.env` loading and Swagger setup.                                                                  |
| Diagnostics   | `backend/Diagnostics`        | Health checks for a load balancer or container platform, one structured log line per request.      |
| Tests         | `tests/ExamSphere.Api.Tests` | xUnit unit tests for the pure rules, and integration tests that run the API against PostgreSQL.    |

All services are registered with **dependency injection** in `Program.cs` (scoped per request). Every database call is
**asynchronous** and receives the request's `CancellationToken`.

## Request pipeline

`UseSecurityHeaders` → `RequestLoggingMiddleware` → `UseExceptionHandler` → `UseStatusCodePages` → (Development:
Swagger) → `UseCors` → `UseAuthentication` → `UseAuthorization` → `UseRateLimiter` → controllers and health endpoints.
The request log sits outside the exception handler so it records the final status code of errors too, and the rate
limiter runs after authentication so it can count requests per student.

- **Authentication**: JWT bearer tokens (HMAC-SHA256, 8-hour lifetime, issuer and audience checked). On every request
  the token is also checked against the database, so a **deactivated user or a changed role is rejected immediately**,
  even with a token that has not expired yet. A login with an unknown email still verifies a password hash, so it
  takes as long as a wrong password and response times do not reveal which emails have an account.
- **Authorization**: role-based (`Admin`, `Examiner`, `Student`) on every controller, plus **ownership checks in the
  services** (an examiner only sees and edits their own questions and exams; a student only their own attempts).
  Objects owned by someone else return **404**, so their existence is not revealed. Every exam belongs to an examiner,
  because its questions come from that examiner's bank: an admin creating an exam names the examiner it is for.
- **Validation**: data annotations on DTOs (automatic 400 with field errors) plus business validation in services.
  Enums are accepted only as the names they define (`Configuration/EnumSetup.cs`): a number or a combined name such as
  `"Cut, Paste"` is a 400, so a value without a name can never be stored.
- **Errors**: one handler maps `ApiException` (400/401/403/404/409/422), concurrency conflicts and PostgreSQL unique or
  foreign-key violations (409) to ProblemDetails. Unexpected errors are logged and return a generic 500 without internals.
  `UseStatusCodePages` turns empty error responses (401, 403, unknown routes) into ProblemDetails as well, so every
  error carries a `traceId`.
- **Rate limiting**: per-minute limits from `RateLimitOptions` (the `RateLimits` configuration section, validated at
  startup): login per IP address (default 10), answer saves (120), activity events (60) and camera clips (12) per student.
  The defaults are far above what the exam page sends. A refused request gets 429 ProblemDetails with `Retry-After`.

## Key design decisions

### 1. The server clock is the only clock

The browser's clock can be wrong or changed by the student, so it is never trusted:

- An exam can only be **started** between `StartAtUtc` and `EndAtUtc` (checked in `AttemptService`).
- The attempt **deadline is stored** when it starts: `min(start + duration, exam end)` (`ExamSchedule.AttemptDeadline`).
- Every save and submit checks the deadline again on the server.
- The React countdown uses `serverNowUtc` from the API to correct for a wrong device clock. Time since the last server
  timestamp is the larger of the monotonic clock (`performance.now()`) and the device clock, so setting the device
  clock back mid-exam cannot add time, and a laptop sleep still counts. It is **display only**: when it reaches zero the
  page first asks the server for its time (resuming the attempt), so a device clock set forward cannot end an attempt
  early; with time left the countdown is corrected and carries on.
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
that is already in progress simply resumes it. When two tabs start it at the same moment, the unique index refuses the
second insert and that request resumes the attempt the first one created, so both tabs get the same attempt.

**When the internet drops**, the student keeps answering. A banner shows how long the connection has been down and how
many answers are waiting on the device, and says plainly that the timer keeps running and only answers that reach the
server before the end time count. While answers are unsent, the browser asks before the tab is closed or refreshed. When
the connection returns the waiting answers are sent and a "connection restored" message appears; the outage is
recorded as a `ConnectionLost` review signal with its length. If time runs out first, the student is told how many
answers that had not reached the server could not be counted. The timer is **never paused** for an outage: a pause would let a student gain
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
The server checks the owner, the content type, the size and per-attempt caps, and stores clips in PostgreSQL. Clips
are accepted only for exams that require the camera; a full attempt gets 422 (the attempt may still be running) while
409 means the attempt is closed. Examiners watch clips from the live monitor, which also flags students with no recent
video by comparing the server's receive time of the last clip with the server time of the response, so neither
device clock matters. If the camera stops, the paper locks
until it is back and a `CameraOff` event is recorded. Clips are review evidence only and never change marks.

**Watermark, tamper guard and printing.** A faint watermark with the student's name, email and attempt number covers
the paper, so a phone photo of the screen shows whose paper it was. `useTamperGuard` watches the page with a
`MutationObserver` plus a check every 2 seconds that also verifies the lock's blurred backdrop and the watermark text:
if the watermark is removed or hidden, or the paper lock is removed or hidden in DevTools while the
paper should be locked, the exam is replaced by a "Paper tampered" screen, a `PaperTampered` event is recorded and the
student reloads the original paper. Text selection is disabled on the paper, and printing shows only a notice. None of
this can stop a determined student with a second device; it raises the effort and leaves evidence.

### 7. Editing rules that protect results

- Question options are updated **in place**, so saved answers keep pointing to the same option ids.
- A question used in an exam cannot be deleted or change its marks; once students attempted an exam with it, it cannot be edited.
- An exam cannot be edited, unpublished or deleted after the first attempt; a student who started cannot be unassigned.

### 8. Tested against a real database

Besides the unit tests for the pure rules, `tests/ExamSphere.Api.Tests/Integration` runs the real API in memory
(`WebApplicationFactory<Program>`) and calls it over HTTP like the frontend does. Each test run creates its own
PostgreSQL database (`examsphere_it_<random>`); the migrations build it, the demo users are seeded, and it is dropped
at the end. PostgreSQL is used instead of an in-memory provider because the rules depend on it: row locks, the `xmin`
row version, unique indexes and `timestamptz`. The server's `TimeProvider` is replaced by a clock the tests set, so a
10:00-11:00 exam runs in seconds. Only `GetUtcNow` is replaced, so the auto-submit timer still ticks in real time, and
tokens are still issued on the real clock because JwtBearer checks their lifetime against it. Each test creates its
own subject, questions and exam through the API, and the tests run one at a time because they share the clock.

## Design patterns used

| Pattern                          | Where                                                                                    |
| -------------------------------- | ---------------------------------------------------------------------------------------- |
| Layered architecture             | Controllers → Services → `AppDbContext`                                                  |
| Dependency injection             | All services, `TimeProvider`, `IPasswordHasher<User>`, options                           |
| DTO pattern                      | `backend/Dtos` (records), mapping in services                                            |
| Unit of work                     | `AppDbContext.SaveChangesAsync` per operation, explicit transactions for attempt changes |
| Background worker                | `AutoSubmitService` (`BackgroundService` + `PeriodicTimer`)                              |
| Pessimistic + optimistic locking | `SELECT ... FOR UPDATE` plus the `xmin` row version on attempts                          |
| Centralized error handling       | `ApiExceptionHandler` (`IExceptionHandler`) → ProblemDetails                             |
| Pure functions for rules         | `Scoring`, `ExamSchedule` (no database, unit tested)                                     |
| Injected clock                   | `TimeProvider`; the integration tests swap in a clock they can set                       |
| React context + hooks            | `AuthProvider`/`useAuth`, `useApi`, `useExamMonitor`                                     |

## Security measures

- Passwords hashed with PBKDF2 (`PasswordHasher<User>`); hashes are never returned by the API.
- Same error message for unknown email and wrong password; rate limits on login (per IP) and on the endpoints an exam
  page calls repeatedly (per student).
- JWT secret is read from the environment and must be at least 32 characters; the app refuses to start otherwise.
- No secrets in the repository: `.env` files are git-ignored; only `.env.example` templates are committed.
- EF Core parameterizes every query (the one raw SQL lock uses `FromSql` with an interpolated parameter, not string concatenation).
- CORS allows only the configured frontend origin.
- Security headers on every response, error responses included (`SecurityHeaders`): `X-Content-Type-Options: nosniff`,
  `X-Frame-Options: DENY` and `Referrer-Policy: no-referrer`. Responses under `/api` also get
  `Content-Security-Policy: default-src 'none'; frame-ancestors 'none'`, which a JSON API never needs to relax; Swagger UI
  is outside `/api`, so its scripts and styles still load.
- HTTPS redirection and HSTS outside Development.

## Operations

- **Health checks**: `GET /health/live` answers as long as the process runs; `GET /health/ready` also opens a database
  connection (`DatabaseHealthCheck`, 3-second timeout) and returns `503` while PostgreSQL is unreachable. A load
  balancer should send traffic by readiness and restart by liveness, so a database outage does not restart every
  instance. Both are anonymous and never rate limited, and the body holds only statuses and durations.
- **Request log**: `RequestLoggingMiddleware` writes one structured line per request with a `LoggerMessage`
  source-generated method: method, path, status code, elapsed milliseconds, user id (or `anonymous`) and trace id, e.g.
  `HTTP GET /api/users/99999 responded 404 in 38.1 ms (user 1, trace 00-6196a2aa...-00)`. The trace id is the `traceId`
  of the ProblemDetails body, so an error a user reports can be found in the log. Health probes are not logged, and
  EF Core's per-query SQL lines are turned down to warnings in `appsettings.json`.
- **Load test**: `benchmarks/ExamSphere.LoadTest` drives a whole exam for N students at once through the public API
  and times the auto-submit of abandoned attempts. Results, bottlenecks and production notes are in
  [BENCHMARKS.md](BENCHMARKS.md).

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
