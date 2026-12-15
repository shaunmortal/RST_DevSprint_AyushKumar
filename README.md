# ExamSphere – Online Examination & Monitoring System

A full-stack online examination platform built with **ASP.NET Core 10**, **Entity Framework Core**, **PostgreSQL** and
**React**. Administrators manage users and subjects, examiners build question banks and schedule exams, and students
take timed MCQ exams that the **server** starts, times, auto-submits and evaluates. Browser activity is recorded during
the exam as review signals for examiners.

Built for **RST DevSprint 2026** (RICR, Raj School of Technology, Bhopal) by **Ayush Kumar**.

---

## 1. Problem Statement

Institutions need to run online exams where:

- only the right people can create, assign, take and review exams (role-based access enforced by the backend);
- exams open and close on schedule, and a student's time limit cannot be bypassed by changing the device clock,
  refreshing the page or closing the browser;
- answers are saved continuously and evaluated automatically and fairly;
- examiners get an overview of participation, results and suspicious browser activity (tab switches, full-screen
  exits, copy/paste) without claiming to prevent cheating.

ExamSphere solves this with a server-authoritative exam engine and role-specific web interfaces.

### Features by role

| Role         | What they can do                                                                                                                                                                                                                                                                 |
| ------------ | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| **Admin**    | Dashboard of the whole system · create/edit users, change roles, activate/deactivate · manage subjects · view all questions, exams, results and activity logs                                                                                                                    |
| **Examiner** | Own question bank (MCQ, 4 options, marks, difficulty) · create and schedule exams (optionally with webcam recording) · assign students · publish exams and results · live monitor with camera clips · results · activity logs                                                    |
| **Student**  | See assigned exams · start within the scheduled window · answer with autosave and navigation · server-based countdown · compulsory full screen · paper blurred while away from the exam · keeps working through internet cuts · submit with confirmation · see published results |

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

| Layer          | Technology                                                                                    |
| -------------- | --------------------------------------------------------------------------------------------- |
| Backend        | C#, ASP.NET Core 10 Web API (controllers), `BackgroundService` for auto-submit                |
| ORM / Database | Entity Framework Core 10 (code-first migrations), PostgreSQL (Npgsql)                         |
| Authentication | JWT bearer tokens, PBKDF2 password hashing (`PasswordHasher`), role-based authorization       |
| Frontend       | React 19, React Router, Vite, plain CSS design system                                         |
| API docs       | Swagger / OpenAPI (Swashbuckle) and a Postman collection                                      |
| Testing        | xUnit unit tests (backend), Node's built-in test runner (frontend)                            |
| Code quality   | .NET analyzers (`latest-recommended`) + `dotnet format`, Oxlint + Prettier, GitHub Actions CI |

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

| File                                             | Variables                                                                 |
| ------------------------------------------------ | ------------------------------------------------------------------------- |
| [`backend/.env.example`](backend/.env.example)   | `DATABASE_CONNECTION_STRING`, `JWT_SECRET`, `API_PORT`, `FRONTEND_ORIGIN` |
| [`frontend/.env.example`](frontend/.env.example) | `REACT_APP_API_URL`, `REACT_APP_ENV`, `REACT_APP_TIME_ZONE`               |

Copies are in [`docs/backend-env-example.env`](docs/backend-env-example.env) and
[`docs/frontend-env-example.env`](docs/frontend-env-example.env). Real `.env` files are git-ignored.

## 5. API Endpoints

Complete reference with request/response examples and error handling: **[docs/API-DOCUMENTATION.md](docs/API-DOCUMENTATION.md)**.
Postman collection (72 requests, each with tests): **[docs/postman/ExamSphere.postman_collection.json](docs/postman/ExamSphere.postman_collection.json)**.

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
| Monitoring | `POST /api/student/attempts/{id}/activity`, `GET /api/monitoring/logs`, `GET /api/monitoring/exams/{examId}`, `GET /api/dashboard`                                                                      | Student / Examiner, Admin    |
| Webcam     | `POST /api/student/attempts/{id}/camera-clips`, `GET /api/monitoring/attempts/{id}/camera-clips`, `GET /api/monitoring/camera-clips/{clipId}`                                                           | Student / Examiner, Admin    |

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
    ExamAttempts ||--o{ CameraClips : "webcam clips"
```

12 tables: the 11 from the brief (`Users`, `Subjects`, `Questions`, `QuestionOptions`, `Examinations`, `ExamQuestions`,
`ExamAssignments`, `ExamAttempts`, `StudentAnswers`, `ExamResults`, `ExamActivityLogs`) plus `CameraClips` for the
optional webcam recording. Migrations: [`backend/Migrations`](backend/Migrations).

## How the key rules are enforced

Pages refer to the problem statement PDF; — marks additions beyond it.

| Requirement                                                         | Problem statement     | Implementation                                                                                                                                                                     |
| ------------------------------------------------------------------- | --------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Role-based access on the backend                                    | p. 3, p. 6            | `[Authorize(Roles = ...)]` on every controller + ownership checks in services (`ExamAccess.VisibleTo`, `QuestionService`, `AttemptService`)                                        |
| Not available before start, opens by itself, cannot start after end | p. 4 rules 1–3, p. 13 | `AttemptService.StartOrResumeAsync` with `ExamSchedule.StatusAt` on the server clock                                                                                               |
| Duration = earliest of (start + duration) and exam end              | p. 4 rule 5           | `ExamSchedule.AttemptDeadline`, stored on the attempt; unit tested in `tests/ExamSphere.Api.Tests/ExamScheduleTests.cs`                                                            |
| Auto-finalize at the deadline, even if the browser closed           | p. 4 rule 4, p. 13    | `backend/Services/AutoSubmitService.cs` (background service, every 5 s) + finalize-on-request after the deadline                                                                   |
| Server time is authoritative                                        | p. 4 rule 6, p. 13    | Deadlines and event times use `TimeProvider` on the server; the React countdown is corrected with `serverNowUtc`, cannot gain time from a changed device clock and is display only |
| An edit cannot change a running attempt's window                    | —                     | Exam row lock: edits take `FOR UPDATE`, starts take `FOR SHARE` (`ExamService.EnsureNoAttemptsAsync`, `AttemptService.StartOrResumeAsync`)                                         |
| UTC storage, display in the configured time zone                    | p. 4 rule 7           | `timestamptz` columns in UTC; `frontend/src/utils/timeZone.js` shows and reads times in `REACT_APP_TIME_ZONE` (e.g. `Asia/Kolkata`), or the browser's zone if unset                |
| Save/update answers, state kept after refresh                       | p. 5                  | `PUT /student/attempts/{id}/answers` (upsert) + local backup and re-sync on the exam page; the start endpoint resumes the attempt                                                  |
| Network interruption                                                | p. 5                  | `ConnectionBanner.jsx`: offline time, answers waiting on the device, leave-page warning; answers sent on reconnect; the timer never pauses                                         |
| No duplicate submissions or results                                 | p. 5                  | Row lock (`AttemptFinalizer.LockAsync`), `xmin` concurrency token, unique indexes on attempts and results                                                                          |
| Automatic evaluation                                                | p. 5                  | `backend/Services/Scoring.cs` (marks, percentage, pass/fail); unit tested in `ScoringTests.cs`                                                                                     |
| Configured marking rules (default: zero marks)                      | p. 5                  | Per exam `WrongAnswerPenalty` and `UnansweredPenalty` (default 0) applied by `Scoring.Evaluate`; the total never goes below 0                                                      |
| Results visibility                                                  | p. 5                  | `ResultService`: students see published results only, examiners their exams, admins all                                                                                            |
| Browser activity monitoring                                         | p. 3, p. 5            | `frontend/src/hooks/useExamMonitor.js` → `MonitoringService`; logs, live monitor and dashboard counts                                                                              |
| Paper lock, compulsory full screen (extra)                          | —                     | `frontend/src/hooks/usePaperLock.js`: the paper is blurred behind a blocking dialog while the student is in another tab or app, or out of full screen                              |
| Webcam recording (extra, per exam)                                  | —                     | `frontend/src/hooks/useCameraRecorder.js` records 30-second clips → `POST /student/attempts/{id}/camera-clips`; examiners watch them in the live monitor                           |
| Watermark, tamper guard, no printing (extra)                        | —                     | `Proctoring.jsx` watermark with name, email and attempt; `useTamperGuard.js` reloads the original paper if the page is changed in DevTools                                         |
| Centralized errors and validation                                   | p. 6, p. 12           | DTO validation attributes + `backend/Errors/ApiExceptionHandler.cs` (ProblemDetails); matching validation in the React forms                                                       |
| Passwords and secrets                                               | p. 3, p. 12           | PBKDF2 hashes; secrets only in `.env` / user secrets (git-ignored); JWT secret length checked at startup                                                                           |

Architecture, design patterns and decisions: **[docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)**.

### Problem statement coverage

- [x] **Feature 1, authentication and users** (p. 3): `AuthController` + `TokenService` (JWT), `UsersController` +
      `UserService` (create, update, deactivate, PBKDF2 hashes); `UsersPage.jsx`
- [x] **Feature 2, subjects and question bank** (p. 4): `SubjectsController`, `QuestionsController` + `QuestionService`
      (4-option MCQ, marks, difficulty); students only get `AttemptOptionDto`, which has no correct answer
- [x] **Feature 3, exam creation and scheduling** (p. 4): `ExamsController` + `ExamService` (questions, marks, window,
      optional duration, students, publish) and rules 1–7 in the table above; `ExamFormPage.jsx`
- [x] **Feature 4, student exam interface** (p. 5): `StudentController` + `AttemptService`; `TakeExamPage.jsx` and
      `pages/student/` (navigation, answered status, server countdown, confirmed submit, resume after a refresh or a
      lost connection)
- [x] **Feature 5, evaluation and results** (p. 5): `Scoring`, `AttemptFinalizer` (one result per attempt),
      `ResultService` + `ResultsController`; `ResultsPage.jsx`, `MyResultsPage.jsx`
- [x] **Feature 6, browser activity monitoring** (p. 5): `useExamMonitor.js` → `POST /student/attempts/{id}/activity`
      → `MonitoringService` (event, time, student, exam, attempt, warning shown); `ActivityLogsPage.jsx`
- [x] **Feature 7, dashboard** (p. 6): `GET /dashboard` → `DashboardService` (examiners see only their own exams);
      `DashboardPage.jsx`
- [x] **Expected deliverables** (p. 12)
  - [x] Source code (1, 2): this repository (`backend/`, `frontend/`, `tests/`)
  - [x] Database schema and EF Core migrations (3): [section 7](#7-database-schema),
        [`docs/ER-DIAGRAM.md`](docs/ER-DIAGRAM.md), [`backend/Migrations`](backend/Migrations)
  - [x] README with prerequisites, configuration and setup (4): [section 4](#4-installation),
        [`docs/HOW-TO-RUN.md`](docs/HOW-TO-RUN.md)
  - [x] Postman collection (5, p. 7): [`docs/postman`](docs/postman/ExamSphere.postman_collection.json), every endpoint
        group and the required negative cases
  - [x] Swagger / OpenAPI (6): `/swagger` in Development, [`docs/API-DOCUMENTATION.md`](docs/API-DOCUMENTATION.md)
  - [x] Working application (7): [section 4](#4-installation), [section 6](#6-screenshots)
  - [x] Demo credentials (8): [section 2](#2-demo-credentials)
  - [x] Architecture and decisions (9): [`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md)
  - [x] No real passwords or secrets committed: only `.env.example` templates

## Project structure

```text
├── backend/                      ASP.NET Core Web API (ExamSphere.Api)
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
│   └── src/                      api, auth, components, hooks, pages, utils
├── docs/                         API, ER diagram, architecture, how to run, Postman, env templates, screenshots
└── .github/workflows/ci.yml      Build, analyzers, format, tests, lint, Prettier
```

## Quality checks

The CI workflow ([`.github/workflows/ci.yml`](.github/workflows/ci.yml)) runs these checks, and every merge was also
checked locally with the same commands:

- Backend: `dotnet build --warnaserror` with .NET analyzers, `dotnet format --verify-no-changes`, `dotnet test`
- Frontend: `oxlint --deny-warnings`, `prettier --check`, `node --test` (time zone conversion), `vite build`

Development used feature branches (`feature/auth`, `feature/question-bank`, `feature/exams`, `feature/exam-attempts`,
`feature/monitoring-dashboard`, `feature/frontend`, `feature/exam-integrity`) merged through pull requests.

## 8. Future Improvements

- Question types beyond single-answer MCQ (multiple answers, numeric, descriptive with manual grading).
- Question shuffling per student and random question pools.
- Student groups/batches for bulk assignment; CSV import of users and questions.
- Real-time live monitor with SignalR instead of polling.
- Refresh tokens and password reset by email.
- Scalability: run the auto-submit worker as a separate service (or use PostgreSQL `SKIP LOCKED` batches across
  several API instances), cache dashboards, add pagination to all list endpoints, and move activity logs to a
  time-partitioned table.
- Docker Compose for one-command setup, integration tests with Testcontainers, and end-to-end tests with Playwright.
- Webcam clips: move the videos from PostgreSQL to object storage (S3 or Azure Blob) with a retention policy. They
  are kept in the database for the hackathon so that one backup covers everything; a student-hour is about 54 MB.
