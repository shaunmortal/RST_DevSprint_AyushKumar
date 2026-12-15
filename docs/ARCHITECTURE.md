# Architecture

## System overview

```mermaid
flowchart LR
    subgraph Browser["Browser (React 19 + Vite)"]
        UI["Pages per role<br/>Admin · Examiner · Student"]
        Monitor["useExamMonitor<br/>visibility · focus · fullscreen · clipboard"]
        Face["useFaceMonitor<br/>AI face · phone checks (on device)"]
        Snap["useAiSnapshots<br/>webcam snapshot every 30 s (optional)"]
        Backup["Answer backup<br/>(localStorage)"]
    end

    subgraph Api["ASP.NET Core 10 Web API"]
        MW["Middleware<br/>errors → ProblemDetails · CORS · rate limit · JWT"]
        Ctrl["Controllers<br/>(thin, DTOs in/out)"]
        Svc["Services<br/>business rules"]
        Auto["AutoSubmitService<br/>(BackgroundService, every 5 s)"]
        Queue["Snapshot queue<br/>(bounded Channel, in memory)"]
        AiWorker["AiSnapshotWorker<br/>(BackgroundService)"]
        Db["AppDbContext<br/>(EF Core)"]
    end

    PG[("PostgreSQL")]
    Claude["Anthropic API<br/>(Claude)"]

    UI -- "HTTPS JSON + Bearer JWT" --> MW --> Ctrl --> Svc --> Db --> PG
    Monitor -- "activity events" --> MW
    Face -- "face / phone events" --> MW
    Snap -- "JPEG snapshot" --> MW
    Svc -- "queue" --> Queue --> AiWorker
    AiWorker -- "Messages API" --> Claude
    AiWorker -- "AiFlag events" --> Db
    Backup -. "re-sync after refresh / offline" .-> MW
    Auto --> Db
```

- **Frontend** (`frontend/`): a React single-page app. It only displays data and collects input; every rule is checked again on the server.
- **Backend** (`backend/`): a layered ASP.NET Core Web API. It owns authentication, authorization, scheduling, timing, evaluation and logging.
- **Database**: PostgreSQL, accessed only through Entity Framework Core. The schema is created by migrations (see [ER-DIAGRAM.md](ER-DIAGRAM.md)).

## Backend layers

| Layer         | Folder                       | Responsibility                                                                                                      |
| ------------- | ---------------------------- | ------------------------------------------------------------------------------------------------------------------- |
| Controllers   | `backend/Controllers`        | Routing, `[Authorize(Roles = ...)]`, model validation, HTTP status codes. No business logic.                        |
| DTOs          | `backend/Dtos`               | Request/response records with validation attributes. Entities are never returned directly.                          |
| Services      | `backend/Services`           | Business rules: ownership, scheduling, attempts, scoring, results, monitoring, dashboard.                           |
| Data access   | `backend/Data`               | `AppDbContext` (EF Core model, indexes, constraints) and `DbSeeder` (demo data).                                    |
| Models        | `backend/Models`             | EF Core entities and enums.                                                                                         |
| AI proctoring | `backend/AiProctoring`       | Optional AI webcam review: settings, upload rules, snapshot queue, worker and Claude client.                        |
| Security      | `backend/Security`           | JWT options and validation, role constants, current-user helpers, login rate limit.                                 |
| Errors        | `backend/Errors`             | `ApiException` and the central `IExceptionHandler` that turns errors into RFC 7807 ProblemDetails.                  |
| Configuration | `backend/Configuration`      | `.env` loading and Swagger setup.                                                                                   |
| Tests         | `tests/ExamSphere.Api.Tests` | xUnit tests: scoring, scheduling, camera clips, review priority, AI review rules, worker and Claude client, `.env`. |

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
- **Rate limiting**: the login endpoint allows 10 attempts per minute per IP address (429 after that); camera clip and
  AI review snapshot uploads are limited per user.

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

### 7. AI face and phone checks run on the device

For exams with `RequireCamera`, `useFaceMonitor` feeds the camera stream to a hidden `<video>` and runs two MediaPipe
models on it in the browser: the BlazeFace short-range face detector about once a second, and the EfficientDet-Lite0
object detector, limited to the "cell phone" class, every 2 seconds. Detecting on the device means no extra video is
uploaded, the server needs no GPU and its load does not grow with the number of students, and the checks keep running
while the connection is down: their events wait in the same retry queue as the other activity events.

- **Rules as pure functions.** `frontend/src/proctoring/faceRules.js` turns detections into events without any browser
  API, so it is unit tested with Node's built-in test runner. Each condition is an episode: it starts only after the
  condition has lasted (a missing face or a turned head about 4 seconds, two faces in 2 checks in a row, a phone with at
  least 50% confidence in 2 of the last 3 checks) and ends after 3 clean checks in a row. One event is sent per episode,
  when it starts, so a long absence is one event rather than one per second.
- **Head pose from the face keypoints.** Yaw and pitch come from BlazeFace's eye and nose keypoints, measured along
  the eye axis so that tilting the head sideways does not change them; no heavier face-mesh model is needed. The first 5
  confident, roughly frontal frames give the student's own baseline, so a webcam above or beside the screen is not
  "looking away". Looking up is not counted.
- **Loaded only when needed.** `@mediapipe/tasks-vision` is imported with `import()` only on camera exams, so other
  pages never download it; the WebAssembly runtime and the models come from jsDelivr and Google's model storage. The
  version is pinned exactly (`0.10.35`) because the runtime must match the JavaScript API, and because releases from
  1.0.0 on also send usage metrics to Google.
- **Failure is recorded, not enforced.** If the files cannot be loaded or a check throws, one `FaceCheckOff` event with
  the reason is recorded, the student sees "Face check unavailable" and the exam continues. A blocked download must
  never cost a student their exam.
- **Review priority on the server.** `IntegrityReview` is a pure static class that weighs an attempt's event counts
  (5 points: phone, second person, tampered page, AI review flag; 2: missing face, tab switch, full-screen exit,
  camera off, face check off; 1: looking away, focus loss, copy/cut/paste, right-click; 0: lost connection) into
  `None`, `Low` (from 1), `Medium` (from 5) or `High` (from 10), with the three event types that weighed most. The live
  monitor computes it on every read and never stores it, so the weights can change without a migration. Like every
  other signal, it never changes marks.

### 8. AI webcam review runs in a background queue

When `ANTHROPIC_API_KEY` is set, exams with `RequireCamera` also get an optional server-side review: the exam page
(`useAiSnapshots`) posts one 320 × 240 JPEG every 30 seconds to `POST /student/attempts/{id}/ai-snapshots`, and Claude
looks at it for a phone, another person, notes, another screen and similar.

- **Asynchronous on purpose.** A Claude call takes seconds. Holding the upload request open for it would keep a
  connection per student busy and let a slow AI service slow down the exam page. Instead, `AiSnapshotService` only
  checks the upload (own attempt, in progress, camera exam, size limit, JPEG signature, per-user rate limit), writes it
  to a bounded `System.Threading.Channels` queue with `TryWrite` and answers `202 Accepted`.
- **Bounded load.** `AiSnapshotWorker` (a `BackgroundService`) reads the queue with `Parallel.ForEachAsync`, at most
  `MaxConcurrentRequests` calls at a time, whatever the number of students. When the queue is full (`QueueCapacity`),
  the upload gets `503` with `Retry-After` and the snapshot is skipped: a stale snapshot has no value later, and memory
  stays bounded (at most 150 KB per queued snapshot).
- **One call, one verdict.** `ClaudeSnapshotClassifier` sends the image with the official Anthropic C# SDK: a fixed
  system prompt that treats any text in the picture as part of the scene, low effort, and a structured output JSON
  schema (`SnapshotVerdict.Schema`, `additionalProperties: false`), so the answer always parses into a record. A
  declined request is answered by the server-side refusal fallback (`fallbacks: "default"`); the verdict keeps the name
  of the model that actually answered. Token usage is logged for every call.
- **Pure rules decide what to record.** `AiFlagRules` (unit tested) records a flag only with medium or high confidence
  and builds the `AiFlag` details, cut to the 500-character column. The event time is when the snapshot arrived, not
  when the review finished, so it lines up with the camera clips. Each job opens its own DI scope and `AppDbContext`.
- **Failures cost one snapshot, never the exam.** A timeout (`RequestTimeoutSeconds`), a rate limit, a server error, a
  lost connection, a refusal or an unreadable answer skips that snapshot and is logged with the attempt id only, never
  the image or the key. The SDK already retries rate limits and server errors twice, so there is no retry loop. If the
  API rejects the key (401/403), one error is logged and the classifier stops calling the API until the next restart;
  the queue keeps draining without calls. On shutdown the worker stops and the queued snapshots are dropped.
- **Server-only evidence.** `AiFlag` events can only come from the worker: the activity endpoint refuses them, so a
  browser cannot forge or imitate an AI verdict. Snapshots are never written to disk or the database.

### 9. Editing rules that protect results

- Question options are updated **in place**, so saved answers keep pointing to the same option ids.
- A question used in an exam cannot be deleted or change its marks; once students attempted an exam with it, it cannot be edited.
- An exam cannot be edited, unpublished or deleted after the first attempt; a student who started cannot be unassigned.

## Design patterns used

| Pattern                          | Where                                                                                        |
| -------------------------------- | -------------------------------------------------------------------------------------------- |
| Layered architecture             | Controllers → Services → `AppDbContext`                                                      |
| Dependency injection             | All services, `TimeProvider`, `IPasswordHasher<User>`, options                               |
| DTO pattern                      | `backend/Dtos` (records), mapping in services                                                |
| Unit of work                     | `AppDbContext.SaveChangesAsync` per operation, explicit transactions for attempt changes     |
| Background worker                | `AutoSubmitService` (`PeriodicTimer`), `AiSnapshotWorker` (queue reader)                     |
| Producer/consumer queue          | Bounded `Channel<SnapshotJob>`: the upload writes, `AiSnapshotWorker` reads                  |
| Interface at a service boundary  | `ISnapshotClassifier`: Claude in production, a stub in the worker tests                      |
| Pessimistic + optimistic locking | `SELECT ... FOR UPDATE` plus the `xmin` row version on attempts                              |
| Centralized error handling       | `ApiExceptionHandler` (`IExceptionHandler`) → ProblemDetails                                 |
| Pure functions for rules         | `Scoring`, `ExamSchedule`, `IntegrityReview`, `AiFlagRules`, `faceRules.js` (no I/O, tested) |
| State machine                    | Face check episodes in `faceRules.js`: start after some time, end after 3 clean checks       |
| Lazy loading                     | MediaPipe loaded with `import()`, only on camera exams                                       |
| Injected clock                   | `TimeProvider` so time-based logic is testable                                               |
| React context + hooks            | `AuthProvider`/`useAuth`, `useApi`, `useExamMonitor`, `useFaceMonitor`, `useAiSnapshots`     |

## Security measures

- Passwords hashed with PBKDF2 (`PasswordHasher<User>`); hashes are never returned by the API.
- Same error message for unknown email and wrong password; login rate limit.
- JWT secret is read from the environment and must be at least 32 characters; the app refuses to start otherwise.
- No secrets in the repository: `.env` files are git-ignored; only `.env.example` templates are committed.
- EF Core parameterizes every query (the one raw SQL lock uses `FromSql` with an interpolated parameter, not string concatenation).
- CORS allows only the configured frontend origin.
- The optional `ANTHROPIC_API_KEY` is read from the environment like the other secrets and never logged. Webcam
  snapshots for the AI review are never stored, and text inside a snapshot is never treated as an instruction.
- HTTPS redirection and HSTS outside Development.

## Frontend structure

| Folder / file         | Purpose                                                                                              |
| --------------------- | ---------------------------------------------------------------------------------------------------- |
| `src/api/client.js`   | `fetch` wrapper: JWT header, JSON, ProblemDetails → readable errors, offline message                 |
| `src/auth/`           | `AuthProvider` (session restore via `/auth/me`) and `useAuth`                                        |
| `src/components/`     | Layout with role-based navigation, route guard, shared UI (badges, modal, alerts)                    |
| `src/hooks/`          | `useApi` data loading and exam hooks (monitoring, face checks, AI snapshots, answer sync, countdown) |
| `src/proctoring/`     | AI face and phone checks: the MediaPipe loader, pure rules (`faceRules.js`) and tests                |
| `src/pages/`          | One page per screen; sub-components in `pages/admin`, `pages/exams`, `pages/student`                 |
| `src/utils/format.js` | UTC ↔ local time conversion and number formatting                                                    |

The route guard only improves the user experience; hiding a page is never relied on for security because every API
endpoint checks the role and ownership itself.

## Technical choices

| Choice                                              | Reason                                                                          |
| --------------------------------------------------- | ------------------------------------------------------------------------------- |
| .NET 10 + ASP.NET Core Web API                      | Required stack; long-term-support release                                       |
| PostgreSQL + Npgsql EF Core                         | Required database family; `timestamptz`, row locks and `xmin` row versions      |
| JWT bearer                                          | Stateless API authentication, as required                                       |
| React + Vite                                        | Fast development build; `REACT_APP_*` variables kept via Vite `envPrefix`       |
| Plain CSS design system                             | No UI framework needed; small bundle                                            |
| Oxlint + Prettier, .NET analyzers + `dotnet format` | Enforced in CI on every pull request                                            |
| MediaPipe Tasks Vision, pinned to `0.10.35`         | Runs in the browser: no server GPU, no extra uploads, no usage metrics          |
| Node's built-in test runner                         | Tests the pure face check rules with no extra dependency                        |
| Anthropic C# SDK, Claude Opus 5.5 by default        | Official client: typed requests, structured output, retries; model is a setting |
