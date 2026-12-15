# Invigilo – Online Examination & Monitoring System

![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet&logoColor=white)
![PostgreSQL 18](https://img.shields.io/badge/PostgreSQL-18-4169E1?logo=postgresql&logoColor=white)
![React 19](https://img.shields.io/badge/React-19-20232A?logo=react)
![Node.js 24 and 26](https://img.shields.io/badge/Node.js-24_%7C_26-5FA04E?logo=nodedotjs&logoColor=white)
![Docker Compose](https://img.shields.io/badge/Docker-Compose-2496ED?logo=docker&logoColor=white)

**Start here:** [Prerequisites and versions](#prerequisites-and-versions) · [Run with Docker](#run-with-docker) · [Run it locally](#run-it-locally) ·
[Check that it works](#check-that-it-works) · [Demo accounts](#2-demo-credentials) · [Screenshots](#6-screenshots)

**Documentation:** [How to run and troubleshooting](docs/HOW-TO-RUN.md) · [API](docs/API-DOCUMENTATION.md) ·
[Architecture](docs/ARCHITECTURE.md) · [Database](docs/ER-DIAGRAM.md) · [Load test](docs/BENCHMARKS.md)

A full-stack online examination platform built with **ASP.NET Core 10**, **Entity Framework Core**, **PostgreSQL** and
**React**. Administrators manage users and subjects, examiners build question banks and schedule exams, and students
take timed MCQ exams that the **server** starts, times, auto-submits and evaluates. Browser activity is recorded during
the exam as review signals for examiners. On camera exams a pre-exam system check starts the camera and microphone and
takes three identity photos, and in-browser AI face, phone and voice checks flag a missing face, a second person, a
phone in view or speech. Optionally, the server also has Claude review a webcam snapshot every 30 seconds.

The problem statement calls the product **ExamSphere**. This project is named **Invigilo** (from _invigilate_) so it
is easy to tell apart from other submissions; the features follow the problem statement as written.

Built for **RST DevSprint 2026** (RICR, Raj School of Technology, Bhopal) by **Ayush Kumar**.

| Student: exam screen                                                | Examiner: live monitor                                |
| ------------------------------------------------------------------- | ----------------------------------------------------- |
| ![Student exam screen](docs/screenshots/09-student-exam-screen.png) | ![Live monitor](docs/screenshots/06-live-monitor.png) |

---

## 1. Problem Statement

Institutions need to run online exams where:

- only the right people can create, assign, take and review exams (role-based access enforced by the backend);
- exams open and close on schedule, and a student's time limit cannot be bypassed by changing the device clock,
  refreshing the page or closing the browser;
- answers are saved continuously and evaluated automatically and fairly;
- examiners get an overview of participation, results and suspicious activity (tab switches, full-screen exits,
  copy/paste and, on camera exams, a missing face, a second person, a phone in view or a voice) without claiming to
  prevent cheating.

Invigilo solves this with a server-authoritative exam engine and role-specific web interfaces.

### Features by role

| Role         | What they can do                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                        |
| ------------ | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| **Admin**    | Dashboard of the whole system · create/edit users, import them from CSV, change roles, activate/deactivate · manage subjects and student groups · create exams for an examiner (from that examiner's question bank) and manage every exam · view all questions, results and activity logs (CSV export)                                                                                                                                                                                                                                                                                  |
| **Examiner** | Own question bank (MCQ, 4 options, marks, difficulty, CSV import) · create and schedule exams (optionally with webcam recording and per-student shuffling) · assign students one by one or a whole student group · publish exams and results · real-time live monitor with camera clips (with audio), the three identity photos, AI face/phone/voice check counts, AI review flags and a sortable review priority · warn a student or end their exam · results and activity logs (CSV export)                                                                                           |
| **Student**  | See assigned exams · start within the scheduled window · pre-exam screen with candidate details, instructions and a declaration; on camera exams an automatic camera and microphone check and three identity photos · computer-based test (CBT) screen with autosave, question palette and mark for review · server-based countdown · compulsory full screen · AI face, phone and voice checks on camera exams (plus the optional AI webcam review) · paper blurred while away from the exam · keeps working through internet cuts · exam summary before submit · see published results |

Every user can change their own password, which logs them out everywhere else.

## 2. Demo credentials

Created automatically on the first start of the API (development seed data only):

| Role     | Email                    | Password       |
| -------- | ------------------------ | -------------- |
| Admin    | `admin@invigilo.test`    | `Admin@123`    |
| Examiner | `examiner@invigilo.test` | `Examiner@123` |
| Student  | `student1@invigilo.test` | `Student@123`  |
| Student  | `student2@invigilo.test` | `Student@123`  |

The seed also creates two subjects, 15 questions, the student group **BCA Semester 5** with both students, and four
exams that are assigned to both of them:

| Exam                      | State                                   | What it shows                                                                                                                         |
| ------------------------- | --------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------- |
| C# and Web Basics Quiz    | Active now, 30 minutes, **no webcam**   | The whole student flow on any laptop, even one without a camera                                                                       |
| Aptitude Quiz with Webcam | Active now, 15 minutes, webcam required | Camera recording, and the clips in the examiner's live monitor                                                                        |
| Mathematics Unit Test     | Starts tomorrow                         | A student cannot start before the scheduled time (`403`)                                                                              |
| Data Structures Mock Test | Ended an hour ago, results published    | `student1` was auto-submitted at the deadline and scored 5/10 (passed); `student2` never started, and starting now is refused (`403`) |

## 3. Tech Stack

| Layer          | Technology                                                                                                                          |
| -------------- | ----------------------------------------------------------------------------------------------------------------------------------- |
| Backend        | C#, ASP.NET Core 10 Web API (controllers), SignalR, `BackgroundService` for auto-submit and AI review                               |
| ORM / Database | Entity Framework Core 10 (code-first migrations), PostgreSQL (Npgsql)                                                               |
| Authentication | JWT bearer tokens, PBKDF2 password hashing (`PasswordHasher`), role-based authorization                                             |
| Frontend       | React 19, React Router, Vite, plain CSS design system, SignalR client                                                               |
| API docs       | Swagger / OpenAPI (Swashbuckle) and a Postman collection                                                                            |
| AI proctoring  | MediaPipe Tasks Vision in the browser: BlazeFace and EfficientDet-Lite0 detectors; optional Claude review with the Anthropic C# SDK |
| Testing        | xUnit unit tests, API integration tests on PostgreSQL, `node --test` for the frontend rules                                         |
| Code quality   | .NET analyzers (`latest-recommended`) + `dotnet format`, Oxlint + Prettier, GitHub Actions workflow                                 |
| Containers     | Multi-stage Docker images running as non-root users, Docker Compose for the local demo                                              |

## 4. Installation

There are two ways to run Invigilo. **Docker** is the shortest: besides Docker it needs only Git, not .NET, Node.js or PostgreSQL. The **local** way is
for reading and changing the code. Full guide with troubleshooting: **[docs/HOW-TO-RUN.md](docs/HOW-TO-RUN.md)**.

### Prerequisites and versions

| Tool                                                          | Needed                                                                      | Tested with                                  | Check                             |
| ------------------------------------------------------------- | --------------------------------------------------------------------------- | -------------------------------------------- | --------------------------------- |
| [.NET SDK](https://dotnet.microsoft.com/download/dotnet/10.0) | 10.0, any version                                                           | 10.0.100 and 10.0.405                        | `dotnet --version`                |
| [PostgreSQL](https://www.postgresql.org/download/)            | 14 or newer                                                                 | 14.25 and 18.4                               | `psql --version`, or open pgAdmin |
| [Node.js](https://nodejs.org/en/download)                     | 22.22 or newer                                                              | 22.24, 24 and 26.8.1                         | `node --version`                  |
| npm                                                           | 10 or newer (comes with Node.js)                                            | 10.9.9 and 11.19.0                           | `npm --version`                   |
| [Git](https://git-scm.com/downloads)                          | Any recent version                                                          | 2.55.0                                       | `git --version`                   |
| [Docker](https://docs.docker.com/get-started/get-docker/)     | Only for the Docker way: any version with Compose v2 or newer               | Engine 29.5.2, Compose 5.8.1 (Colima 0.10.3) | `docker compose version`          |
| Browser                                                       | A current desktop browser; camera exams also need a webcam and a microphone | Chrome 159                                   |                                   |

Tested on macOS 27 (Apple M1) and on a clean Linux machine (a container with .NET SDK 10.0.100, PostgreSQL 14 and Node.js
22). The commands are for the terminal on macOS or Linux, or Git Bash on Windows. In **Windows PowerShell** two of them
are different, and the PowerShell version is shown below them. The exact package versions are in [`backend/Invigilo.Api.csproj`](backend/Invigilo.Api.csproj) and
[`frontend/package-lock.json`](frontend/package-lock.json).

### Run with Docker

Start Docker Desktop (or Colima) first: `docker info` must show no error.
**Windows:** use Git Bash, which comes with Git for Windows, or PowerShell with the changes shown below the commands.

```bash
git clone https://github.com/shaunmortal/RST_DevSprint_AyushKumar.git
cd RST_DevSprint_AyushKumar
printf 'POSTGRES_PASSWORD=%s\nJWT_SECRET=%s\n' "$(openssl rand -hex 24)" "$(openssl rand -hex 24)" > .env
docker compose up --build --wait
```

In PowerShell, use this instead of the `printf` line:

```powershell
"POSTGRES_PASSWORD=$((New-Guid).ToString('N'))", "JWT_SECRET=$((New-Guid).ToString('N'))" | Set-Content .env
```

The third command writes random secrets to `.env` (git-ignored; the keys are explained in [`.env.example`](.env.example)).
The last one builds the images, starts PostgreSQL, the API and the web app, and returns once the API is healthy (the
first build takes a few minutes). Then open **`http://localhost:3000`** and sign in with a [demo account](#2-demo-credentials).

If port 3000 or 8080 is already used by another project, add `DOCKER_WEB_PORT=3001` or `DOCKER_API_PORT=8081` to `.env`
and run the last command again. To stop everything, run `docker compose down`; add `-v` to delete the database too.

This is a **local demo setup, not a production deployment**: the API runs in Development (migrations, demo data,
Swagger UI, plain HTTP) and both ports only accept connections from this computer. Details:
[docs/HOW-TO-RUN.md](docs/HOW-TO-RUN.md#11-run-with-docker).

### Run it locally

**Windows:** use Git Bash, which comes with Git for Windows, or PowerShell with the changes shown below the commands.

#### 1. Start PostgreSQL

You need the password of a user that can create databases, usually `postgres`. The API creates
the `invigilo` database itself.

#### 2. How to run the backend

```bash
git clone https://github.com/shaunmortal/RST_DevSprint_AyushKumar.git
cd RST_DevSprint_AyushKumar/backend
cp .env.example .env
```

Open `backend/.env` and set two values:

- `DATABASE_CONNECTION_STRING`: replace `<your-postgres-password>` with your PostgreSQL password. If your user is not
  `postgres` (Homebrew on macOS uses your macOS account name), change `Username=postgres` too.
- `JWT_SECRET`: paste the output of `openssl rand -base64 48`, or any random text of at least 32 characters.

If Git says `Repository not found`, sign in with a GitHub account that has access to the repository, or use
**Code > Download ZIP** on GitHub.

```bash
dotnet run --launch-profile http
```

On the first start the API creates the database, applies the migrations and adds the demo data. It is ready when the
terminal shows `Now listening on: http://localhost:5080`; leave this terminal open. One red `fail` line about the database
`invigilo` before that is normal: the API looks for the database and then creates it.

With Visual Studio, .NET 10 needs version 2026. Create `backend/.env` first, open `backend/Invigilo.Api.csproj`, choose the
`http` profile and press F5; no browser window opens. With an older Visual Studio, use the command above.

#### 3. How to run the frontend

In a second terminal, from the repository root:

```bash
cd frontend
cp .env.example .env
npm ci
npm run dev
```

Open **`http://localhost:5173`** and sign in with a [demo account](#2-demo-credentials).

- `Port 5173 is already in use`: stop the `npm run dev` of the other project first. The API accepts only this address.
- PowerShell says that running scripts is disabled: type `npm.cmd ci` and `npm.cmd run dev`.
- Anything else: [Troubleshooting](docs/HOW-TO-RUN.md#troubleshooting).

### Addresses

| What       | Run locally                          | Run with Docker                      |
| ---------- | ------------------------------------ | ------------------------------------ |
| Web app    | `http://localhost:5173`              | `http://localhost:3000`              |
| API        | `http://localhost:5080/api`          | `http://localhost:8080/api`          |
| Swagger UI | `http://localhost:5080/swagger`      | `http://localhost:8080/swagger`      |
| Health     | `http://localhost:5080/health/ready` | `http://localhost:8080/health/ready` |

### Check that it works

1. Open the health address: the answer contains `"status":"Healthy"`.
2. Sign in as `student1@invigilo.test` and start **C# and Web Basics Quiz**. It needs no webcam.
3. In a second tab, sign in as `examiner@invigilo.test`, open the same exam and choose **Live monitor**. The student's
   progress and every tab switch appear there. Each tab keeps its own login.
4. Submit the exam as the student. The marks are now under **Results** for the examiner, and the student sees them after
   the examiner publishes the results.

Then run the automated tests in a new terminal, from the repository root. They need the .NET SDK and Node.js, also when
the app runs in Docker. The integration tests also need a PostgreSQL server on this computer (the one in Docker accepts
no connections from outside); without one, leave out the `export` line and they are skipped.

```bash
export TEST_DATABASE_CONNECTION_STRING='Host=localhost;Port=5432;Username=postgres;Password=<your-postgres-password>'
dotnet test tests/Invigilo.Api.Tests
cd frontend
npm test
```

In PowerShell, the first line is
`$env:TEST_DATABASE_CONNECTION_STRING = 'Host=localhost;Port=5432;Username=postgres;Password=<your-postgres-password>'`.

| Command                                | Expected result                                                                     |
| -------------------------------------- | ----------------------------------------------------------------------------------- |
| `dotnet test tests/Invigilo.Api.Tests` | 402 passed (334 unit, 68 integration). Without the variable: 334 passed, 68 skipped |
| `npm test` in `frontend/`              | 99 passed                                                                           |

The integration tests create their own database and drop it afterwards. What they cover: [Quality checks](#quality-checks).
There are also browser tests with Playwright: [how to run them](docs/HOW-TO-RUN.md#end-to-end-tests).

### Environment variables

| File                                             | Variables                                                                                                 |
| ------------------------------------------------ | --------------------------------------------------------------------------------------------------------- |
| [`backend/.env.example`](backend/.env.example)   | `DATABASE_CONNECTION_STRING`, `JWT_SECRET`, `API_PORT`, `FRONTEND_ORIGIN`, `ANTHROPIC_API_KEY` (optional) |
| [`frontend/.env.example`](frontend/.env.example) | `REACT_APP_API_URL`, `REACT_APP_ENV`, `REACT_APP_TIME_ZONE`                                               |

Copies are in [`docs/backend-env-example.env`](docs/backend-env-example.env) and
[`docs/frontend-env-example.env`](docs/frontend-env-example.env). Real `.env` files are git-ignored.

## 5. API Endpoints

Complete reference with request/response examples and error handling: **[docs/API-DOCUMENTATION.md](docs/API-DOCUMENTATION.md)**.
Postman collection (109 requests, each with tests): **[docs/postman/Invigilo.postman_collection.json](docs/postman/Invigilo.postman_collection.json)**.

**Authentication:** `POST /api/auth/login` returns a JWT (8 hours). Send it as `Authorization: Bearer <token>`.
Every request re-checks that the user is still active and has the same role and password. Login is limited to 10 attempts per minute
per IP; answer saves, activity events, camera clips and AI review snapshots have per-student limits. All limits are
configurable ([rate limits](docs/API-DOCUMENTATION.md#rate-limits)).

| Area       | Endpoints                                                                                                                                                                                                                                        | Roles                        |
| ---------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ | ---------------------------- |
| Auth       | `POST /api/auth/login`, `GET /api/auth/me`, `POST /api/auth/change-password`                                                                                                                                                                     | Anonymous / any              |
| Users      | `GET/POST /api/users`, `GET/PUT /api/users/{id}`, `PATCH /api/users/{id}/status`, `POST /api/users/import` (CSV), `GET /api/users/import/template`                                                                                               | Admin                        |
| Subjects   | `GET/POST /api/subjects`, `PUT /api/subjects/{id}`, `DELETE /api/subjects/{id}` (admin)                                                                                                                                                          | Admin, Examiner              |
| Groups     | `GET/POST /api/student-groups`, `PUT/DELETE /api/student-groups/{id}`                                                                                                                                                                            | Admin, Examiner (read)       |
| Questions  | `GET/POST /api/questions` (`?examinerId=` for one examiner's bank), `GET/PUT/DELETE /api/questions/{id}`, `POST /api/questions/import` (CSV), `GET /api/questions/import/template`                                                               | Examiner (own), Admin (view) |
| Exams      | `GET/POST /api/exams`, `GET/PUT/DELETE /api/exams/{id}`, `PUT /api/exams/{id}/students`, `PATCH /api/exams/{id}/publish`, `PATCH /api/exams/{id}/results-publish`, `GET /api/exams/assignable-students`                                          | Examiner (own), Admin (all)  |
| Attempts   | `GET /api/student/exams`, `POST /api/student/exams/{examId}/attempt` (start or resume), `POST /api/student/attempts/{id}/submit`                                                                                                                 | Student                      |
| Answers    | `PUT /api/student/attempts/{id}/answers`                                                                                                                                                                                                         | Student                      |
| Results    | `GET /api/student/results` (own, published), `GET /api/results?examId=`, `GET /api/results/export?examId=` (CSV)                                                                                                                                 | Student / Examiner, Admin    |
| Monitoring | `POST /api/student/attempts/{id}/activity`, `POST /api/student/attempts/{id}/ai-snapshots` (optional AI review), `GET /api/monitoring/logs`, `GET /api/monitoring/logs/export` (CSV), `GET /api/monitoring/exams/{examId}`, `GET /api/dashboard` | Student / Examiner, Admin    |
| Webcam     | `POST /api/student/attempts/{id}/camera-clips`, `GET /api/monitoring/attempts/{id}/camera-clips`, `GET /api/monitoring/camera-clips/{clipId}`                                                                                                    | Student / Examiner, Admin    |
| Identity   | `POST /api/student/attempts/{id}/identity-photos`, `GET /api/monitoring/attempts/{id}/identity-photos`, `GET /api/monitoring/attempts/{id}/identity-photos/{pose}`                                                                               | Student / Examiner, Admin    |
| Actions    | `POST /api/monitoring/attempts/{id}/warnings`, `POST /api/monitoring/attempts/{id}/end` (20 per minute per examiner)                                                                                                                             | Examiner (own exams), Admin  |
| Real time  | SignalR hub `/hubs/monitor`: `WatchExam(examId)` (live monitor), `JoinAttempt(attemptId)` (student's exam page)                                                                                                                                  | Examiner, Admin / Student    |
| Health     | `GET /health/live` (process up), `GET /health/ready` (database reachable, `503` if not)                                                                                                                                                          | Anonymous                    |

The lists of users, questions, results and activity logs take `?page=` and `?pageSize=` and then send the number of all
rows in `X-Total-Count` ([pages](docs/API-DOCUMENTATION.md#pages-of-long-lists)).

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
      "selectedOptionId": null,
      "markedForReview": false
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

**Admin dashboard.** Users, exam status, results, exam activity and the camera and AI checks across the whole system.

![Admin dashboard](docs/screenshots/02-admin-dashboard.png)

**Question bank (examiner).** Filter by subject, difficulty or text; each MCQ has four options and one correct answer.

![Question bank](docs/screenshots/03-question-bank.png)

**Create exam (examiner).** Schedule, optional duration, questions in the order ticked, passing marks and assigned students.

![Create exam form](docs/screenshots/04-create-exam.png)

**Exam results (examiner).** Marks, percentage and pass/fail for every submitted attempt.

![Exam results](docs/screenshots/05-exam-results.png)

**Live monitor (examiner).** Progress, review priority with its reasons, face, phone and AI review flags, camera clips and
activity counts per student, updated as soon as something changes.

![Live monitor](docs/screenshots/06-live-monitor.png)

**Activity log (examiner).** Every recorded event with the warning the student saw.

![Activity log](docs/screenshots/07-activity-log.png)

**My exams (student).** Start, resume or view the result of each assigned exam.

![Student exam list](docs/screenshots/08-student-my-exams.png)

**Exam screen (student).** Laid out like a computer-based test: time left from the server, the marking scheme of each question, a question palette with the five CBT states and mark for review.

![Student exam screen](docs/screenshots/09-student-exam-screen.png)

**My results (student).** Shown only after the examiner publishes the results.

![Student results](docs/screenshots/10-student-results.png)

**Student groups (examiner).** A whole class is added to an exam in one step; single students can still be ticked or
unticked.

![Manage the students of an exam with a student group](docs/screenshots/11-student-groups.png)

**User import (admin).** Every problem is listed with its line in the file, and nobody is imported until the whole file is
correct.

![Import users from CSV](docs/screenshots/12-user-import.png)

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
    StudentGroups ||--o{ StudentGroupMembers : has
    Users ||--o{ StudentGroupMembers : "member of"
    Examinations ||--o{ ExamAttempts : "attempted in"
    Users ||--o{ ExamAttempts : student
    ExamAttempts ||--o{ StudentAnswers : saves
    ExamAttempts ||--o| ExamResults : "evaluated as"
    ExamAttempts ||--o{ ExamActivityLogs : records
    ExamAttempts ||--o{ CameraClips : "webcam clips"
    ExamAttempts ||--o{ IdentityPhotos : "identity photos"
```

15 tables: the 11 from the brief (`Users`, `Subjects`, `Questions`, `QuestionOptions`, `Examinations`, `ExamQuestions`,
`ExamAssignments`, `ExamAttempts`, `StudentAnswers`, `ExamResults`, `ExamActivityLogs`), `StudentGroups` and
`StudentGroupMembers`, and `CameraClips` and `IdentityPhotos` for the optional webcam recording. Migrations: [`backend/Migrations`](backend/Migrations).

## How the key rules are enforced

Pages refer to the problem statement PDF; — marks additions beyond it.

| Requirement                                                         | Problem statement     | Implementation                                                                                                                                                                                  |
| ------------------------------------------------------------------- | --------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Role-based access on the backend                                    | p. 3, p. 6            | `[Authorize(Roles = ...)]` on every controller + ownership checks in services (`ExamAccess.VisibleTo`, `QuestionService`, `AttemptService`)                                                     |
| Not available before start, opens by itself, cannot start after end | p. 4 rules 1–3, p. 13 | `AttemptService.StartOrResumeAsync` with `ExamSchedule.StatusAt` on the server clock                                                                                                            |
| Duration = earliest of (start + duration) and exam end              | p. 4 rule 5           | `ExamSchedule.AttemptDeadline`, stored on the attempt; unit tested in `tests/Invigilo.Api.Tests/ExamScheduleTests.cs`                                                                           |
| Assigned students or student groups                                 | p. 4                  | `StudentGroupService`; adding a group to an exam ticks its active students, and the exam keeps its own list, so a later change of the group does not touch it                                   |
| Auto-finalize at the deadline, even if the browser closed           | p. 4 rule 4, p. 13    | `backend/Services/AutoSubmitService.cs` (background service, every 5 s) + finalize-on-request after the deadline                                                                                |
| Server time is authoritative                                        | p. 4 rule 6, p. 13    | Deadlines and event times use `TimeProvider` on the server; the React countdown is corrected with `serverNowUtc`, cannot gain time from a changed device clock and is display only              |
| An edit cannot change a running attempt's window                    | —                     | Exam row lock: edits take `FOR UPDATE`, starts take `FOR SHARE` (`ExamService.EnsureNoAttemptsAsync`, `AttemptService.StartOrResumeAsync`)                                                      |
| UTC storage, display in the configured time zone                    | p. 4 rule 7           | `timestamptz` columns in UTC; `frontend/src/utils/timeZone.js` shows and reads times in `REACT_APP_TIME_ZONE` (e.g. `Asia/Kolkata`), or the browser's zone if unset                             |
| Save/update answers, state kept after refresh                       | p. 5                  | `PUT /student/attempts/{id}/answers` (upsert) + local backup and re-sync on the exam page; the start endpoint resumes the attempt                                                               |
| Network interruption                                                | p. 5                  | `ConnectionBanner.jsx`: offline time, answers waiting on the device, leave-page warning; answers sent on reconnect; the timer never pauses                                                      |
| No duplicate submissions or results                                 | p. 5                  | Row lock (`AttemptFinalizer.LockAsync`), `xmin` concurrency token, unique indexes on attempts and results                                                                                       |
| Automatic evaluation                                                | p. 5                  | `backend/Services/Scoring.cs` (marks, percentage, pass/fail); unit tested in `ScoringTests.cs`                                                                                                  |
| Configured marking rules (default: zero marks)                      | p. 5                  | Per exam `WrongAnswerPenalty` and `UnansweredPenalty` (default 0) applied by `Scoring.Evaluate`; the total never goes below 0                                                                   |
| Per-student question and option order (extra)                       | —                     | `AttemptShuffle.cs`: random seed per attempt, Fisher-Yates with SplitMix64; same order on resume, ids unchanged so scoring is unaffected; `AttemptShuffleTests.cs`                              |
| Mark for review (extra)                                             | —                     | `StudentAnswers.MarkedForReview`, saved on the server and shown in the question palette; a mark never changes the score (`Scoring.SelectedOptions`, `ScoringTests.cs`)                          |
| Results visibility                                                  | p. 5                  | `ResultService`: students see published results only, examiners their exams, admins all                                                                                                         |
| Browser activity monitoring                                         | p. 3, p. 5            | `frontend/src/hooks/useExamMonitor.js` → `MonitoringService`; logs, live monitor and dashboard counts                                                                                           |
| Real-time live monitor (extra)                                      | —                     | `MonitorHub` + `MonitorNotifier` push only "exam changed" (throttled per attempt); the page re-reads `GET /monitoring/exams/{id}`, polling every 30 s as a fallback                             |
| Examiner warning and early end (extra)                              | —                     | `ExaminerActionService`: own exams only, attempt row lock, `AttemptFinalizer` marks saved answers; who and why go to the activity log and the student's page                                    |
| Paper lock, compulsory full screen (extra)                          | —                     | `frontend/src/hooks/usePaperLock.js`: the paper is blurred behind a blocking dialog while the student is in another tab or app, or out of full screen                                           |
| Webcam recording (extra, per exam)                                  | —                     | `frontend/src/hooks/useCameraRecorder.js` records 30-second clips, with sound if a microphone is on → `POST /student/attempts/{id}/camera-clips`; examiners watch them in the live monitor      |
| Pre-exam system check (extra, camera exams)                         | —                     | Full-page check: camera and microphone start without a button, three identity photos are taken; the same stream continues into the paper                                                        |
| Identity photos (extra, camera exams)                               | —                     | `IdentityPhotoService` + `IdentityPhotoRules` (JPEG signature, 150 KB, three poses, once per attempt); visible to the exam's examiner and admins only                                           |
| Recording retention (extra)                                         | —                     | `backend/Retention`: clips and photos are deleted 30 days after the exam ended (configurable); marks and the activity log stay                                                                  |
| Voice detection (extra, camera exams)                               | —                     | `frontend/src/proctoring/voiceRules.js`: speech band above the room baseline, one `VoiceDetected` event per episode; never changes marks                                                        |
| AI face and phone checks (extra, camera exams)                      | —                     | `frontend/src/proctoring/` (MediaPipe in the browser) + `useFaceMonitor.js` → activity events; `IntegrityReview.cs` ranks students for review                                                   |
| AI webcam review (extra, optional, camera exams)                    | —                     | `useAiSnapshots.js` → `POST /student/attempts/{id}/ai-snapshots` → bounded in-memory queue → `backend/AiProctoring/AiSnapshotWorker.cs` → Claude → `AiFlag` events, pushed to the live monitor  |
| Watermark, tamper guard, no printing (extra)                        | —                     | `Proctoring.jsx` watermark with name, email and attempt; `useTamperGuard.js` reloads the original paper if the page is changed in DevTools                                                      |
| CSV import of questions and users: same rules, all or nothing       | —                     | `QuestionImportService` and `UserImportService` check every row with the rules of a single new question or user; one `SaveChanges`; tested in `QuestionImportTests.cs` and `UserImportTests.cs` |
| CSV exports that open safely in Excel                               | —                     | `backend/Services/Csv`: RFC 4180 quoting, UTF-8 BOM, `'` before cells starting with `=` `+` `-` `@`; tested in `CsvWriterTests.cs`                                                              |
| Centralized errors and validation                                   | p. 6, p. 12           | DTO validation attributes + `backend/Errors/ApiExceptionHandler.cs` (ProblemDetails); matching validation in the React forms                                                                    |
| Passwords and secrets                                               | p. 3, p. 12           | PBKDF2 hashes; secrets only in `.env` / user secrets (git-ignored); JWT secret length checked at startup                                                                                        |
| Own password change (extra)                                         | —                     | `AuthService.ChangePasswordAsync`: needs the current password, ends every other session, cannot undo a reset by an admin at the same moment                                                     |
| Security headers                                                    | —                     | `backend/Security/SecurityHeaders.cs`: `nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer` on every response, strict CSP on `/api`                                               |
| Request log and error tracing                                       | —                     | `RequestLoggingMiddleware`: one structured line per request (method, path, status, ms, user, trace id); the same `traceId` is in every error body                                               |

Architecture, design patterns and decisions: **[docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)**.

### Problem statement coverage

- [x] **Feature 1, authentication and users** (p. 3): `AuthController` + `TokenService` (JWT), `UsersController` +
      `UserService` (create, update, deactivate, PBKDF2 hashes); `UsersPage.jsx`
- [x] **Feature 2, subjects and question bank** (p. 4): `SubjectsController`, `QuestionsController` + `QuestionService`
      (4-option MCQ, marks, difficulty); students only get `AttemptOptionDto`, which has no correct answer
- [x] **Feature 3, exam creation and scheduling** (p. 4): `ExamsController` + `ExamService` (questions, marks, window,
      optional duration, students or student groups, publish) and rules 1–7 in the table above; `ExamFormPage.jsx`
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
  - [x] Postman collection (5, p. 7): [`docs/postman`](docs/postman/Invigilo.postman_collection.json), every endpoint
        group and the required negative cases
  - [x] Swagger / OpenAPI (6): `/swagger` in Development, [`docs/API-DOCUMENTATION.md`](docs/API-DOCUMENTATION.md)
  - [x] Working application (7): [section 4](#4-installation), [section 6](#6-screenshots)
  - [x] Demo credentials (8): [section 2](#2-demo-credentials)
  - [x] Architecture and decisions (9): [`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md)
  - [x] No real passwords or secrets committed: only `.env.example` templates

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
| `VoiceDetected` | Speech-level sound lasts about 2 seconds within 4 seconds; the episode ends after 5 seconds of quiet      | "Talking is not permitted"     |
| `MicrophoneOff` | The microphone track ends or is muted during the exam                                                     | Microphone status off          |

The status is a small chip next to the camera preview ("Face check on" while all is well), with a "Microphone: on"
status and a level bar under it. The pre-exam screen tells the student about the checks, and the student ticks a
declaration before the exam can start.

**Pre-exam system check.** "Start exam" or "Resume" opens a full-page screen, like a computer-based test centre:
candidate details (name, email, exam, subject, duration, window and marking rules), the instructions and the declaration
"I have read the instructions. I understand that my camera, microphone and activity are monitored and recorded during
this examination." On camera exams the camera and microphone start as soon as the screen opens; the browser's own
permission prompt is the only prompt. Checklist rows for the camera, the microphone and the face show passed or failed
with recovery text (permission denied, no device, device in use). The student then takes three identity photos: looking
straight at the camera, head turned slightly left and head turned slightly right. A photo is taken automatically when
exactly one face holds the pose for about a second (head yaw from the BlazeFace eye and nose keypoints, rules in
`frontend/src/proctoring/poseRules.js`), with a manual "Capture" button after about 10 seconds if the pose cannot be
confirmed; if no face or more than one face is visible, nothing is taken. Each photo is a JPEG of about 320x240, under
150 KB, and can be retaken. A microphone check shows a level meter and measures the room's noise during 3 seconds of
silence; the voice check during the exam uses that baseline. "Start exam" is enabled only when the declaration is ticked
and, on camera exams, the camera, the microphone and the three photos are done. The attempt then starts, the photos are
uploaded, full screen is requested and the same camera stream continues into the paper, so the camera is never switched
off in between. On a resume with the photos already stored, only the camera and microphone check runs again.

- **On the device.** BlazeFace (short range) looks for faces about once a second and EfficientDet-Lite0, limited to the
  "cell phone" class, looks for a phone every 2 seconds. Frames are analysed in the browser; only the event (type, a
  short detail, how long the condition had lasted when it was recorded) goes to
  `POST /api/student/attempts/{id}/activity`, the endpoint the browser events already use. No extra pictures are
  uploaded.
- **One event per episode.** The pure rules in `frontend/src/proctoring/faceRules.js` start an episode only after its
  condition has lasted (the times above) and end it after 3 clean checks in a row. A glance down or one bad frame
  records nothing, and a long absence is one event, not one per second. Every threshold is a named constant there, so
  it can be tuned; the rules are unit tested with `npm test`.
- **Calibrated per student.** The first 5 confident, roughly frontal frames give the student's own head pose, so a
  webcam above or beside the screen does not count as looking away. Looking up is not counted.
- **Loaded only when needed.** MediaPipe is a separate chunk imported only on camera exams. The WebAssembly runtime
  (about 11 MB) is served by the app itself from the npm package, so no CDN is involved; the two models (about 5 MB)
  are not in the package and are downloaded from Google's model storage when the exam starts. The package is pinned to
  `0.10.35` because releases from 1.0.0 on also send usage metrics to Google.
- **Never blocks the exam.** If the files cannot be downloaded or a check fails, one `FaceCheckOff` event is recorded
  with the reason, the chip says "Face check unavailable" and the exam goes on.

**Review priority.** With many students in the live monitor, `backend/Services/IntegrityReview.cs` ranks each attempt
by its events: 5 points for a phone, a second person, a tampered page or an AI review flag; 2 for a missing face, a tab
switch, a full-screen exit, camera off, face check off, a voice or the microphone off; 1 for looking away, focus loss,
copy/cut/paste or right-click; 0 for a lost connection. **Low** starts at 1 point, **Medium** at 5 and **High** at 10,
and the tooltip names the three event types that weighed most. Examiners can sort the live monitor by it to see whose
clips to check first. It is computed when the monitor is read, never stored, and it **never changes marks**.

**Limits.** These are heuristics, not proof. Poor light, a face at the edge of the frame or an object that looks like a
phone (a remote, a calculator) can cause a false event; a phone kept out of the camera's view is not seen; and the
checks pause while the camera is off. The voice check measures sound in the speech band, so it cannot tell the student
from a second person or a television in the next room, and a whisper below the room's noise is not heard. Every event is a signal for a person to review, together with the camera clips.

## AI webcam review (optional)

On top of the in-browser checks, the server can have **Claude** review webcam snapshots of camera exams through the
[Anthropic API](https://docs.anthropic.com). It is off until a key is configured:

1. Add `ANTHROPIC_API_KEY=<your key>` to `backend/.env`, or with Docker to `.env` in the repository root (create a
   key in the [Claude Console](https://console.anthropic.com)).
2. Restart the API. On exams with `requireCamera`, the pre-exam check page now tells the student about the review in its
   instructions and declaration, and a short notice next to the camera preview says that the AI review is on.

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
  live monitor's "Face / phone" column as soon as it is saved (the worker signals the live monitor over SignalR,
  like any other event) and in the activity logs, and it weighs like a phone in the review priority. Clear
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
├── backend/                      ASP.NET Core Web API (Invigilo.Api)
│   ├── AiProctoring/             Optional AI webcam review: snapshot queue, worker, Claude client
│   ├── Controllers/              Thin HTTP layer
│   ├── Services/                 Business rules, scoring, auto-submit
│   ├── Dtos/                     Request/response records with validation
│   ├── Models/                   EF Core entities
│   ├── Data/                     AppDbContext and seed data
│   ├── Migrations/               EF Core migrations
│   ├── Security/                 JWT, roles, current user
│   ├── Retention/                Deletes old webcam recordings
│   ├── Diagnostics/              Health checks, request log
│   └── Errors/                   Central exception handling
├── tests/Invigilo.Api.Tests/   xUnit unit tests, and API integration tests in Integration/
├── benchmarks/Invigilo.LoadTest/  Load test: a whole class takes an exam at once
├── frontend/                     React + Vite app
│   ├── src/                      api, auth, components, hooks, pages, proctoring, utils
│   └── e2e/                      Browser tests with Playwright
├── docs/                         API, ER diagram, architecture, how to run, Postman, env templates, screenshots
├── docker-compose.yml            Local demo: PostgreSQL, API and web app in containers
└── .github/workflows/ci.yml      Build, analyzers, format, tests, lint, Prettier
```

## Load test

[`benchmarks/Invigilo.LoadTest`](benchmarks/Invigilo.LoadTest) runs a whole exam through the API: N students log
in at the same moment with no think time, list their exams, start the attempt, save 20 answers one request each and
submit; then N attempts are left open to time the auto-submit. Measured on an 8-core Apple M1 laptop that also ran
PostgreSQL and the load generator:

| Students | Requests | Errors |   Wall time |    Req/s | Answer save p95 |    Login p95 | All auto-submitted after close |
| -------: | -------: | -----: | ----------: | -------: | --------------: | -----------: | -----------------------------: |
|       50 |     1200 |      0 |       0.9 s |     1271 |           39 ms |       409 ms |                          5.1 s |
|      200 |     4800 |      0 |       4.7 s |     1013 |          148 ms |      2304 ms |                          3.3 s |
|      500 |    12000 |      0 | 11.6–14.4 s | 835–1032 |      443–592 ms | 4735–5246 ms |                      3.1–4.7 s |

Login is the bottleneck by design (PBKDF2 password hashing is CPU-bound); answer saves stay under 0.6 s at p95 even
with 500 students. Machine, exact commands, all tables and what would change in production:
**[docs/BENCHMARKS.md](docs/BENCHMARKS.md)**.

## Quality checks

The repository is private during the hackathon, and GitHub does not start Actions jobs for it on this account, so the
CI workflow ([`.github/workflows/ci.yml`](.github/workflows/ci.yml)) shows failed runs on GitHub in which no step ran.
Every pull request was therefore checked locally with the same commands before it was merged (last full run on
15 December 2026):

- Backend: `dotnet build --warnaserror` with .NET analyzers, `dotnet format --verify-no-changes`, `dotnet test` (unit
  and integration tests, with a PostgreSQL service container); the load test is built and format-checked the same
  way (not run)
- Frontend: `oxlint --deny-warnings`, `prettier --check`, `node --test` (face, pose and voice check rules, question palette, review
  mark backup, time zone conversion), `vite build`

`dotnet test` runs **334 unit tests** for the pure rules (scoring and marking rules, exam window and deadlines, camera
clip and identity photo rules, review priority, activity event validation, enum names in requests, examiner warnings and
early ends, live monitor signal throttling, answer items and per-student shuffling, CSV reading, writing and question
import, rate limits, security headers, request logging, `.env` parsing, and the AI webcam review's settings, snapshot
checks, Claude answers, flags and worker) and **68 integration tests** (`tests/Invigilo.Api.Tests/Integration`).
`npm test` in `frontend/` runs **99 tests** for the face, head pose and voice check rules, the question palette states,
the offline backup of review marks and monitoring events, the queue that sends those events, and the time zone conversion.

The integration tests run the real API in memory against a new PostgreSQL database and call it over HTTP, with a test
clock in place of the server clock, on an exam open from 10:00 to 11:00:

| Area           | What the integration tests check                                                                                            |
| -------------- | --------------------------------------------------------------------------------------------------------------------------- |
| Authentication | Wrong password or no token → 401; a student on examiner and admin endpoints → 403                                           |
| Sessions       | A token from before a password reset or a deactivation → 401                                                                |
| Passwords      | A change needs the current password and ends other sessions; several changes at once → one succeeds; too many guesses → 429 |
| Exam window    | Starting at 09:59:59 or at 11:00 → 403; starting at 10:05 with 30 minutes → deadline 10:35                                  |
| Late joiner    | Exam 10:00-11:00 with 60 minutes, joined at 10:40 → deadline 11:00, not 11:40                                               |
| Deadline       | A save at the deadline → 409 and not scored; answers saved before it are scored by auto-submit                              |
| Exam rules     | Publishing a draft after its end time → 400; a new subject for a question of an exam → 409                                  |
| Submit         | Two submits at the same moment → one 200, one 409, one result                                                               |
| One attempt    | Starting again after submitting → 409; the exam still has one result                                                        |
| Marking rules  | Wrong-answer and unanswered penalties are taken off; the total never goes below 0                                           |
| Student access | Another student's attempt → 404; no correct answers in the attempt payload                                                  |
| Student groups | Only admins change them; a taken name → 409; an id that is not an active student → 400                                      |
| Examiners      | Another examiner's exam is not listed; opening it or its results → 404                                                      |
| User import    | One bad row imports nobody and names the line; imported users can log in; an examiner → 403                                 |
| Results        | A student sees their result only after the examiner publishes results                                                       |
| Long lists     | Pages with a total count, a stable order, and only the rows the caller may see; a page size of 201 → 400                    |
| Recordings     | Kept until the last moment of the retention period, deleted after it; the result stays                                      |

The integration tests are skipped when `TEST_DATABASE_CONNECTION_STRING` is not set; see
[How to Run](docs/HOW-TO-RUN.md#integration-tests).

`npm run test:e2e` in `frontend/` runs **7 browser tests** with Playwright in Google Chrome, on their own ports and database:
sign-in and page access, a quiz from the first answer to the published marks, an answer given while offline, the
activity an examiner sees, and a new exam that reaches its student ([how to run them](docs/HOW-TO-RUN.md#end-to-end-tests)).

Each feature and fix was built on its own branch (for example `feature/auth`, `feature/exams`, `feature/pre-exam-check`,
`feature/ai-proctoring`, `fix/review-findings`) and merged into `main` through a pull request once the checks above
passed locally.

## 8. Future Improvements

- Question types beyond single-answer MCQ (multiple answers, numeric, descriptive with manual grading).
- Random question pools, so each student gets a different subset of the questions.
- AI proctoring: run the detectors in a Web Worker, serve the model files from the app's own server, and recalibrate
  the head pose during long exams.
- Refresh tokens, and a password reset by email for users who forgot theirs.
- Scalability: run the auto-submit worker as a separate service (or use PostgreSQL `SKIP LOCKED` batches across
  several API instances), cache dashboards, and move activity logs to a time-partitioned table.
- End-to-end tests in CI, and more of them for the camera exams.
- Identity checks: compare the face in the camera clips with the identity photos on the server, and an examiner
  approval step before the paper opens.
- Voice detection that tells one speaker from two (speaker diarization). Today the check flags speech of any kind by
  measuring speech-band energy, so it cannot tell whether a second person is talking.
- AI webcam review: keep the snapshot queue in a durable store (a PostgreSQL table or a message broker) instead of an
  in-memory channel, so snapshots waiting for review survive an API restart.
- Webcam clips: move the videos and identity photos from PostgreSQL to object storage (S3 or Azure Blob). They
  are kept in the database for the hackathon so that one backup covers everything; a student-hour is about 65 MB with audio (54 MB without).
