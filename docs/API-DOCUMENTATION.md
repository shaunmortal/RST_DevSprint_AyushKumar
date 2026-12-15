# API Documentation

Base URL (development): `http://localhost:5080/api`, or `http://localhost:8080/api` when started with Docker Compose.
Interactive documentation: **Swagger UI** at `http://localhost:5080/swagger` (Development only).
Postman collection: [`docs/postman/Invigilo.postman_collection.json`](postman/Invigilo.postman_collection.json).

All requests and responses use JSON. Enum values are sent as text (`"Student"`, `"Easy"`, `"TabHidden"`). Only the
defined names are accepted: a number (`"eventType": 999`) or an unknown or combined name (`"Cut, Paste"`) is rejected
with `400`.
All times are ISO 8601 in **UTC** (`...Z`); requests may use any offset (`2026-12-16T10:00:00+05:30`).
Every response carries `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY` and `Referrer-Policy: no-referrer`;
responses under `/api` also carry `Content-Security-Policy: default-src 'none'; frame-ancestors 'none'`.

## Authentication flow

```mermaid
sequenceDiagram
    participant B as Browser
    participant A as API
    participant D as PostgreSQL
    B->>A: POST /api/auth/login {email, password}
    A->>D: find user by email (lowercase)
    A-->>B: 200 {token, expiresAtUtc, user}
    Note over B: stores the JWT
    B->>A: GET /api/... with Authorization: Bearer <token>
    A->>A: check signature, issuer, audience, expiry
    A->>D: user still active and role unchanged?
    A-->>B: 200 data / 401 invalid token / 403 wrong role
```

1. `POST /api/auth/login` returns a JWT valid for **8 hours**. It carries the user id (`sub`), email, name and role.
2. Send it on every request: `Authorization: Bearer <token>`.
3. On every request the API also checks the database, so a token is rejected at once (401) when the user was
   deactivated or got a new role or password.
4. Login is limited to **10 attempts per minute per IP** by default (429 Too Many Requests, see [Rate limits](#rate-limits)).
5. The [live monitor hub](#live-monitor-hub-signalr) takes the same token in the `access_token` query string, because a
   browser cannot send headers on a WebSocket. The API accepts a token from the query string on `/hubs/monitor` only.

| Status | Meaning                                                                                      |
| ------ | -------------------------------------------------------------------------------------------- |
| 401    | Missing, invalid or expired token, or the user was deactivated or got a new role or password |
| 403    | Logged in, but the role is not allowed to use this endpoint                                  |
| 404    | Not found, **or owned by someone else** (existence is not revealed)                          |

## Error format

Every error is an RFC 7807 **ProblemDetails** object, including `401`, `403` and unknown routes. Its `traceId` is also
written in the API's log line for that request (`HTTP GET /api/... responded 404 in 3.1 ms (user 7, trace 00-...)`), so
an error a user reports can be found in the server log.

Business rule error:

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.4",
  "title": "Forbidden",
  "status": 403,
  "detail": "This exam has not started yet.",
  "traceId": "00-115d2348cfb45e2c443699546176d87b-762441d6d3c2fa86-00"
}
```

Validation error (400) lists the invalid fields:

```json
{
  "title": "One or more validation errors occurred.",
  "status": 400,
  "errors": {
    "Email": ["The Email field is not a valid e-mail address."],
    "Password": ["The Password field is required."]
  }
}
```

| Status | When                                                                                                                                                    |
| ------ | ------------------------------------------------------------------------------------------------------------------------------------------------------- |
| 400    | Invalid input (validation attributes or business validation such as "end must be after start")                                                          |
| 401    | Not authenticated / wrong email or password                                                                                                             |
| 403    | Wrong role, deactivated account at login, or exam outside its scheduled window                                                                          |
| 404    | Resource not found or not visible to the caller                                                                                                         |
| 409    | Conflict with current state: duplicate, already submitted, time over, ended by the examiner                                                             |
| 413    | Camera clip larger than 3 MB, identity photo or AI review snapshot larger than 150 KB                                                                   |
| 415    | Camera clip that is not `video/webm` or `video/mp4`, identity photo that is not a JPEG                                                                  |
| 422    | Camera clip refused because the attempt reached its recording limit                                                                                     |
| 429    | A rate limit was reached (login, password changes, answer saves, activity events, camera clips, identity photos, AI review snapshots, examiner actions) |
| 500    | Unexpected error (logged on the server; no internal details are returned)                                                                               |
| 503    | AI review queue full: the snapshot is skipped (`Retry-After` says when to send the next one)                                                            |

## Health checks

For a load balancer or container platform. They are outside `/api`, anonymous and never rate limited.

| Method | Path            | Checks                              | Status                      |
| ------ | --------------- | ----------------------------------- | --------------------------- |
| GET    | `/health/live`  | Nothing but the process itself      | `200`                       |
| GET    | `/health/ready` | PostgreSQL accepts a new connection | `200`, `503` when unhealthy |

`GET http://localhost:5080/health/ready` → `200 OK`

```json
{
  "status": "Healthy",
  "totalDurationMs": 4.6,
  "checks": [{ "name": "database", "status": "Healthy", "durationMs": 4.1 }]
}
```

Liveness checks no dependency, so a database outage takes instances out of rotation (readiness `503`) instead of
getting them restarted. The database check gives up after 3 seconds. The body never contains exception messages or
connection details.

## Pages of long lists

`GET /users`, `GET /questions`, `GET /results` and `GET /monitoring/logs` return the whole list by default. To get one
page of it, add one or both of these parameters to the filters:

| Parameter  | Values   | When only the other one is given |
| ---------- | -------- | -------------------------------- |
| `page`     | from 1   | 1                                |
| `pageSize` | 1 to 200 | 50                               |

The body stays a JSON array. The response header `X-Total-Count` gives the number of rows on all pages: those that match
the filters and that the caller may see. Without `page` and `pageSize` the header is not sent.

```text
GET /api/questions?subjectId=1&page=2&pageSize=20

200 OK
X-Total-Count: 47

[ ...questions 21 to 40... ]
```

- The order is the same on every request, also for rows with the same name or time, so no row is on two pages unless
  rows are added in between.
- A page past the end is an empty array and still has the total.
- A value out of range or not a number gives `400`, e.g. `"PageSize": ["The field PageSize must be between 1 and 200."]`.
- Pages of `GET /monitoring/logs` reach the whole log; without paging it stops at the latest 1000 entries.

## Rate limits

Each limit counts requests in a fixed one-minute window. Change them in the `RateLimits` configuration section, e.g. with
the environment variable `RateLimits__LoginPerMinute=60`. The API refuses to start if a value is not a positive number.

| Endpoint                                          | Counted per       | Setting                                | Default |
| ------------------------------------------------- | ----------------- | -------------------------------------- | ------- |
| `POST /auth/login`                                | Client IP         | `LoginPerMinute`                       | 10      |
| `POST /auth/change-password`                      | User              | `PasswordChangesPerMinute`             | 5       |
| `PUT /student/attempts/{id}/answers`              | Student           | `AnswerSavesPerMinute`                 | 120     |
| `POST /student/attempts/{id}/activity`            | Student           | `ActivityEventsPerMinute`              | 60      |
| `POST /student/attempts/{id}/camera-clips`        | Student           | `CameraClipsPerMinute`                 | 12      |
| `POST /student/attempts/{id}/identity-photos`     | Student           | `CameraClipsPerMinute`                 | 12      |
| `POST /monitoring/attempts/{id}/warnings`, `/end` | Examiner or admin | `ExaminerActionsPerMinute`             | 20      |
| `POST /student/attempts/{id}/ai-snapshots`        | Student           | `AiProctoring:SnapshotIntervalSeconds` | 4       |

The exam page autosaves at most about 75 times a minute even when a student clicks non-stop, and an honest student
causes only a few activity events in a whole exam, so the student limits only stop scripts and floods. Identity photo
uploads use the camera clip policy and are counted together with the clips (one upload per attempt is accepted). A whole class
behind one network address (a school lab) shares the login limit: raise `LoginPerMinute` before a large exam. Warnings
and early ends count together, per examiner or admin. The AI review snapshot limit is not in `RateLimits`: it
follows `AiProctoring:SnapshotIntervalSeconds` at twice the page's snapshot rate (4 a minute at the default 30
seconds), so a page that retries a refused snapshot is never cut off.

A refused request gets `429 Too Many Requests` with a `Retry-After` header (seconds) and a ProblemDetails body:

```json
{
  "title": "Too Many Requests",
  "status": 429,
  "detail": "Too many requests. Please wait a minute and try again.",
  "traceId": "00-26e374289c0b57e9754a585769c6a782-14b5b9dc233ca0e2-00"
}
```

The exam page keeps a refused answer and saves it again a few seconds later. A refused activity event is not retried;
only a flood reaches that limit, and the events before it are stored.

---

## Auth

| Method | Path                    | Role      | Description                    |
| ------ | ----------------------- | --------- | ------------------------------ |
| POST   | `/auth/login`           | Anonymous | Log in and receive a JWT       |
| GET    | `/auth/me`              | Any       | Current user (session restore) |
| POST   | `/auth/change-password` | Any       | Change your own password       |

`POST /auth/login`

```json
{ "email": "student1@invigilo.test", "password": "Student@123" }
```

`200 OK`

```json
{
  "token": "<jwt>",
  "expiresAtUtc": "2026-12-15T14:50:02.348455Z",
  "user": {
    "id": 3,
    "fullName": "Rahul Verma",
    "email": "student1@invigilo.test",
    "role": "Student",
    "isActive": true,
    "createdAtUtc": "2026-12-15T06:35:30.901092Z"
  }
}
```

Errors: `400` invalid email format / missing password, `401` "Invalid email or password.", `403` deactivated account, `429`.
An unknown email and a wrong password get the same `401` and take the same time (the password is checked against a
stand-in hash), so neither the message nor the response time reveals which emails have an account.

`POST /auth/change-password`

```json
{ "currentPassword": "Student@123", "newPassword": "Changed@123" }
```

`200 OK` with the same body as a login. Tokens carry a stamp of the password, so every session of the account ends at
once, and the caller goes on with the new token from the response.

Errors: `400` wrong current password, the same password again, or a new password that is not 8-128 characters; `401`
no valid token; `409` the password was changed by someone else while this request ran; `429`. A wrong current password
is a `400` and not a `401`, because a client takes a `401` as the end of its session.

## Users (Admin only)

| Method | Path                   | Description                                                                      |
| ------ | ---------------------- | -------------------------------------------------------------------------------- |
| GET    | `/users?role=&search=` | List users, filter by role, search name or email ([pages](#pages-of-long-lists)) |
| GET    | `/users/{id}`          | One user                                                                         |
| POST   | `/users`               | Create a user (`201 Created`)                                                    |
| PUT    | `/users/{id}`          | Update name, email, role and optionally reset the password                       |
| PATCH  | `/users/{id}/status`   | Activate or deactivate                                                           |

`POST /users`

```json
{
  "fullName": "Neha Singh",
  "email": "neha@invigilo.test",
  "password": "Student@123",
  "role": "Student"
}
```

Rules: name 2-120 characters, valid email (unique, `409` if taken), password 8-128 characters, role `Admin` | `Examiner` | `Student`.
`PUT /users/{id}` takes `{ fullName, email, role, newPassword? }`; a new password ends the user's current sessions. `PATCH /users/{id}/status` takes `{ "isActive": false }`.
An admin cannot deactivate their own account or remove their own admin role (`400`).

### Import users from CSV

| Method | Path                     | Description                            |
| ------ | ------------------------ | -------------------------------------- |
| POST   | `/users/import`          | Create the users of a CSV file (`201`) |
| GET    | `/users/import/template` | CSV file with only the column headings |

`POST /users/import` with `multipart/form-data` and one field `file`: a `.csv` file of at most 1 MB and 200 users,
UTF-8 encoded (Excel: "CSV UTF-8"). The first row must be the column headings, exactly as in
`GET /users/import/template`; then one user per row. Blank rows are ignored.

| Column     | Value                                                                              |
| ---------- | ---------------------------------------------------------------------------------- |
| `fullName` | 2-120 characters                                                                   |
| `email`    | Valid email that no other user and no other row has (letter case is ignored)       |
| `password` | 8-128 characters, without a space at the start or the end                          |
| `role`     | `Admin`, `Examiner` or `Student` in any letter case; an empty role means `Student` |

```text
fullName,email,password,role
Neha Singh,neha@invigilo.test,Student@123,
"Rao, Arjun",arjun@invigilo.test,Examiner@456,Examiner
```

```bash
curl -X POST http://localhost:5080/api/users/import -H "Authorization: Bearer <admin token>" -F "file=@users.csv"
```

`201 Created` → `{ "importedCount": 2 }`. The users can log in at once.

Every row is checked with the same rules as `POST /users`. The import is **all or nothing**: when any row is invalid,
nobody is created and the response lists the problems by line number (the header is line 1, at most 50). A problem
never repeats what the row contains, so a password cannot show up in an error:

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  "title": "Bad Request",
  "status": 400,
  "detail": "Nothing was imported because the file has 3 problems. Correct the file and upload it again.",
  "rowErrors": [
    { "line": 3, "message": "Another user already uses this email." },
    { "line": 4, "message": "This email is already on line 2." },
    { "line": 5, "message": "Role must be Admin, Examiner or Student." }
  ]
}
```

Other `400` responses: not a `.csv` file, not UTF-8, malformed CSV (reported with its line), no users below the
headings, more than 200 users, or a request body over 1 MB. `409` when another request takes one of the emails while the
import runs: nobody is created, and uploading the file again names the line.

## Student groups

A named list of students, such as a class, used to pick the students of an exam in one step.

| Method | Path                   | Role            | Description                                  |
| ------ | ---------------------- | --------------- | -------------------------------------------- |
| GET    | `/student-groups`      | Admin, Examiner | All groups by name                           |
| POST   | `/student-groups`      | Admin           | Create `{ name, studentIds }` (`201`)        |
| PUT    | `/student-groups/{id}` | Admin           | Replace the name and the members             |
| DELETE | `/student-groups/{id}` | Admin           | Delete (`204`); its students are not touched |

Response item: `{ "id": 1, "name": "BCA Semester 5", "studentIds": [3, 4] }`.

- `name`: 2-80 characters after trimming, unique in any letter case (`409` for `bca semester 5` when `BCA Semester 5`
  exists).
- `studentIds`: required, may be empty, at most 500 ids; an id sent twice counts as one member. Every new member must be
  an active student (`400` otherwise).
- The responses list **active** students only. A member whose account was deactivated stays in the group, also when a
  `PUT` leaves them out, because the sender could not see them; they are listed again once the account is active.
- Two `PUT` requests for one group at the same time run one after the other, and the later one decides the name and the
  members. They are never mixed.

**An exam keeps its own list of students.** Adding a group to an exam adds the students who are in the group at that
moment: the web app ticks them and sends their ids as the exam's `studentIds`. Changing or deleting the group later does
not change any exam, so the exam endpoints know nothing about groups.

## Subjects (Admin, Examiner)

| Method | Path             | Role            | Description                                     |
| ------ | ---------------- | --------------- | ----------------------------------------------- |
| GET    | `/subjects`      | Admin, Examiner | List with question counts                       |
| POST   | `/subjects`      | Admin, Examiner | Create `{ name, description? }` (`201`)         |
| PUT    | `/subjects/{id}` | Admin, Examiner | Update                                          |
| DELETE | `/subjects/{id}` | Admin           | Delete (`204`); `409` if it has questions/exams |

Response item: `{ "id": 1, "name": "Computer Science", "description": "...", "questionCount": 6 }`. Duplicate name → `409`.

## Questions (question bank)

| Method | Path                                                    | Role                        | Description                                                              |
| ------ | ------------------------------------------------------- | --------------------------- | ------------------------------------------------------------------------ |
| GET    | `/questions?subjectId=&difficulty=&search=&examinerId=` | Admin (all), Examiner (own) | List with options and the correct answer ([pages](#pages-of-long-lists)) |
| GET    | `/questions/{id}`                                       | Admin, Examiner (owner)     | One question                                                             |
| POST   | `/questions`                                            | Examiner                    | Create (`201`)                                                           |
| PUT    | `/questions/{id}`                                       | Examiner (owner)            | Update                                                                   |
| DELETE | `/questions/{id}`                                       | Examiner (owner)            | Delete (`204`)                                                           |
| POST   | `/questions/import`                                     | Examiner                    | Import a CSV file of questions (`201`)                                   |
| GET    | `/questions/import/template`                            | Examiner                    | CSV file with only the column headings                                   |

`POST /questions`

```json
{
  "subjectId": 1,
  "text": "Which keyword declares a constant in C#?",
  "marks": 2,
  "difficulty": "Easy",
  "options": ["const", "static", "var", "let"],
  "correctOptionIndex": 0
}
```

`201 Created`

```json
{
  "id": 9,
  "subjectId": 1,
  "subjectName": "Computer Science",
  "text": "Which keyword declares a constant in C#?",
  "marks": 2,
  "difficulty": "Easy",
  "options": [
    { "id": 33, "text": "const", "isCorrect": true, "displayOrder": 1 },
    { "id": 34, "text": "static", "isCorrect": false, "displayOrder": 2 },
    { "id": 35, "text": "var", "isCorrect": false, "displayOrder": 3 },
    { "id": 36, "text": "let", "isCorrect": false, "displayOrder": 4 }
  ],
  "createdAtUtc": "2026-12-15T06:20:11.5Z"
}
```

`examinerId` keeps one examiner's questions: an admin uses it to pick the questions of an exam created for that
examiner. It is applied on top of the visibility rule, so examiners still only ever get their own questions.

Rules: exactly 4 different, non-empty options (≤ 500 characters); `correctOptionIndex` 0-3; marks 1-100; text 5-2000 characters.
Editing keeps the option ids. `409` when deleting a question used in an exam, changing the marks or subject of a question in an exam,
or editing a question in an exam that students already attempted. Students cannot call these endpoints (`403`).

### Import questions from CSV

`POST /questions/import` with `multipart/form-data` and one field `file`: a `.csv` file of at most 1 MB and 500
questions, UTF-8 encoded (Excel: "CSV UTF-8"). The first row must be the column headings, exactly as in
`GET /questions/import/template`; then one question per row. Blank rows are ignored.

| Column           | Value                                                                  |
| ---------------- | ---------------------------------------------------------------------- |
| `Subject`        | Name of an existing subject (letter case is ignored)                   |
| `Question`       | Question text, 5-2000 characters (quote it if it has commas or quotes) |
| `Option A` - `D` | Four different options, 1-500 characters each                          |
| `Correct option` | `A`, `B`, `C` or `D`                                                   |
| `Marks`          | Whole number from 1 to 100                                             |
| `Difficulty`     | `Easy`, `Medium` or `Hard`                                             |

```text
Subject,Question,Option A,Option B,Option C,Option D,Correct option,Marks,Difficulty
Computer Science,"Which keyword, in C#, declares a constant?",const,static,var,let,A,2,Easy
Mathematics,What is 25% of 80?,15,20,25,30,B,3,Medium
```

```bash
curl -X POST http://localhost:5080/api/questions/import -H "Authorization: Bearer <examiner token>" -F "file=@questions.csv"
```

`201 Created` → `{ "importedCount": 2 }`. The questions belong to the examiner who uploaded them.

Every row is checked with the same rules as `POST /questions`. The import is **all or nothing**: when any row is
invalid, nothing is saved and the response lists the problems by line number (the header is line 1, at most 50):

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  "title": "Bad Request",
  "status": 400,
  "detail": "Nothing was imported because the file has 2 problems. Correct the file and upload it again.",
  "rowErrors": [
    { "line": 3, "message": "Subject \"Physics\" does not exist." },
    { "line": 5, "message": "All four options must be different." }
  ]
}
```

Other `400` responses: not a `.csv` file, not UTF-8, malformed CSV (reported with its line), no questions below the
headings, more than 500 questions, or a request body over 1 MB.

## Examinations (Admin, Examiner)

Examiners manage their own exams; admins can see and manage all exams, and create an exam for an examiner.

| Method | Path                          | Role            | Description                                                   |
| ------ | ----------------------------- | --------------- | ------------------------------------------------------------- |
| GET    | `/exams`                      | Admin, Examiner | List with status (`Upcoming`/`Active`/`Completed`) and counts |
| GET    | `/exams/{id}`                 | Admin, Examiner | Details with ordered questions and assigned students          |
| GET    | `/exams/assignable-students`  | Admin, Examiner | Active students                                               |
| POST   | `/exams`                      | Admin, Examiner | Create (`201`); an admin names the examiner (`examinerId`)    |
| PUT    | `/exams/{id}`                 | Admin, Examiner | Update (only before the first attempt)                        |
| PUT    | `/exams/{id}/students`        | Admin, Examiner | Replace assigned students `{ studentIds: [..] }`              |
| PATCH  | `/exams/{id}/publish`         | Admin, Examiner | `{ "isPublished": true }`                                     |
| PATCH  | `/exams/{id}/results-publish` | Admin, Examiner | `{ "isPublished": true }` - students can see their marks      |
| DELETE | `/exams/{id}`                 | Admin, Examiner | Delete (`204`, only before the first attempt)                 |

`POST /exams`

```json
{
  "title": "Async and HTTP Quiz",
  "description": "Answer all questions. Answers are saved automatically.",
  "subjectId": 1,
  "questionIds": [3, 1, 2],
  "passingMarks": 3,
  "startAt": "2026-12-16T10:00:00+05:30",
  "endAt": "2026-12-16T12:00:00+05:30",
  "durationMinutes": 30,
  "studentIds": [3, 4],
  "isPublished": true,
  "requireCamera": true,
  "wrongAnswerPenalty": 1,
  "unansweredPenalty": 0,
  "shuffleQuestions": true,
  "shuffleOptions": true
}
```

`201 Created` returns `{ exam: ExamSummary, description, subjectId, questions: [...], students: [...] }` where

```json
{
  "id": 3,
  "title": "Async and HTTP Quiz",
  "subjectName": "Computer Science",
  "status": "Upcoming",
  "isPublished": true,
  "resultsPublished": false,
  "startAtUtc": "2026-12-16T04:30:00Z",
  "endAtUtc": "2026-12-16T06:30:00Z",
  "durationMinutes": 30,
  "requireCamera": true,
  "shuffleQuestions": true,
  "shuffleOptions": true,
  "totalMarks": 6,
  "passingMarks": 3,
  "wrongAnswerPenalty": 1,
  "unansweredPenalty": 0,
  "questionCount": 3,
  "assignedCount": 2,
  "attemptCount": 0,
  "createdById": 2,
  "createdByName": "Priya Sharma"
}
```

Rules (`400` with a clear message): end after start and in the future; duration 1-1440 minutes and not longer than the
window; at least one and at most 200 questions, no duplicates, all from the owner's bank and the exam's subject; passing
marks ≤ total marks (total is calculated from the questions); at most 500 students can be assigned, and each new one must be
active (also with `PUT /exams/{id}/students`; a student already assigned stays even if deactivated since); publishing needs at least one student and an end time that has not passed. After the first attempt the exam cannot be
edited, unpublished or deleted, and a started student cannot be removed (`409`).

`studentIds` names students, never groups: to assign a [student group](#student-groups), send the ids of its members.

`examinerId`: the examiner who owns the exam; its questions must come from that examiner's bank. **Required when an
admin creates an exam** and must be an active examiner (`400` otherwise). Examiners leave it out (they always own the
exams they create; another examiner's id is refused with `403`). The owner never changes: an update may leave it out,
and a different id returns `400`.

`requireCamera` (optional, default `false`): students must keep their webcam on during the exam; the exam page records
it in short clips for the examiner (see [Camera clips](#camera-clips)).

`wrongAnswerPenalty` and `unansweredPenalty` (optional, 0-100, default `0`): the marking rules. Each wrong answer and each
unanswered question loses that many marks; with the default `0` they get zero marks. The total never goes below 0. Both
are also on every `/student/exams` item, so students see the rules before they start.

`shuffleQuestions` and `shuffleOptions` (optional, default `false`): each student gets the questions, and the options of
every question, in their own random order. The order comes from a random seed stored on the attempt when it starts, so
a resume shows the same paper. Only the order changes: question and option ids stay the same, so answers, scoring and
results work as before, and staff views keep the examiner's order.

## Attempts and answers (Student)

| Method | Path                                            | Description                                               |
| ------ | ----------------------------------------------- | --------------------------------------------------------- |
| GET    | `/student/exams`                                | Assigned, published exams with my attempt status          |
| POST   | `/student/exams/{examId}/attempt`               | **Start** the exam, or **resume** the attempt in progress |
| PUT    | `/student/attempts/{attemptId}/answers`         | Save one or more answers (batch)                          |
| POST   | `/student/attempts/{attemptId}/submit`          | Submit (final)                                            |
| POST   | `/student/attempts/{attemptId}/activity`        | Record a browser activity event (`204`)                   |
| POST   | `/student/attempts/{attemptId}/camera-clips`    | Upload a webcam clip (`201`)                              |
| POST   | `/student/attempts/{attemptId}/identity-photos` | Upload the three identity photos, once (`201`)            |
| POST   | `/student/attempts/{attemptId}/ai-snapshots`    | Send a webcam snapshot for the optional AI review (`202`) |
| GET    | `/student/results`                              | My results for exams whose results are published          |

### Start or resume

`POST /student/exams/1/attempt` → `200 OK`

```json
{
  "attemptId": 1,
  "examId": 1,
  "title": "C# and Web Basics Quiz",
  "instructions": "Read each question carefully. Answers are saved automatically.",
  "status": "InProgress",
  "startedAtUtc": "2026-12-15T06:35:33.758Z",
  "deadlineUtc": "2026-12-15T07:05:33.758Z",
  "serverNowUtc": "2026-12-15T06:35:33.811Z",
  "requireCamera": false,
  "aiSnapshotIntervalSeconds": null,
  "identityPhotosTaken": false,
  "wrongAnswerPenalty": 1,
  "unansweredPenalty": 0,
  "questions": [
    {
      "questionId": 1,
      "displayOrder": 1,
      "text": "Which C# keyword stops a class from being inherited?",
      "marks": 2,
      "options": [
        { "id": 1, "text": "static" },
        { "id": 2, "text": "sealed" },
        { "id": 3, "text": "abstract" },
        { "id": 4, "text": "readonly" }
      ],
      "selectedOptionId": null,
      "markedForReview": false
    }
  ]
}
```

- Options never include the correct answer.
- `deadlineUtc` = earlier of (start + duration) and the exam's end time, calculated by the server.
- `serverNowUtc` lets the browser correct its countdown for a wrong device clock.
- `wrongAnswerPenalty` and `unansweredPenalty` let the exam screen show the negative marking next to each question.
- `selectedOptionId` and `markedForReview` are the student's saved answer and review mark, so a refresh shows them again.
- Questions and options come in this student's order (shuffled when the exam has `shuffleQuestions` or
  `shuffleOptions`); `displayOrder` is the question's position on the student's paper. Every resume returns the same
  order.
- `requireCamera`: the exam page records the webcam (also on every `/student/exams` item, so the browser can ask for the
  camera before the attempt starts).
- `aiSnapshotIntervalSeconds`: how often the exam page sends a webcam snapshot for the [AI webcam
  review](#ai-webcam-review), or `null` when the review is off (no API key on the server, or no camera). Also on every
  `/student/exams` item, so the pre-exam check page can tell the student in its instructions and declaration.
- Calling it again resumes the same attempt, also when two calls arrive at the same moment (two tabs): both get `200`
  with the same `attemptId`.
- `identityPhotosTaken`: the three identity photos of this attempt are stored. The pre-exam screen skips the photo
  step on a resume when it is `true`, but still checks the camera and the microphone.
- Errors: `403` "This exam has not started yet." / "This exam has ended. It can no longer be started.",
  `404` not assigned or not published, `409` "You have already submitted this exam." or "Time is over. Your exam was submitted automatically."

### Save answers

`PUT /student/attempts/1/answers`

```json
{
  "answers": [
    { "questionId": 1, "selectedOptionId": 2 },
    { "questionId": 2, "selectedOptionId": null },
    { "questionId": 3, "markedForReview": true }
  ]
}
```

`200 OK` → `{ "savedCount": 3, "serverNowUtc": "...", "deadlineUtc": "..." }`.

- `selectedOptionId`: the chosen option; `null` clears the answer. Leave it out to keep the saved answer, e.g. when only
  marking the question.
- `markedForReview` (optional): `true` marks the question for review and `false` removes the mark; left out or `null`
  keeps the saved mark. A question can be marked without an answer. The mark never changes the score: an answered
  question is evaluated with or without it, and a question with only a mark counts as unanswered.

Errors: `400` question not in the exam / option of another question / same question twice / empty list / more than 200
answers (an exam has at most 200 questions, so one request can always carry every answer) / an item with neither
`selectedOptionId` nor `markedForReview` / a `null` item, `404` another student's attempt, `409` already submitted or time over
(the attempt is finalized at that moment).
If the examiner ended the exam, the `409` says so with the reason: "Your examiner ended this exam. Reason: …".

### Submit

`POST /student/attempts/1/submit` → `200 OK`

```json
{
  "status": "Submitted",
  "submittedAtUtc": "2026-12-15T06:40:10.2Z",
  "result": null
}
```

`result` is filled only if the examiner already published results. Submitting again returns
`409` "You have already submitted this exam.", or "Time is over. Your exam was submitted automatically." if the server had
to submit it. A submit that arrives after the deadline is stored as `AutoSubmitted`.

**Automatic submission:** a background service finalizes every in-progress attempt when its deadline passes (checked
every 5 seconds), even if the browser is closed. `submittedAtUtc` is then the deadline itself.

### Evaluation

Correct answer = the question's marks; a wrong answer and an unanswered question lose the exam's `wrongAnswerPenalty` and `unansweredPenalty` (both 0 by default, so they get zero marks). The total never goes below 0. Review marks are ignored.
Percentage = obtained / total × 100 (2 decimals). Passed when obtained ≥ passing marks.

### Activity event

`POST /student/attempts/1/activity` → `204 No Content`

```json
{
  "eventType": "TabHidden",
  "details": "Left the exam tab",
  "warningShown": "Tab switch recorded (1). Leaving the exam is logged for the examiner.",
  "durationSeconds": 5,
  "clientTime": "2026-12-15T12:20:00+05:30"
}
```

`eventType`: `TabHidden`, `WindowBlur`, `FullscreenExit`, `Copy`, `Cut`, `Paste`, `ContextMenu`, `CameraOff` (the
webcam stopped or could not be started), `ConnectionLost` (the device had no connection; `durationSeconds` is how long
it lasted, sent once it is back online), `PaperTampered` (the exam page was changed outside the app, e.g. the watermark
or the paper lock removed; `details` says what), and from the AI face and phone checks of camera exams: `FaceMissing`,
`MultipleFaces`, `LookingAway`, `PhoneDetected` and `FaceCheckOff` (the checks could not run on the device; `details`
gives the reason), and from the microphone check of camera exams: `VoiceDetected` (speech-level sound for a few seconds)
and `MicrophoneOff` (the microphone track ended or was muted). Only for your own attempt while it is in progress (`404`
/ `409` otherwise). The server stores its own receive time. `ExaminerWarning` and `ExaminerEndedAttempt` are written by
the server for the examiner's actions, and `AiFlag` by its [AI webcam review](#ai-webcam-review); posting any of them
returns `400`, as does any value that is not an event type name (a number such as `99`, or a list of names such as
`"Cut, Paste"`).

The face and phone checks run in the browser and send one event when an episode starts, with `durationSeconds` = how
long the condition had lasted by then. No picture is sent:

```json
{
  "eventType": "FaceMissing",
  "details": "No face was visible on the camera.",
  "warningShown": "We can't see your face",
  "durationSeconds": 4,
  "clientTime": "2026-12-15T08:59:32.820Z"
}
```

The microphone check works the same way. The exam page measures the energy in the speech band (about 300-3400 Hz)
above the room's noise level, which the pre-exam screen measured during 3 seconds of silence. An episode starts when
speech-level sound lasts about 2 seconds within a 4-second window and ends after 5 seconds of quiet; one `VoiceDetected`
event is sent when an episode starts, with `durationSeconds` = how long the sound had lasted by then. No audio is analysed on the server:

```json
{
  "eventType": "VoiceDetected",
  "details": "Speaking or another voice was heard",
  "warningShown": "Talking is not permitted during the examination. This has been recorded.",
  "durationSeconds": 3,
  "clientTime": "2026-12-15T09:02:11.410Z"
}
```

### Camera clips

For exams with `requireCamera`, the exam page records the webcam in independent clips of about 30 seconds. Each clip is
a complete, playable file, uploaded as soon as it ends; clips recorded while offline are queued and uploaded later.

`POST /student/attempts/1/camera-clips?startedAt=2026-12-15T06:36:03.120Z&durationMs=30000` with the raw video as the
body and `Content-Type: video/webm` or `video/mp4` (parameters such as `;codecs=vp8` are allowed; clips with the
microphone track are sent as `video/webm;codecs=vp8,opus`) → `201 Created`

```json
{
  "id": 12,
  "recordedFromUtc": "2026-12-15T06:36:03.12Z",
  "recordedToUtc": "2026-12-15T06:36:33.12Z",
  "sizeBytes": 452311
}
```

- `startedAt`: when the clip started; the exam page sends its server-corrected time. ISO 8601 with offset (URL-encode a `+` as `%2B`).
  `durationMs`: 1000-120000.
- The server keeps every clip inside the attempt, whatever the device clock says. The attempt's end is the earliest of
  now, the deadline and the submit time. `recordedFromUtc` is `startedAt` moved into [attempt start, end - `durationMs`]
  and `recordedToUtc` is `recordedFromUtc` + `durationMs`, but never later than the end.
- Accepted only for exams with `requireCamera`, while the attempt is in progress and up to **10 minutes after it was
  submitted**, for clips that arrive late.
- Limits: 3 MB per clip; per attempt, 4 clips per minute of its planned length (deadline - start) plus 40, and 400 MB in
  total; 12 uploads per minute per student. The exam page makes about 2 clips a minute, so the clip count is never
  reached by a normal attempt.
- Errors: `400` missing `startedAt`, `durationMs` out of range or empty body, `404` another student's attempt, `409` the
  exam does not record the camera or the attempt ended more than 10 minutes ago, `413` clip above 3 MB, `415` other
  content type, `422` "The recording limit for this attempt was reached." (clip count or total size; the attempt itself
  goes on), `429` too many uploads.
- When the camera stream has a microphone track, the exam page records about 120 kbit/s of video and 24 kbit/s of
  Opus audio, so the examiner can listen to the clip.
- Clips and identity photos are deleted **30 days after the exam ended**; the attempt, its marks and the activity log
  stay. Change the number of days with `RecordingRetention__Days` (0 to 3650, `0` keeps them).

### Identity photos

For exams with `requireCamera`, the pre-exam screen takes three photos of the student before the paper opens: looking
straight at the camera, head turned slightly left and head turned slightly right. They are uploaded once, right after
the attempt starts, so the examiner can compare the person in the camera clips with the person who started the attempt.

`POST /student/attempts/1/identity-photos` with `Content-Type: multipart/form-data` and three file fields → `201 Created`

| Field    | Content                                                              |
| -------- | -------------------------------------------------------------------- |
| `centre` | JPEG (starts with `FF D8 FF`), at most 150 KB, looking at the camera |
| `left`   | JPEG, at most 150 KB, head turned slightly left                      |
| `right`  | JPEG, at most 150 KB, head turned slightly right                     |

```json
[
  {
    "pose": "Centre",
    "sizeBytes": 18234,
    "capturedAtUtc": "2026-12-15T06:35:34.120Z"
  },
  {
    "pose": "Left",
    "sizeBytes": 17902,
    "capturedAtUtc": "2026-12-15T06:35:34.120Z"
  },
  {
    "pose": "Right",
    "sizeBytes": 18511,
    "capturedAtUtc": "2026-12-15T06:35:34.120Z"
  }
]
```

- All three fields are required and the three photos are stored together, in one `SaveChanges`. `capturedAtUtc` is the
  server's receive time.
- The server checks the file itself: the first bytes must be the JPEG signature, whatever file name or content type
  the browser sends.
- Accepted only for your own attempt, while it is in progress, for exams with `requireCamera`, and once per attempt.
- Errors: `400` a field is missing or empty, `404` another student's attempt, `409` the exam does not record the
  camera, the attempt is not in progress, or "Identity photos were already taken", `413` a photo above 150 KB (or a
  request larger than the three photos allow), `415` a file that is not a JPEG, `429` too many uploads (counted with the
  camera clips).

### AI webcam review

Optional: on only when the server has an `ANTHROPIC_API_KEY` (see the README). For exams with `requireCamera`, the exam
page then sends one webcam snapshot every `aiSnapshotIntervalSeconds` seconds.

`POST /student/attempts/1/ai-snapshots` with a `multipart/form-data` body holding one JPEG file in the field
`snapshot` → `202 Accepted` with an empty body

```bash
curl -X POST http://localhost:5080/api/student/attempts/1/ai-snapshots \
  -H "Authorization: Bearer <student token>" \
  -F "snapshot=@frame.jpg;type=image/jpeg"
```

- The snapshot waits in an in-memory queue until Claude reviews it in the background, and it is never stored. When the
  review flags something with medium or high confidence, an `AiFlag` activity event is recorded at the time the
  snapshot arrived, with details such as
  `AI review (claude-opus-5-5, high confidence): phone visible - A phone is on the desk.` The live monitor is signalled
  over the [live monitor hub](#live-monitor-hub-signalr) like for any other event, so the flag shows up at once.
- Limits: 150 KB per snapshot, and the file must start with the JPEG signature `FF D8 FF` (the declared content type is
  not trusted). Uploads per minute per student: twice the configured rate, so 4 at the default 30-second interval.
- Errors: `400` no `snapshot` file, not a JPEG, or a request body above 200 KB ("Request body too large"), `404` "AI
  webcam review is not enabled on this server." or another student's attempt, `409` the attempt is no longer in
  progress (submitted, ended by the examiner or past its deadline) or the exam does not use the camera, `413` a
  snapshot above 150 KB, `429` too many uploads, `503` the review queue is full (with `Retry-After: 30`; this snapshot
  is skipped).

## Results

| Method | Path                      | Role                              | Description                                                      |
| ------ | ------------------------- | --------------------------------- | ---------------------------------------------------------------- |
| GET    | `/results?examId=`        | Admin (all), Examiner (own exams) | Results, optionally for one exam ([pages](#pages-of-long-lists)) |
| GET    | `/results/export?examId=` | Admin (all), Examiner (own exams) | One exam's results as a CSV file                                 |
| GET    | `/student/results`        | Student                           | Own results, published only                                      |

Result item:

```json
{
  "attemptId": 1,
  "examId": 1,
  "examTitle": "C# and Web Basics Quiz",
  "studentId": 3,
  "studentName": "Rahul Verma",
  "studentEmail": "student1@invigilo.test",
  "status": "Submitted",
  "startedAtUtc": "2026-12-15T06:35:33.758Z",
  "submittedAtUtc": "2026-12-15T06:40:10.2Z",
  "totalMarks": 15,
  "passingMarks": 6,
  "obtainedMarks": 2,
  "percentage": 13.33,
  "isPassed": false,
  "correctCount": 1,
  "wrongCount": 1,
  "unansweredCount": 4
}
```

### Results as CSV

`GET /results/export?examId=1` → `200 OK` with `Content-Type: text/csv; charset=utf-8` and
`Content-Disposition: attachment; filename=exam-1-results.csv`. One row per submitted attempt, built from the same
query as `GET /results` (no separate scoring):

```text
Student,Email,Status,Started (UTC),Submitted (UTC),Obtained marks,Total marks,Percentage,Result,Correct,Wrong,Unanswered
Rahul Verma,student1@invigilo.test,Submitted,2026-12-15T06:35:33Z,2026-12-15T06:40:10Z,2,15,13.33,Fail,1,1,4
```

`examId` is required (`400` without it); an exam that does not exist or belongs to another examiner returns `404`.

**CSV format (all exports):** UTF-8 with a byte order mark (Excel shows names in any language correctly), CRLF line
endings and RFC 4180 quoting. Times are UTC in ISO 8601 and numbers use a dot for decimals. A cell that starts with
`=`, `+`, `-`, `@`, a tab or a carriage return gets a leading `'`, so a spreadsheet shows it as text instead of running
it as a formula (CSV injection); this matters because activity details are sent by the student's browser.

## Monitoring and dashboard (Admin, Examiner)

Examiners only see their own exams and the students assigned to them; admins see everything.

| Method | Path                                                      | Description                                                                                            |
| ------ | --------------------------------------------------------- | ------------------------------------------------------------------------------------------------------ |
| GET    | `/dashboard`                                              | Totals, exam status counts, per-exam participation and pass/fail, event counts                         |
| GET    | `/monitoring/logs?examId=&studentId=&attemptId=`          | Activity log entries, newest first: the latest 1000, or [pages](#pages-of-long-lists) of the whole log |
| GET    | `/monitoring/logs/export?examId=&studentId=&attemptId=`   | The latest 1000 entries (same filters) as a CSV file, `activity-logs.csv`                              |
| GET    | `/monitoring/exams/{examId}`                              | Live monitor: assigned students' attempts, progress, events, review priority                           |
| GET    | `/monitoring/attempts/{attemptId}/camera-clips`           | Camera clips of one attempt in recording order, without the videos                                     |
| GET    | `/monitoring/camera-clips/{clipId}`                       | Plays one camera clip: the video with its content type                                                 |
| GET    | `/monitoring/attempts/{attemptId}/identity-photos`        | Identity photos of one attempt (pose, size, time), without the images                                  |
| GET    | `/monitoring/attempts/{attemptId}/identity-photos/{pose}` | One identity photo (`Centre`, `Left` or `Right`) as `image/jpeg`                                       |
| POST   | `/monitoring/attempts/{attemptId}/warnings`               | Sends a warning to the student's screen and keeps it in the activity log (204)                         |
| POST   | `/monitoring/attempts/{attemptId}/end`                    | Ends the attempt now; the saved answers are marked (204)                                               |

`GET /dashboard` (admin)

```json
{
  "totalExaminers": 2,
  "totalStudents": 2,
  "totalExams": 3,
  "upcomingExams": 1,
  "activeExams": 1,
  "completedExams": 1,
  "eventCounts": {
    "TabHidden": 1,
    "WindowBlur": 0,
    "FullscreenExit": 1,
    "Copy": 1,
    "Cut": 0,
    "Paste": 1,
    "ContextMenu": 0,
    "CameraOff": 0,
    "ConnectionLost": 0,
    "PaperTampered": 0,
    "FaceMissing": 0,
    "MultipleFaces": 0,
    "LookingAway": 0,
    "PhoneDetected": 0,
    "FaceCheckOff": 0,
    "ExaminerWarning": 0,
    "ExaminerEndedAttempt": 0,
    "AiFlag": 0,
    "VoiceDetected": 0,
    "MicrophoneOff": 0
  },
  "exams": [
    {
      "examId": 1,
      "title": "C# and Web Basics Quiz",
      "status": "Active",
      "assignedCount": 2,
      "startedCount": 2,
      "submittedCount": 1,
      "passedCount": 0,
      "failedCount": 1,
      "averagePercentage": 13.33
    }
  ]
}
```

For examiners `totalExaminers` is `null` and `totalStudents` counts only students assigned to their exams.

`GET /monitoring/logs/export?examId=1` returns a CSV file (format as described under [Results as CSV](#results-as-csv)):

```text
Recorded (UTC),Exam,Student,Email,Event,Details,Warning shown,Away (seconds),Device time (UTC),Examiner
2026-12-15T06:41:16Z,C# and Web Basics Quiz,Ananya Gupta,student2@invigilo.test,TabHidden,Left the exam tab,Tab switch recorded (1). Leaving the exam is logged for the examiner.,5,2026-12-15T06:41:15Z,
```

`GET /monitoring/exams/1` item:

```json
{
  "studentId": 4,
  "studentName": "Ananya Gupta",
  "studentEmail": "student2@invigilo.test",
  "attemptId": 3,
  "attemptStatus": "InProgress",
  "startedAtUtc": "2026-12-15T06:41:10Z",
  "deadlineUtc": "2026-12-15T07:11:10Z",
  "submittedAtUtc": null,
  "answeredCount": 0,
  "questionCount": 6,
  "eventCounts": {
    "TabHidden": 1,
    "WindowBlur": 0,
    "FullscreenExit": 1,
    "Copy": 1,
    "Cut": 0,
    "Paste": 1,
    "ContextMenu": 0,
    "CameraOff": 0,
    "ConnectionLost": 0,
    "PaperTampered": 0,
    "FaceMissing": 0,
    "MultipleFaces": 0,
    "LookingAway": 1,
    "PhoneDetected": 1,
    "FaceCheckOff": 0,
    "ExaminerWarning": 0,
    "ExaminerEndedAttempt": 0,
    "AiFlag": 0,
    "VoiceDetected": 0,
    "MicrophoneOff": 0
  },
  "lastEventAtUtc": "2026-12-15T06:41:16.574Z",
  "cameraClipCount": 4,
  "lastCameraClipAtUtc": "2026-12-15T06:43:12.5Z",
  "identityPhotoCount": 3,
  "serverNowUtc": "2026-12-15T06:43:20.1Z",
  "reviewPriority": "High",
  "reviewReasons": ["PhoneDetected", "TabHidden", "FullscreenExit"]
}
```

`reviewPriority` (`None`, `Low`, `Medium`, `High`) tells an examiner whose clips and log to check first, and
`reviewReasons` lists up to 3 event types that weighed most. Each event scores 5 points (`PhoneDetected`,
`MultipleFaces`, `PaperTampered`, `AiFlag`), 2 (`FaceMissing`, `TabHidden`, `FullscreenExit`, `CameraOff`,
`FaceCheckOff`, `VoiceDetected`, `MicrophoneOff`), 1 (`LookingAway`, `WindowBlur`, `Copy`, `Cut`, `Paste`,
`ContextMenu`) or 0 (`ConnectionLost`, and the examiner's own `ExaminerWarning` and `ExaminerEndedAttempt`); `Low`
starts at 1 point, `Medium` at 5 and `High` at 10. The example scores 12. The priority is a review aid only and never
changes marks.

`lastCameraClipAtUtc` is when the latest clip arrived and `serverNowUtc` is when the response was made (the same on
every row), both by the server clock. The page compares the two, so a camera that stopped uploading is easy to spot and
a wrong clock on the student's or the examiner's device changes nothing: an attempt in progress with no clip for 90
seconds shows "No recent video". Whether the exam requires the camera is `exam.requireCamera` in `GET /exams/{id}`.

`GET /monitoring/attempts/3/camera-clips`

```json
[
  {
    "id": 12,
    "recordedFromUtc": "2026-12-15T06:41:12.5Z",
    "recordedToUtc": "2026-12-15T06:41:42.5Z",
    "sizeBytes": 452311,
    "contentType": "video/webm;codecs=vp8"
  }
]
```

`GET /monitoring/camera-clips/12` returns the video file itself with its content type (`video/webm; codecs=vp8`).
Both return `404` for attempts and clips of exams the examiner does not own.

`identityPhotoCount` in the live monitor is 0 to 3; the monitor shows "Photos: 3/3" or "No photos".

`GET /monitoring/attempts/3/identity-photos`

```json
[
  {
    "pose": "Centre",
    "sizeBytes": 18234,
    "capturedAtUtc": "2026-12-15T06:41:10.9Z"
  },
  {
    "pose": "Left",
    "sizeBytes": 17902,
    "capturedAtUtc": "2026-12-15T06:41:10.9Z"
  },
  {
    "pose": "Right",
    "sizeBytes": 18511,
    "capturedAtUtc": "2026-12-15T06:41:10.9Z"
  }
]
```

`GET /monitoring/attempts/3/identity-photos/Centre` returns the photo itself as `image/jpeg`. The list never reads the
image data. Like camera clips, identity photos are visible only to the exam's examiner and to admins: both requests
return `404` for attempts of exams the examiner does not own, and `404` for a pose that was not uploaded.

### Warn a student or end their exam

`POST /monitoring/attempts/3/warnings` → `204 No Content`

```json
{ "message": "Please keep your eyes on your own screen." }
```

`POST /monitoring/attempts/3/end` → `204 No Content`

```json
{ "reason": "A mobile phone was used during the exam." }
```

`message` / `reason`: 1 to 300 characters of plain text after trimming (line breaks allowed, other control characters
are refused). Both work only while the attempt is in progress, for the exam's examiner or an admin.

- **Warning:** saved in the activity log as `ExaminerWarning` (the text is in `warningShown`) and shown at once on the
  student's exam page, over the paper, until they press OK.
- **End:** under the same row lock as a submit, the attempt becomes `EndedByExaminer`, the answers saved so far are
  marked like any submission, and an `ExaminerEndedAttempt` entry keeps the reason. The student's page closes the
  paper and shows the reason; any later save or submit returns `409` with that reason.
- In `GET /monitoring/logs` these entries carry `examinerName`, the examiner or admin who acted (`null` for browser
  events); the CSV export has it in the `Examiner` column.

Errors: `400` empty, too long or control characters, `403` student, `404` attempt not found or of another examiner's
exam, `409` the attempt is no longer in progress, `429` more than 20 actions per minute by one examiner.

> Browser monitoring, the AI face and phone checks and the voice check are **best-effort**. Events, the review priority,
> camera clips and identity photos are review signals for the examiner; they never change marks and do not prove or
> prevent cheating.

## Live monitor hub (SignalR)

The live monitor updates as soon as something changes, over a SignalR connection. The hub sends **signals, not data**:
on `MonitorChanged` the page re-reads `GET /monitoring/exams/{examId}`, so every row still goes through the same
authorization and query as the REST endpoint.

**URL:** `/hubs/monitor` (WebSockets, with Server-Sent Events and long polling as fallbacks).
**Authentication:** the JWT in the `access_token` query string (the SignalR client does this with
`accessTokenFactory`). The connection is closed when the token expires; the client then connects again.

| Hub method               | Caller                | Effect                                                                     |
| ------------------------ | --------------------- | -------------------------------------------------------------------------- |
| `WatchExam(examId)`      | Examiner (own), Admin | Receive `MonitorChanged` for this exam. Another examiner's exam is refused |
| `JoinAttempt(attemptId)` | Student (own attempt) | Receive the examiner's warnings and the end of this attempt                |

| Event                      | Sent to                    | When                                                                                                                                                    |
| -------------------------- | -------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `MonitorChanged(examId)`   | Examiners watching an exam | An attempt starts, answers are saved, an event or clip arrives, an AI review flag is recorded, an attempt is submitted, auto-submitted, warned or ended |
| `ExaminerWarning(message)` | The student's attempt      | The examiner sent a warning                                                                                                                             |
| `AttemptEnded(reason)`     | The student's attempt      | The examiner ended the attempt; also sent on `JoinAttempt` if it ended while disconnected                                                               |

A refused call fails with a `HubException` ("Exam 5 was not found.") and the connection stays open.

**Load:** answer saves, events (AI review flags included) and clips signal at most once every 3 seconds per attempt
(the last change in a window is always signaled at its end), and the page re-reads the table at most once a second. The page also re-reads after every
(re)connect and every 30 seconds as a fallback, so a lost signal only delays an update.

Example with the JavaScript client:

```js
const connection = new HubConnectionBuilder()
  .withUrl(`${API_URL}/hubs/monitor`, { accessTokenFactory: () => token })
  .withAutomaticReconnect()
  .build();
connection.on("MonitorChanged", () => reloadMonitor());
await connection.start();
await connection.invoke("WatchExam", 1);
```
