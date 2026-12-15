# ExamSphere – Online Examination & Monitoring System

[![CI](https://github.com/shaunmortal/RST_DevSprint_AyushKumar/actions/workflows/ci.yml/badge.svg)](https://github.com/shaunmortal/RST_DevSprint_AyushKumar/actions/workflows/ci.yml)

A full-stack online examination platform built with **ASP.NET Core 10**, **Entity Framework Core**, **PostgreSQL** and
**React**. Administrators manage users and subjects, examiners build question banks and schedule exams, and students
take timed MCQ exams that the **server** starts, times, auto-submits and evaluates. Browser activity is recorded during
the exam as review signals for examiners, and on camera exams in-browser AI face and phone checks flag a missing face,
a second person or a phone in view. Optionally, the server also has Claude review a webcam snapshot every 30 seconds.

Built for **RST DevSprint 2026** (RICR, Raj School of Technology, Bhopal) by **Ayush Kumar**.

---

## 1. Problem Statement

Institutions need to run online exams where:

- only the right people can create, assign, take and review exams (role-based access enforced by the backend);
- exams open and close on schedule, and a student's time limit cannot be bypassed by changing the device clock,
  refreshing the page or closing the browser;
- answers are saved continuously and evaluated automatically and fairly;
- examiners get an overview of participation, results and suspicious activity (tab switches, full-screen exits,
  copy/paste and, on camera exams, a missing face, a second person or a phone in view) without claiming to prevent
  cheating.

ExamSphere solves this with a server-authoritative exam engine and role-specific web interfaces.

### Features by role

| Role         | What they can do                                                                                                                                                                                                                                                                                                                                                |
| ------------ | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| **Admin**    | Dashboard of the whole system · create/edit users, change roles, activate/deactivate · manage subjects · view all questions, exams, results and activity logs                                                                                                                                                                                                   |
| **Examiner** | Own question bank (MCQ, 4 options, marks, difficulty) · create and schedule exams (optionally with webcam recording) · assign students · publish exams and results · live monitor with camera clips, AI face/phone check counts, AI review flags and a sortable review priority · results · activity logs                                                       |
| **Student**  | See assigned exams · start within the scheduled window · answer with autosave and navigation · server-based countdown · compulsory full screen · AI face and phone check on camera exams (plus the optional AI webcam review) · paper blurred while away from the exam · keeps working through internet cuts · submit with confirmation · see published results |

## 2. Demo credentials

Created automatically on the first start of the API (development seed data only):

| Role     | Email                      | Password       |
| -------- | -------------------------- | -------------- |
| Admin    | `admin@examsphere.test`    | `Admin@123`    |
| Examiner | `examiner@examsphere.test` | `Examiner@123` |
| Student  | `student1@examsphere.test` | `Student@123`  |
| Student  | `student2@examsphere.test` | `Student@123`  |

The seed also creates two subjects, eight questions, an exam that is **active now** (30-minute "C# and Web Basics Quiz")
and one that **starts tomorrow** ("Mathematics Unit Test"), both assigned to both students.

## 3. Tech Stack

| Layer          | Technology                                                                                                              |
| -------------- | ----------------------------------------------------------------------------------------------------------------------- |
| Backend        | C#, ASP.NET Core 10 Web API (controllers), `BackgroundService` for auto-submit and AI review                            |
| ORM / Database | Entity Framework Core 10 (code-first migrations), PostgreSQL (Npgsql)                                                   |
| Authentication | JWT bearer tokens, PBKDF2 password hashing (`PasswordHasher`), role-based authorization                                 |
| Frontend       | React 19, React Router, Vite, plain CSS design system                                                                   |
| API docs       | Swagger / OpenAPI (Swashbuckle) and a Postman collection                                                                |
| AI proctoring  | MediaPipe Tasks Vision in the browser (BlazeFace, EfficientDet-Lite0); optional Claude review with the Anthropic C# SDK |
| Testing        | xUnit unit tests (backend), Node's built-in test runner (frontend face check rules)                                     |
| Code quality   | .NET analyzers (`latest-recommended`) + `dotnet format`, Oxlint + Prettier, GitHub Actions CI                           |

## 4. Installation

Full guide with troubleshooting: **[docs/HOW-TO-RUN.md](docs/HOW-TO-RUN.md)**.

### Prerequisites

.NET SDK 10, PostgreSQL 14+, Node.js 20+ and npm, Git.

### Run the backend

```bash
git clone https://github.com/shaunmortal/RST_DevSprint_AyushKumar.git
cd RST_DevSprint_AyushKumar/backend
cp .env.example .env        # then set DATABASE_CONNECTION_STRING and JWT_SECRET
dotnet run --launch-profile http
```

The API listens on `http://localhost:5080`, creates the database, applies the migrations and seeds the demo data.
Swagger UI: `http://localhost:5080/swagger`.

### Run the frontend

```bash
cd frontend
cp .env.example .env        # REACT_APP_API_URL=http://localhost:5080
npm ci
npm run dev
```

Open `http://localhost:5173`.

### Environment variables

| File                                             | Variables                                                                                                 |
| ------------------------------------------------ | --------------------------------------------------------------------------------------------------------- |
| [`backend/.env.example`](backend/.env.example)   | `DATABASE_CONNECTION_STRING`, `JWT_SECRET`, `API_PORT`, `FRONTEND_ORIGIN`, `ANTHROPIC_API_KEY` (optional) |
| [`frontend/.env.example`](frontend/.env.example) | `REACT_APP_API_URL`, `REACT_APP_ENV`                                                                      |

Copies are in [`docs/backend-env-example.env`](docs/backend-env-example.env) and
[`docs/frontend-env-example.env`](docs/frontend-env-example.env). Real `.env` files are git-ignored.

## 5. API Endpoints

Complete reference with request/response examples and error handling: **[docs/API-DOCUMENTATION.md](docs/API-DOCUMENTATION.md)**.
Postman collection: **[docs/postman/ExamSphere.postman_collection.json](docs/postman/ExamSphere.postman_collection.json)**.

**Authentication:** `POST /api/auth/login` returns a JWT (8 hours). Send it as `Authorization: Bearer <token>`.
Every request re-checks that the user is still active and has the same role. Login is limited to 10 attempts per minute per IP.

| Area       | Endpoints                                                                                                                                                                                               | Roles                        |
| ---------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ---------------------------- |
| Auth       | `POST /api/auth/login`, `GET /api/auth/me`                                                                                                                                                              | Anonymous / any              |
| Users      | `GET/POST /api/users`, `GET/PUT /api/users/{id}`, `PATCH /api/users/{id}/status`                                                                                                                        | Admin                        |
| Subjects   | `GET/POST /api/subjects`, `PUT /api/subjects/{id}`, `DELETE /api/subjects/{id}` (admin)                                                                                                                 | Admin, Examiner              |
| Questions  | `GET/POST /api/questions`, `GET/PUT/DELETE /api/questions/{id}`                                                                                                                                         | Examiner (own), Admin (view) |
| Exams      | `GET/POST /api/exams`, `GET/PUT/DELETE /api/exams/{id}`, `PUT /api/exams/{id}/students`, `PATCH /api/exams/{id}/publish`, `PATCH /api/exams/{id}/results-publish`, `GET /api/exams/assignable-students` | Examiner (own), Admin (all)  |
| Attempts   | `GET /api/student/exams`, `POST /api/student/exams/{examId}/attempt` (start or resume), `POST /api/student/attempts/{id}/submit`                                                                        | Student                      |
| Answers    | `PUT /api/student/attempts/{id}/answers`                                                                                                                                                                | Student                      |
| Results    | `GET /api/student/results` (own, published), `GET /api/results?examId=`                                                                                                                                 | Student / Examiner, Admin    |
| Monitoring | `POST /api/student/attempts/{id}/activity`, `POST /api/student/attempts/{id}/ai-snapshots` (optional AI review), `GET /api/monitoring/logs`, `GET /api/monitoring/exams/{examId}`, `GET /api/dashboard` | Student / Examiner, Admin    |

Example – start (or resume) an exam:

```http
POST /api/student/exams/1/attempt
Authorization: Bearer <student token>
```

```json
{
  "attemptId": 1,
  "title": "C# and Web Basics Quiz",
  "status": "InProgress",
  "startedAtUtc": "2026-12-15T06:35:33.758Z",
  "deadlineUtc": "2026-12-15T07:05:33.758Z",
  "serverNowUtc": "2026-12-15T06:35:33.811Z",
  "questions": [
    {
      "questionId": 1,
      "text": "Which C# keyword stops a class from being inherited?",
      "marks": 2,
      "options": [{ "id": 2, "text": "sealed" }],
      "selectedOptionId": null
    }
  ]
}
```

Errors use RFC 7807 ProblemDetails, e.g. starting before the scheduled time:

```json
{
  "title": "Forbidden",
  "status": 403,
  "detail": "This exam has not started yet."
}
```

## 6. Screenshots

Taken from the running app with the seeded demo data. The files are in [`docs/screenshots`](docs/screenshots).

**Sign in.** The demo account buttons are shown only when `REACT_APP_ENV=development`.

![Sign in page](docs/screenshots/01-login.png)

**Admin dashboard.** Users, exam status, results and browser activity across the whole system.

![Admin dashboard](docs/screenshots/02-admin-dashboard.png)

**Question bank (examiner).** Filter by subject, difficulty or text; each MCQ has four options and one correct answer.

![Question bank](docs/screenshots/03-question-bank.png)

**Create exam (examiner).** Schedule, optional duration, questions in the order ticked, passing marks and assigned students.

![Create exam form](docs/screenshots/04-create-exam.png)

**Exam results (examiner).** Marks, percentage and pass/fail for every submitted attempt.

![Exam results](docs/screenshots/05-exam-results.png)

**Live monitor (examiner).** Progress and browser-activity counts per student, refreshed every 10 seconds.

![Live monitor](docs/screenshots/06-live-monitor.png)

**Activity log (examiner).** Every recorded event with the warning the student saw.

![Activity log](docs/screenshots/07-activity-log.png)

**My exams (student).** Start, resume or view the result of each assigned exam.

![Student exam list](docs/screenshots/08-student-my-exams.png)

**Exam screen (student).** Server-based timer, question navigator, autosave status and a monitoring warning.

![Student exam screen](docs/screenshots/09-student-exam-screen.png)

**My results (student).** Shown only after the examiner publishes the results.

![Student results](docs/screenshots/10-student-results.png)

## 7. Database Schema

Full ER diagram, table structures, data types and foreign keys: **[docs/ER-DIAGRAM.md](docs/ER-DIAGRAM.md)**.

```mermaid
erDiagram
    Users ||--o{ Questions : creates
    Users ||--o{ Examinations : creates
    Subjects ||--o{ Questions : groups
    Subjects ||--o{ Examinations : groups
    Questions ||--|{ QuestionOptions : has
    Examinations ||--o{ ExamQuestions : contains
    Questions ||--o{ ExamQuestions : "used in"
    Examinations ||--o{ ExamAssignments : "assigned to"
    Users ||--o{ ExamAssignments : student
    Examinations ||--o{ ExamAttempts : "attempted in"
    Users ||--o{ ExamAttempts : student
    ExamAttempts ||--o{ StudentAnswers : saves
    ExamAttempts ||--o| ExamResults : "evaluated as"
    ExamAttempts ||--o{ ExamActivityLogs : records
```

11 tables: `Users`, `Subjects`, `Questions`, `QuestionOptions`, `Examinations`, `ExamQuestions`, `ExamAssignments`,
`ExamAttempts`, `StudentAnswers`, `ExamResults`, `ExamActivityLogs`. Migration: [`backend/Migrations`](backend/Migrations).

## How the key rules are enforced

| Requirement                                               | Implementation                                                                                                                                                                     |
| --------------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Role-based access on the backend                          | `[Authorize(Roles = ...)]` on every controller + ownership checks in services (`ExamAccess.VisibleTo`, `QuestionService`, `AttemptService`)                                        |
| Not available before start, cannot start after end        | `AttemptService.StartOrResumeAsync` with `ExamSchedule.StatusAt` on the server clock                                                                                               |
| Duration = earliest of (start + duration) and exam end    | `ExamSchedule.AttemptDeadline`, stored on the attempt; unit tested in `tests/ExamSphere.Api.Tests/ExamScheduleTests.cs`                                                            |
| Auto-finalize at the deadline, even if the browser closed | `backend/Services/AutoSubmitService.cs` (background service, every 5 s) + finalize-on-request after the deadline                                                                   |
| Server time is authoritative                              | Deadlines and event times use `TimeProvider` on the server; the React countdown is corrected with `serverNowUtc`, cannot gain time from a changed device clock and is display only |
| An edit cannot change a running attempt's window          | Exam row lock: edits take `FOR UPDATE`, starts take `FOR SHARE` (`ExamService.EnsureNoAttemptsAsync`, `AttemptService.StartOrResumeAsync`)                                         |
| UTC storage, local display                                | `timestamptz` columns in UTC; `frontend/src/utils/format.js` converts to the browser's time zone                                                                                   |
| Save/update answers, state kept after refresh             | `PUT /student/attempts/{id}/answers` (upsert) + local backup and re-sync on the exam page; the start endpoint resumes the attempt                                                  |
| Network interruption                                      | `ConnectionBanner.jsx`: offline time, answers waiting on the device, leave-page warning; answers sent on reconnect; the timer never pauses                                         |
| No duplicate submissions or results                       | Row lock (`AttemptFinalizer.LockAsync`), `xmin` concurrency token, unique indexes on attempts and results                                                                          |
| Automatic evaluation                                      | `backend/Services/Scoring.cs` (marks, percentage, pass/fail); unit tested in `ScoringTests.cs`                                                                                     |
| Configured marking rules (default: zero marks)            | Per exam `WrongAnswerPenalty` and `UnansweredPenalty` (default 0) applied by `Scoring.Evaluate`; the total never goes below 0                                                      |
| Results visibility                                        | `ResultService`: students see published results only, examiners their exams, admins all                                                                                            |
| Browser activity monitoring                               | `frontend/src/hooks/useExamMonitor.js` → `MonitoringService`; logs, live monitor and dashboard counts                                                                              |
| Paper lock, compulsory full screen (extra)                | `frontend/src/hooks/usePaperLock.js`: the paper is blurred behind a blocking dialog while the student is in another tab or app, or out of full screen                              |
| Webcam recording (extra, per exam)                        | `frontend/src/hooks/useCameraRecorder.js` records 30-second clips → `POST /student/attempts/{id}/camera-clips`; examiners watch them in the live monitor                           |
| AI face and phone checks (extra, camera exams)            | `frontend/src/proctoring/` (MediaPipe in the browser) + `useFaceMonitor.js` → activity events; `IntegrityReview.cs` ranks students for review                                      |
| AI webcam review (extra, optional, camera exams)          | `useAiSnapshots.js` → `POST /student/attempts/{id}/ai-snapshots` → bounded in-memory queue → `backend/AiProctoring/AiSnapshotWorker.cs` → Claude → `AiFlag` events                 |
| Watermark, tamper guard, no printing (extra)              | `Proctoring.jsx` watermark with name, email and attempt; `useTamperGuard.js` reloads the original paper if the page is changed in DevTools                                         |
| Centralized errors and validation                         | DTO validation attributes + `backend/Errors/ApiExceptionHandler.cs` (ProblemDetails); matching validation in the React forms                                                       |
| Passwords and secrets                                     | PBKDF2 hashes; secrets only in `.env` / user secrets (git-ignored); JWT secret length checked at startup                                                                           |

Architecture, design patterns and decisions: **[docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)**.

## AI proctoring

Exams that record the webcam (`requireCamera`) also get AI face and phone checks. They run **in the student's
browser** with [MediaPipe Tasks Vision](https://www.npmjs.com/package/@mediapipe/tasks-vision) and record these events:

| Event           | Recorded when                                                                                             | The student sees               |
| --------------- | --------------------------------------------------------------------------------------------------------- | ------------------------------ |
| `FaceMissing`   | No face is seen for about 4 seconds                                                                       | "We can't see your face"       |
| `MultipleFaces` | Two or more faces are seen in 2 checks in a row                                                           | "More than one person in view" |
| `LookingAway`   | The head stays turned sideways or down for about 4 seconds, compared with the student's own starting pose | "Please look at your screen"   |
| `PhoneDetected` | A phone is seen with at least 50% confidence in 2 of the last 3 phone checks                              | "Phone in view"                |
| `FaceCheckOff`  | The checks cannot run on the device (files blocked, no WebAssembly); recorded once with the reason        | "Face check unavailable"       |

The status is a small chip next to the camera preview ("Face check on" while all is well), and the start dialog tells
the student about the checks before they consent.

- **On the device.** BlazeFace (short range) looks for faces about once a second and EfficientDet-Lite0, limited to the
  "cell phone" class, looks for a phone every 2 seconds. Frames are analysed in the browser; only the event (type, a
  short detail, how long it lasted) goes to `POST /api/student/attempts/{id}/activity`, the endpoint the browser events
  already use. No extra pictures are uploaded.
- **One event per episode.** The pure rules in `frontend/src/proctoring/faceRules.js` start an episode only after its
  condition has lasted (the times above) and end it after 3 clean checks in a row. A glance down or one bad frame
  records nothing, and a long absence is one event, not one per second. Every threshold is a named constant there, so
  it can be tuned; the rules are unit tested with `npm test`.
- **Calibrated per student.** The first 5 confident, roughly frontal frames give the student's own head pose, so a
  webcam above or beside the screen does not count as looking away. Looking up is not counted.
- **Loaded only when needed.** MediaPipe is a separate chunk imported only on camera exams. The WebAssembly runtime
  (about 11 MB) and the two models (about 5 MB) are downloaded from jsDelivr and Google's model storage when the exam
  starts. The package is pinned to `0.10.35`: the runtime must match the JavaScript API, and releases from 1.0.0 on
  also send usage metrics to Google.
- **Never blocks the exam.** If the files cannot be downloaded or a check fails, one `FaceCheckOff` event is recorded
  with the reason, the chip says "Face check unavailable" and the exam goes on.

**Review priority.** With many students in the live monitor, `backend/Services/IntegrityReview.cs` ranks each attempt
by its events: 5 points for a phone, a second person, a tampered page or an AI review flag; 2 for a missing face, a
tab switch, a full-screen exit, camera off or face check off; 1 for looking away, focus loss, copy/cut/paste or
right-click; 0 for a lost connection. **Low** starts at 1 point, **Medium** at 5 and **High** at 10, and the tooltip
names the three event types that weighed most. Examiners can sort the live monitor by it to see whose clips to check
first. It is computed when the monitor is read, never stored, and it **never changes marks**.

**Limits.** These are heuristics, not proof. Poor light, a face at the edge of the frame or an object that looks like a
phone (a remote, a calculator) can cause a false event; a phone kept out of the camera's view is not seen; and the
checks pause while the camera is off. Every event is a signal for a person to review, together with the camera clips.

## AI webcam review (optional)

On top of the in-browser checks, the server can have **Claude** review webcam snapshots of camera exams through the
[Anthropic API](https://docs.anthropic.com). It is off until a key is configured:

1. Add `ANTHROPIC_API_KEY=<your key>` to `backend/.env` (create a key in the
   [Claude Console](https://console.anthropic.com)).
2. Restart the API. On exams with `requireCamera`, the start dialog now tells the student about the review before they
   consent, and "AI review on" is shown next to the camera preview.

How it works:

- **Snapshot.** Every 30 seconds `frontend/src/hooks/useAiSnapshots.js` draws one 320 × 240 frame of the camera on a
  canvas and posts it as a JPEG (about 15 KB) to `POST /api/student/attempts/{id}/ai-snapshots`. The API checks it
  (the student's own attempt, in progress, a camera exam, at most 150 KB, really a JPEG, at most 4 a minute), puts it
  on a bounded in-memory queue and answers `202 Accepted` at once.
- **Review.** `backend/AiProctoring/AiSnapshotWorker.cs` sends queued snapshots to the Anthropic Messages API, at most 4
  at a time. Claude answers in a fixed JSON schema: phone visible, another person, no person, looking away, notes or
  book, headphones, another screen, image unclear, a confidence (low, medium or high) and a one-line summary. Text in
  the picture is treated as part of the scene, never as an instruction.
- **Flag.** A flag with medium or high confidence becomes an `AiFlag` activity event at the time the snapshot arrived,
  e.g. `AI review (claude-opus-5-5, high confidence): phone visible - A phone is on the desk.` Examiners see it in the
  live monitor's "Face / phone" column and the activity logs, and it weighs like a phone in the review priority. Clear
  answers and low-confidence flags record nothing. Only the server records `AiFlag`; the activity endpoint refuses it.
- **Snapshots are not stored.** Each one is sent to the Anthropic API (again only when the SDK retries a failed call)
  and then dropped from memory. Only the text of a flag is kept.
- **Never blocks the exam.** A full queue answers `503` with `Retry-After` and the page sends the next snapshot later;
  a timeout, an unavailable API or a declined request skips that snapshot. If the API rejects the key, one error is
  logged and the review stops calling the API until the API restarts.
- **Token usage is logged.** Every call logs the model that answered and its input and output tokens at Information
  level, as `AI review by {Model} used {InputTokens} input and {OutputTokens} output tokens`.

Settings are optional and checked at startup (a bad value stops the API with a clear message). Set them like any other
configuration, e.g. `AiProctoring__Model=claude-haiku-5-5` in `backend/.env`:

| Setting                                | Default                            | Notes                                                               |
| -------------------------------------- | ---------------------------------- | ------------------------------------------------------------------- |
| `AiProctoring:Enabled`                 | on when `ANTHROPIC_API_KEY` is set | `false` keeps the key but turns the review off                      |
| `AiProctoring:Model`                   | `claude-opus-5-5`                  | Or `claude-sonnet-5-5`, or `claude-haiku-5-5` (the cheapest)        |
| `AiProctoring:SnapshotIntervalSeconds` | `30`                               | 10 to 300; the upload limit per student follows it                  |
| `AiProctoring:MaxConcurrentRequests`   | `4`                                | Calls in flight at once, 1 to 32                                    |
| `AiProctoring:QueueCapacity`           | `100`                              | Snapshots waiting for a call, 1 to 1000; when full, uploads get 503 |
| `AiProctoring:RequestTimeoutSeconds`   | `30`                               | Per call, 5 to 300                                                  |

Each call uses low effort, and a request declined by Anthropic's safety classifiers is answered by the server-side
refusal fallback (`fallbacks: "default"`); the event names the model that answered. Like every other signal, an AI flag
is a reason for a person to check the camera clips, not proof, and it **never changes marks**.

## Project structure

```text
├── backend/                      ASP.NET Core Web API (ExamSphere.Api)
│   ├── AiProctoring/             Optional AI webcam review: snapshot queue, worker, Claude client
│   ├── Controllers/              Thin HTTP layer
│   ├── Services/                 Business rules, scoring, auto-submit
│   ├── Dtos/                     Request/response records with validation
│   ├── Models/                   EF Core entities
│   ├── Data/                     AppDbContext and seed data
│   ├── Migrations/               EF Core migrations
│   ├── Security/                 JWT, roles, current user
│   └── Errors/                   Central exception handling
├── tests/ExamSphere.Api.Tests/   xUnit tests
├── frontend/                     React + Vite app
│   └── src/                      api, auth, components, hooks, pages, proctoring, utils
├── docs/                         API, ER diagram, architecture, how to run, Postman, env templates, screenshots
└── .github/workflows/ci.yml      Build, analyzers, format, tests, lint, Prettier
```

## Quality checks

Every pull request runs in GitHub Actions:

- Backend: `dotnet build --warnaserror` with .NET analyzers, `dotnet format --verify-no-changes`, `dotnet test`
- Frontend: `oxlint --deny-warnings`, `prettier --check`, `node --test` (face check rules), `vite build`

Development used feature branches (`feature/auth`, `feature/question-bank`, `feature/exams`, `feature/exam-attempts`,
`feature/monitoring-dashboard`, `feature/frontend`) merged through pull requests.

## 8. Future Improvements

- Question types beyond single-answer MCQ (multiple answers, numeric, descriptive with manual grading).
- Question shuffling per student and random question pools.
- Student groups/batches for bulk assignment; CSV import of users and questions.
- Real-time live monitor with SignalR instead of polling.
- AI proctoring: run the detectors in a Web Worker, serve the model files from the app's own server, and recalibrate
  the head pose during long exams.
- Refresh tokens and password reset by email.
- Scalability: run the auto-submit worker as a separate service (or use PostgreSQL `SKIP LOCKED` batches across
  several API instances), cache dashboards, add pagination to all list endpoints, and move activity logs to a
  time-partitioned table.
- Docker Compose for one-command setup, integration tests with Testcontainers, and end-to-end tests with Playwright.
