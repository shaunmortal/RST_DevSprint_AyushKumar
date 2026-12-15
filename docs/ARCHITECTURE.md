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
        Hub["MonitorHub (SignalR)<br/>change signals · examiner messages"]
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
    AiWorker -- "after save" --> Hub
    Backup -. "re-sync after refresh / offline" .-> MW
    Auto --> Db
    Svc -- "after commit" --> Hub
    Hub -. "WebSocket" .-> UI
```

- **Frontend** (`frontend/`): a React single-page app. It only displays data and collects input; every rule is checked again on the server.
- **Backend** (`backend/`): a layered ASP.NET Core Web API. It owns authentication, authorization, scheduling, timing, evaluation and logging.
- **Database**: PostgreSQL, accessed only through Entity Framework Core. The schema is created by migrations (see [ER-DIAGRAM.md](ER-DIAGRAM.md)).

## Backend layers

| Layer         | Folder                     | Responsibility                                                                                                                    |
| ------------- | -------------------------- | --------------------------------------------------------------------------------------------------------------------------------- |
| Controllers   | `backend/Controllers`      | Routing, `[Authorize(Roles = ...)]`, model validation, HTTP status codes. No business logic.                                      |
| DTOs          | `backend/Dtos`             | Request/response records with validation attributes. Entities are never returned directly.                                        |
| Services      | `backend/Services`         | Business rules: ownership, scheduling, attempts, scoring, results, monitoring, dashboard.                                         |
| Data access   | `backend/Data`             | `AppDbContext` (EF Core model, indexes, constraints) and `DbSeeder` (demo data).                                                  |
| Models        | `backend/Models`           | EF Core entities and enums.                                                                                                       |
| AI proctoring | `backend/AiProctoring`     | Optional AI webcam review: settings, upload rules, snapshot queue, worker and Claude client.                                      |
| Security      | `backend/Security`         | JWT options and validation, role constants, current-user helpers, configurable rate limits.                                       |
| Errors        | `backend/Errors`           | `ApiException` and the central `IExceptionHandler` that turns errors into RFC 7807 ProblemDetails.                                |
| Hubs          | `backend/Hubs`             | SignalR hub of the live monitor: who may listen to which exam or attempt.                                                         |
| Configuration | `backend/Configuration`    | `.env` loading and Swagger setup.                                                                                                 |
| Diagnostics   | `backend/Diagnostics`      | Health checks for a load balancer or container platform, one structured log line per request.                                     |
| Tests         | `tests/Invigilo.Api.Tests` | Unit tests for the pure rules, the AI review worker and Claude client, and integration tests that run the API against PostgreSQL. |

All services are registered with **dependency injection** in `Program.cs` (scoped per request). Every database call is
**asynchronous** and receives the request's `CancellationToken`.

## Request pipeline

`UseSecurityHeaders` → `RequestLoggingMiddleware` → `UseExceptionHandler` → `UseStatusCodePages` → (Development:
Swagger) → `UseCors` → `UseAuthentication` → `UseAuthorization` → `UseRateLimiter` → controllers, health endpoints and the live monitor hub.
The request log sits outside the exception handler so it records the final status code of errors too, and the rate
limiter runs after authentication so it can count requests per logged-in user.

- **Authentication**: JWT bearer tokens (HMAC-SHA256, 8-hour lifetime, issuer and audience checked). On every request
  the token is also checked against the database, so a token is **rejected immediately once the user is deactivated or
  gets a new role or password**, even if it has not expired yet. A login with an unknown email still verifies a password hash, so it
  takes as long as a wrong password and response times do not reveal which emails have an account. Users change their own
  password with the current one; the update only replaces the hash that was checked, so it cannot undo a reset made by
  an administrator at the same moment.
- **Authorization**: role-based (`Admin`, `Examiner`, `Student`) on every controller, plus **ownership checks in the
  services** (an examiner only sees and edits their own questions and exams; a student only their own attempts).
  Objects owned by someone else return **404**, so their existence is not revealed. Every exam belongs to an examiner,
  because its questions come from that examiner's bank: an admin creating an exam names the examiner it is for.
- **Validation**: data annotations on DTOs (automatic 400 with field errors) plus business validation in services.
  Enums are accepted only as the names they define (`Configuration/EnumSetup.cs`): a number or a combined name such as
  `"Cut, Paste"` is a 400, so a value without a name can never be stored.
  The CSV question import checks every row with the same rules (`QuestionService.FindProblems`, which applies the
  `QuestionRequest` attributes through `RequestValidation`). The CSV user import does the same with the
  `CreateUserRequest` attributes.
- **Errors**: one handler maps `ApiException` (400/401/403/404/409/422), concurrency conflicts and PostgreSQL unique or
  foreign-key violations (409) and text with a null character, which PostgreSQL cannot store (400), to ProblemDetails.
  Unexpected errors are logged and return a generic 500 without internals.
  `UseStatusCodePages` turns empty error responses (401, 403, unknown routes) into ProblemDetails as well, so every
  error carries a `traceId`.
- **Rate limiting**: per-minute limits from `RateLimitOptions` (the `RateLimits` configuration section, validated at
  startup): login per IP address (default 10), password changes per user (5), answer saves (120), activity events (60) and camera clips (12) per
  student, and the examiner's warnings and early ends (20) per examiner or admin. The defaults are far above what the
  exam page and the live monitor send. AI review snapshots are limited per student to twice the snapshot rate, derived
  from `AiProctoring:SnapshotIntervalSeconds` (4 a minute at the default 30 seconds). A refused request gets 429 ProblemDetails with `Retry-After`.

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
- Times are **stored in UTC** (`timestamptz`) and the API returns UTC. The React app shows them, and reads the exam
  form's date-time inputs, in **one configured time zone**: `REACT_APP_TIME_ZONE` (an IANA name such as `Asia/Kolkata`),
  or the browser's zone when it is empty or invalid, so everyone sees the same clock whatever their laptop is set to.
  `src/utils/timeZone.js` converts with the offset in force on each date, so a daylight-saving change before the exam
  does not shift it. Like the browser's own local time, a time skipped when clocks go forward moves forward by the jump
  and a time that happens twice means the first one. The conversions are unit tested (`npm test`).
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
drop, the exam page loads the server copy and re-sends anything still pending, so no answer is lost. Marks for review
follow the same rule: a mark the server has not confirmed is kept on the device and sent again when the paper opens.
Monitoring events do too: an event that could not be sent, and the moment the connection dropped, are kept in
`localStorage`, so a reload or a closed tab while offline still reaches the examiner as those events and one
"Connection lost" with the whole offline time once the paper opens again. Events the server refuses for the moment (too
many at once, or server trouble) wait the same way and are sent again every 5 seconds.
Starting an exam that is already in progress simply resumes it. When two tabs start it at the same moment, the unique
index refuses the second insert and that request resumes the attempt the first one created, so both tabs get the same
attempt.

**When the internet drops**, the student keeps answering. A banner shows how long the connection has been down and how
many answers are waiting on the device, and says plainly that the timer keeps running and only answers that reach the
server before the end time count. While answers are unsent, the browser asks before the tab is closed or refreshed. When
the connection returns the waiting answers are sent and a "connection restored" message appears; the outage is
recorded as a `ConnectionLost` review signal with its length. If time runs out first, the student is told how many
answers that had not reached the server could not be counted. The timer is **never paused** for an outage: a pause would let a student gain
time by pulling the network cable, and answers that arrive after the deadline cannot be proven to have been chosen
before it. This keeps the rule that nobody gets time past the exam end.

**Review marks and the question palette.** The exam screen follows the layout of computer-based tests: a question
palette shows each question as Not Visited, Not Answered, Answered, Marked for Review or Answered & Marked for Review.
The review mark is stored on the server next to the answer (`StudentAnswers.MarkedForReview`) and is sent on its own,
without `selectedOptionId`, so it can never overwrite an answer that is still being saved. Marks never change the score:
an answered question is evaluated whether it is marked or not. Which questions were opened is display-only, so it stays
in the tab's `sessionStorage` for the attempt and survives a refresh.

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

**Webcam recording (per exam).** When an exam has `RequireCamera`, the pre-exam screen starts the camera and microphone
before the attempt starts (so no time is lost), and the student confirms a declaration that they are monitored and
recorded. During the exam `useCameraRecorder` records the same stream (about 320x240 at 120 kbit/s, plus 24 kbit/s
Opus audio when there is a microphone track) with `MediaRecorder` in back-to-back clips of about 30 seconds. Each clip is a
complete playable file uploaded as soon as it ends to `POST /api/student/attempts/{id}/camera-clips`, so a lost
connection or a closed tab costs at most one clip; clips recorded offline wait in memory (bounded) and are sent later.
The server checks the owner, the content type, the size and per-attempt caps, and stores clips in PostgreSQL. Clips
are accepted only for exams that require the camera; a full attempt gets 422 (the attempt may still be running) while
409 means the attempt is closed. Examiners watch clips from the live monitor, which also flags students with no recent
video by comparing the server's receive time of the last clip with the server time of the response, so neither
device clock matters. If the camera stops, the paper locks
until it is back and a `CameraOff` event is recorded. Clips are review evidence only and never change marks.

**Recording retention.** Clips and identity photos show people's faces and rooms, so they are not kept longer than the
review needs. `RecordingRetentionService` runs when the API starts and then once an hour, and `RecordingCleaner` deletes
the recordings of exams that ended more than `RecordingRetention:Days` ago (default 30, validated at startup). It deletes
in batches of 200 rows without loading them, so a large backlog neither fills the memory nor holds long locks, and
several API instances can run it at the same time. Attempts, marks and the activity log stay.

**Watermark, tamper guard and printing.** A faint watermark with the student's name, email and attempt number covers
the paper, so a phone photo of the screen shows whose paper it was. `useTamperGuard` watches the page with a
`MutationObserver` plus a check every 2 seconds that also verifies the lock's blurred backdrop and the watermark text:
if the watermark is removed or hidden, or the paper lock is removed or hidden in DevTools while the
paper should be locked, the exam is replaced by a "Paper tampered" screen, a `PaperTampered` event is recorded and the
student reloads the original paper. Text selection is disabled on the paper, and printing shows only a notice. None of
this can stop a determined student with a second device; it raises the effort and leaves evidence.

### 7. AI face and phone checks run on the device

For exams with `RequireCamera`, `useFaceMonitor` feeds the camera stream to a hidden `<video>` and runs two MediaPipe
models on it in the browser: the BlazeFace short-range face detector about once a second, and the EfficientDet-Lite0
object detector, limited to the "cell phone" class, every 2 seconds. Detecting on the device means no extra video is
uploaded, the server needs no GPU and its load does not grow with the number of students, and the checks keep running
while the connection is down: their events wait in their own retry queue, built like the one for the other activity
events, and are sent when the connection returns.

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
  pages never download it. Vite serves the WebAssembly runtime from the npm package itself (`?url` imports), so it is
  always the build the JavaScript API expects and no CDN can swap it; only the two models, which are not in the
  package, come from Google's model storage. The version is pinned exactly (`0.10.35`) because releases from 1.0.0 on
  also send usage metrics to Google.
- **Failure is recorded, not enforced.** If the files cannot be loaded or a check throws, one `FaceCheckOff` event with
  the reason is recorded, the student sees "Face check unavailable" and the exam continues. A blocked download must
  never cost a student their exam.
- **Review priority on the server.** `IntegrityReview` is a pure static class that weighs an attempt's event counts
  (5 points: phone, second person, tampered page, AI review flag; 2: missing face, tab switch, full-screen exit, camera
  off, face check off, voice, microphone off; 1: looking away, focus loss, copy/cut/paste, right-click; 0: lost connection
  and the examiner's own warnings and early ends, which are not signals from the student) into `None`, `Low` (from 1),
  `Medium` (from 5) or `High` (from 10), with the three event types that weighed most. The live monitor computes it on
  every read and never stores it, so the weights can change without a migration. Like every other signal, it never changes
  marks.

### 8. Editing rules that protect results

- Question options are updated **in place**, so saved answers keep pointing to the same option ids.
- A question used in an exam cannot be deleted or change its marks or subject; once students attempted an exam with it, it cannot be edited.
- An exam cannot be edited, unpublished or deleted after the first attempt; a student who started cannot be unassigned.
- A student group only helps to pick students: the exam stores the students themselves, so a later change of the group
  never changes who can take an exam.

### 9. Tested against a real database

Besides the unit tests for the pure rules, `tests/Invigilo.Api.Tests/Integration` runs the real API in memory
(`WebApplicationFactory<Program>`) and calls it over HTTP like the frontend does. Each test run creates its own
PostgreSQL database (`invigilo_it_<random>`); the migrations build it, the demo users are seeded, and it is dropped
at the end. PostgreSQL is used instead of an in-memory provider because the rules depend on it: row locks, the `xmin`
row version, unique indexes and `timestamptz`. The server's `TimeProvider` is replaced by a clock the tests set, so a
10:00-11:00 exam runs in seconds. Only `GetUtcNow` is replaced, so the auto-submit timer still ticks in real time, and
tokens are still issued on the real clock because JwtBearer checks their lifetime against it. Each test creates its
own subject, questions and exam through the API, and the tests run one at a time because they share the clock.

`frontend/e2e` tests the app from the other end. Playwright starts the API and the web app on their own ports, with a
database that is dropped before every run, and plays the student and the examiner in two separate Chrome sessions. These
tests cover what only a browser can show: full screen, a reload in the middle of an exam, an answer kept while the
network is off, and events that reach the examiner's live monitor. Leaving the tab is the one signal given by hand,
because Playwright keeps every page visible.

### 10. CSV import is all or nothing

`POST /api/questions/import` and `POST /api/users/import` read the whole file first, check every row with the rules of a
single question or user and report each problem with its line number. Only a file without problems is saved, with one
`SaveChanges` call, which runs in one transaction. A failed import changes nothing, so the corrected file can simply be
uploaded again. What both imports share (file type, encoding, column headings, row limit and the list of problems) is
in `Services/Csv/CsvImport.cs`; each service only says what the cells of a row mean.

The user import has four rules of its own:

- **Emails are checked twice.** A repeated email, in the file or in the database, is a problem of its row. If another
  request takes an email between that check and the save, the unique index on `Users.Email` refuses the whole import
  and the answer is `409`.
- **Passwords are hashed last, in parallel.** PBKDF2 is slow on purpose, so nothing is hashed until every row is valid.
  Up to 200 hashes then run on half of the CPU cores, so the API keeps answering students who are in an exam.
- **A problem never repeats a cell.** When the columns are mixed up, any cell can hold the password.
- **A space around a password is a problem, not trimmed.** It is nearly always typed after a comma. Saved as it is, it
  would lock the user out, and an account cannot be deleted and imported again.

### 11. Live monitor: the hub signals, the REST API answers

The live monitor updates as soon as something changes, over SignalR (`/hubs/monitor`). The hub carries **signals, not
data**: after an attempt starts, answers are saved, an event (an AI review flag included) or camera clip arrives, or an
attempt is submitted, auto-submitted, warned or ended, `MonitorNotifier` sends `MonitorChanged(examId)` to the
examiners watching that exam, and the page re-reads `GET /api/monitoring/exams/{examId}`.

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

### 12. AI webcam review runs in a background queue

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
- **Shows up live.** After saving an `AiFlag`, the worker signals the live monitor through `MonitorNotifier` with the
  same per-attempt throttle as the activity endpoint ([section 11](#11-live-monitor-the-hub-signals-the-rest-api-answers)),
  so the flag appears at once even though it was recorded outside any HTTP request.
- **Server-only evidence.** `AiFlag` events can only come from the worker: the activity endpoint refuses them, so a
  browser cannot forge or imitate an AI verdict. Snapshots are never written to disk or the database.

### 13. Pre-exam check, identity photos and voice detection

Camera exams open with a system check, like a computer-based test centre, before the paper is shown.

- **On the device.** The camera and microphone start when the pre-exam screen opens; the browser's permission prompt is
  the only prompt. The face count and the head pose for the identity photos come from the same BlazeFace detector as the
  face checks, and the voice check measures the speech band (about 300-3400 Hz) with a Web Audio `AnalyserNode`. These
  checks send no video or audio anywhere for analysis: the server receives activity events, the camera clips and the
  three identity photos, plus the snapshots of the optional AI webcam review (section 12) when it is on. The pose and
  voice episode rules are pure modules (`proctoring/poseRules.js`, `proctoring/voiceRules.js`) tested with
  `node --test`, like `faceRules.js`.
- **One stream from the check to the paper.** The stream opened by the check is handed to the exam session, so the
  camera is never switched off between the check and the paper and the student is not asked for permission twice. The
  camera clips, the face and voice checks and, when it is on, the AI webcam review all use this one stream.
- **Why identity photos are stored.** Clips show who sat the exam; the three photos (centre, left, right), taken before
  the paper opens, show who started it, so the examiner can compare them. The server does not trust the browser for
  them: it checks the owner, that the exam records the camera, that the attempt is in progress, the JPEG signature
  (`FF D8 FF`) and the 150 KB limit of each file, and accepts one set per attempt (unique `AttemptId`, `Pose`). The
  three rows are written with one `SaveChanges`.
- **Who can see them.** Only the exam's examiner and admins, through the same `ExamAccess.VisibleTo` rule as camera
  clips; another examiner gets 404. List endpoints never read the image data. Students cannot download them again.
- **Best-effort.** A person speaking in the next room, a television, a poor camera or bad light can all raise a signal,
  and a quiet whisper or a second person outside the frame is not noticed. Voice and microphone events rank attempts
  for review with the other signals (2 points each); they never change marks and do not prove cheating. A failed
  microphone check is shown to the student with recovery steps rather than silently ignored.

### 14. Long lists come in pages, on request

Users, questions, results and the activity log take the same optional `page` and `pageSize` (`PageRequest`), and
`Paging.ToPagedListAsync` is the only code that counts, skips and takes.

- **Without the parameters nothing changes.** The question picker of the exam form, the totals on the results and
  activity pages and the CSV exports need every row, so they still get the whole list.
- **The total is a header.** `X-Total-Count` leaves the body the same JSON array with and without paging. CORS exposes
  the header to the React app.
- **Every sort ends with the id.** The questions of one CSV import share their creation time, and attempts that are
  auto-submitted at the end of an exam share their submit time. SQL gives such rows no fixed order, so without the id a
  row could be on two pages and another on none.
- **In the browser**, `usePagedApi` goes back to page 1 when a filter changes and to the page before when the last row of
  the last page was deleted. The rows stay on screen while the next page loads. If it cannot be loaded, the error is
  shown and the page buttons stay, so the user can try again.
- **Limit.** The database still reads the rows it skips, which is fine for the sizes of one school. A log with millions
  of entries would need keyset paging (continue after the last time and id seen).

## Design patterns used

| Pattern                          | Where                                                                                                                     |
| -------------------------------- | ------------------------------------------------------------------------------------------------------------------------- |
| Layered architecture             | Controllers → Services → `AppDbContext`                                                                                   |
| Dependency injection             | All services, `TimeProvider`, `IPasswordHasher<User>`, options                                                            |
| DTO pattern                      | `backend/Dtos` (records), mapping in services                                                                             |
| Unit of work                     | `AppDbContext.SaveChangesAsync` per operation, explicit transactions for attempt changes                                  |
| Background worker                | `AutoSubmitService` (`BackgroundService` + `PeriodicTimer`), `AiSnapshotWorker` (queue reader)                            |
| Producer/consumer queue          | Bounded `Channel<SnapshotJob>`: the upload writes, `AiSnapshotWorker` reads                                               |
| Interface at a service boundary  | `ISnapshotClassifier`: Claude in production, a stub in the worker tests                                                   |
| Publish/subscribe                | SignalR groups per exam and per attempt (`MonitorHub`, `MonitorNotifier`)                                                 |
| Pessimistic + optimistic locking | `SELECT ... FOR UPDATE` plus the `xmin` row version on attempts                                                           |
| Centralized error handling       | `ApiExceptionHandler` (`IExceptionHandler`) → ProblemDetails                                                              |
| Pure functions for rules         | `Scoring`, `ExamSchedule`, `IntegrityReview`, `ExaminerActionRules`, `AiFlagRules`, `faceRules.js` (no I/O, unit tested)  |
| Throttle (first and last change) | `SignalThrottle.Next`, unit tested with an injected clock                                                                 |
| State machine                    | Face check episodes in `faceRules.js`: start after some time, end after 3 clean checks                                    |
| Lazy loading                     | MediaPipe loaded with `import()`, only on camera exams                                                                    |
| Injected clock                   | `TimeProvider`; the integration tests swap in a clock they can set                                                        |
| React context + hooks            | `AuthProvider`/`useAuth`, `useApi`, `usePagedApi`, `useExamMonitor`, `useFaceMonitor`, `useAiSnapshots`, `useLiveMonitor` |

## Security measures

- Passwords hashed with PBKDF2 (`PasswordHasher<User>`); hashes are never returned by the API.
- Same error message for unknown email and wrong password; rate limits on login (per IP) and on the endpoints an exam
  page calls repeatedly (per student).
- JWT secret is read from the environment and must be at least 32 characters; the app refuses to start otherwise.
- The React app keeps the JWT in `sessionStorage`, not `localStorage`: it is dropped when the tab is closed instead of
  staying on a shared computer for 8 hours, and each tab signs in on its own, so an admin and a student can be shown
  side by side. Like any browser storage it is readable by the page's own scripts, so XSS is stopped at the source:
  React escapes all output and the app never injects raw HTML. Unsent answers stay in `localStorage` on purpose, so
  they survive a browser crash.
- No secrets in the repository: `.env` files are git-ignored; only `.env.example` templates are committed.
- EF Core parameterizes every query (the few raw SQL row locks use interpolated parameters, not string concatenation).
- CORS allows only the configured frontend origin.
- The optional `ANTHROPIC_API_KEY` is read from the environment like the other secrets and never logged. Webcam
  snapshots for the AI review are never stored, and text inside a snapshot is never treated as an instruction.
- A token in the URL is accepted on the SignalR hub path only; every other endpoint needs the `Authorization` header.
- Students cannot post the examiner's event types (or undefined ones) as activity; those are written by the server.
- Uploads are limited to 1 MB (`[RequestSizeLimit]`), must be `.csv` files with valid UTF-8 and at most 500 questions or
  200 users.
- CSV exports put a `'` in front of cells that start with `=`, `+`, `-`, `@`, a tab or a carriage return, so text
  entered by users (for example activity details sent by the browser) cannot run as a spreadsheet formula.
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
- **Containers**: `backend/Dockerfile` publishes the API in the SDK image and runs it on the ASP.NET Core runtime image
  as the non-root `app` user, with a `HEALTHCHECK` on `/health/live`; `frontend/Dockerfile` serves the Vite build from
  unprivileged nginx. `docker-compose.yml` is a local demo, not a production deployment: it starts PostgreSQL, then the
  API in Development (migrations and demo data) once `pg_isready` succeeds, then the web app once `/health/ready` is
  healthy. Secrets come only from a git-ignored `.env`, and the ports are bound to `127.0.0.1`. The API runs under
  `tini`: as process 1, a crashed .NET process would keep running instead of stopping the container.
- **Request log**: `RequestLoggingMiddleware` writes one structured line per request with a `LoggerMessage`
  source-generated method: method, path, status code, elapsed milliseconds, user id (or `anonymous`) and trace id, e.g.
  `HTTP GET /api/users/99999 responded 404 in 38.1 ms (user 1, trace 00-6196a2aa...-00)`. The trace id is the `traceId`
  of the ProblemDetails body, so an error a user reports can be found in the log. Health probes are not logged, and
  EF Core's per-query SQL lines are turned down to warnings in `appsettings.json`.
- **Load test**: `benchmarks/Invigilo.LoadTest` drives a whole exam for N students at once through the public API
  and times the auto-submit of abandoned attempts. Results, bottlenecks and production notes are in
  [BENCHMARKS.md](BENCHMARKS.md).

## Frontend structure

| Folder / file           | Purpose                                                                                                                                                     |
| ----------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `src/api/client.js`     | `fetch` wrapper: JWT header, JSON, file uploads and downloads, ProblemDetails → readable errors, offline message                                            |
| `src/auth/`             | `AuthProvider` (session restore via `/auth/me`), `useAuth`, password change                                                                                 |
| `src/components/`       | Layout with role-based navigation, route guard, shared UI (badges, modal, alerts)                                                                           |
| `src/hooks/`            | `useApi` data loading, `usePagedApi` for long lists, exam hooks (monitoring, face checks, AI snapshots, answers, review marks, countdown), live monitor hub |
| `src/proctoring/`       | Face, phone and voice checks: the MediaPipe loader, pure rules (`faceRules.js`, `poseRules.js`, `voiceRules.js`) and tests                                  |
| `src/pages/`            | One page per screen; sub-components in `pages/admin`, `pages/exams`, `pages/student`                                                                        |
| `src/utils/timeZone.js` | Configured time zone; UTC ↔ exam form date-time inputs, unit tested in `timeZone.test.js`                                                                   |
| `src/utils/format.js`   | Date, time and number formatting in the configured time zone                                                                                                |
| `e2e/`                  | Playwright tests of the whole app in Chrome (`npm run test:e2e`)                                                                                            |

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
| Playwright with the installed Chrome                | Tests whole user journeys in a real browser; no browser download                |
| Anthropic C# SDK, Claude Opus 5.5 by default        | Official client: typed requests, structured output, retries; model is a setting |
