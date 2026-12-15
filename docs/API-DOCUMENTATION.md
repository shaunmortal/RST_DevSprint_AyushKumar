# API Documentation

Base URL (development): `http://localhost:5080/api`
Interactive documentation: **Swagger UI** at `http://localhost:5080/swagger` (Development only).
Postman collection: [`docs/postman/ExamSphere.postman_collection.json`](postman/ExamSphere.postman_collection.json).

All requests and responses use JSON. Enum values are sent as text (`"Student"`, `"Easy"`, `"TabHidden"`).
All times are ISO 8601 in **UTC** (`...Z`); requests may use any offset (`2026-12-16T10:00:00+05:30`).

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
3. On every request the API also checks the database, so a deactivated user or a changed role is rejected at once (401).
4. Login is limited to **10 attempts per minute per IP** (429 Too Many Requests).

| Status | Meaning                                                             |
| ------ | ------------------------------------------------------------------- |
| 401    | Missing, invalid or expired token, or the account was deactivated   |
| 403    | Logged in, but the role is not allowed to use this endpoint         |
| 404    | Not found, **or owned by someone else** (existence is not revealed) |

## Error format

Every error is an RFC 7807 **ProblemDetails** object.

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

| Status | When                                                                                           |
| ------ | ---------------------------------------------------------------------------------------------- |
| 400    | Invalid input (validation attributes or business validation such as "end must be after start") |
| 401    | Not authenticated / wrong email or password                                                    |
| 403    | Wrong role, deactivated account at login, or exam outside its scheduled window                 |
| 404    | Resource not found or not visible to the caller                                                |
| 409    | Conflict with current state: duplicate, already submitted, time over, record in use            |
| 429    | Too many login attempts                                                                        |
| 500    | Unexpected error (logged on the server; no internal details are returned)                      |

---

## Auth

| Method | Path          | Role      | Description                    |
| ------ | ------------- | --------- | ------------------------------ |
| POST   | `/auth/login` | Anonymous | Log in and receive a JWT       |
| GET    | `/auth/me`    | Any       | Current user (session restore) |

`POST /auth/login`

```json
{ "email": "student1@examsphere.test", "password": "Student@123" }
```

`200 OK`

```json
{
  "token": "<jwt>",
  "expiresAtUtc": "2026-12-15T14:50:02.348455Z",
  "user": {
    "id": 3,
    "fullName": "Rahul Verma",
    "email": "student1@examsphere.test",
    "role": "Student",
    "isActive": true,
    "createdAtUtc": "2026-12-15T06:35:30.901092Z"
  }
}
```

Errors: `400` invalid email format / missing password, `401` "Invalid email or password.", `403` deactivated account, `429`.

## Users (Admin only)

| Method | Path                   | Description                                                |
| ------ | ---------------------- | ---------------------------------------------------------- |
| GET    | `/users?role=&search=` | List users, filter by role, search name or email           |
| GET    | `/users/{id}`          | One user                                                   |
| POST   | `/users`               | Create a user (`201 Created`)                              |
| PUT    | `/users/{id}`          | Update name, email, role and optionally reset the password |
| PATCH  | `/users/{id}/status`   | Activate or deactivate                                     |

`POST /users`

```json
{
  "fullName": "Neha Singh",
  "email": "neha@examsphere.test",
  "password": "Student@123",
  "role": "Student"
}
```

Rules: name 2-120 characters, valid email (unique, `409` if taken), password 8-128 characters, role `Admin` | `Examiner` | `Student`.
`PUT /users/{id}` takes `{ fullName, email, role, newPassword? }`. `PATCH /users/{id}/status` takes `{ "isActive": false }`.
An admin cannot deactivate their own account or remove their own admin role (`400`).

## Subjects (Admin, Examiner)

| Method | Path             | Role            | Description                                     |
| ------ | ---------------- | --------------- | ----------------------------------------------- |
| GET    | `/subjects`      | Admin, Examiner | List with question counts                       |
| POST   | `/subjects`      | Admin, Examiner | Create `{ name, description? }` (`201`)         |
| PUT    | `/subjects/{id}` | Admin, Examiner | Update                                          |
| DELETE | `/subjects/{id}` | Admin           | Delete (`204`); `409` if it has questions/exams |

Response item: `{ "id": 1, "name": "Computer Science", "description": "...", "questionCount": 6 }`. Duplicate name → `409`.

## Questions (question bank)

| Method | Path                                        | Role                        | Description                              |
| ------ | ------------------------------------------- | --------------------------- | ---------------------------------------- |
| GET    | `/questions?subjectId=&difficulty=&search=` | Admin (all), Examiner (own) | List with options and the correct answer |
| GET    | `/questions/{id}`                           | Admin, Examiner (owner)     | One question                             |
| POST   | `/questions`                                | Examiner                    | Create (`201`)                           |
| PUT    | `/questions/{id}`                           | Examiner (owner)            | Update                                   |
| DELETE | `/questions/{id}`                           | Examiner (owner)            | Delete (`204`)                           |
| POST   | `/questions/import`                         | Examiner                    | Import a CSV file of questions (`201`)   |
| GET    | `/questions/import/template`                | Examiner                    | CSV file with only the column headings   |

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

Rules: exactly 4 different, non-empty options (≤ 500 characters); `correctOptionIndex` 0-3; marks 1-100; text 5-2000 characters.
Editing keeps the option ids. `409` when deleting a question used in an exam, changing the marks of a question in an exam,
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

Examiners manage their own exams; admins can see and manage all exams.

| Method | Path                          | Role            | Description                                                   |
| ------ | ----------------------------- | --------------- | ------------------------------------------------------------- |
| GET    | `/exams`                      | Admin, Examiner | List with status (`Upcoming`/`Active`/`Completed`) and counts |
| GET    | `/exams/{id}`                 | Admin, Examiner | Details with ordered questions and assigned students          |
| GET    | `/exams/assignable-students`  | Admin, Examiner | Active students                                               |
| POST   | `/exams`                      | Examiner        | Create (`201`)                                                |
| PUT    | `/exams/{id}`                 | Admin, Examiner | Update (only before the first attempt)                        |
| PUT    | `/exams/{id}/students`        | Admin, Examiner | Replace assigned students `{ studentIds: [..] }`              |
| PATCH  | `/exams/{id}/publish`         | Admin, Examiner | `{ "isPublished": true }`                                     |
| PATCH  | `/exams/{id}/results-publish` | Admin, Examiner | `{ "isPublished": true }` - students can see their marks      |
| DELETE | `/exams/{id}`                 | Admin, Examiner | Delete (only before the first attempt)                        |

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
  "isPublished": true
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
  "totalMarks": 6,
  "passingMarks": 3,
  "questionCount": 3,
  "assignedCount": 2,
  "attemptCount": 0,
  "createdByName": "Priya Sharma"
}
```

Rules (`400` with a clear message): end after start and in the future; duration 1-1440 minutes and not longer than the
window; at least one question, no duplicates, all from the owner's bank and the exam's subject; passing marks ≤ total
marks (total is calculated from the questions); only active students can be assigned; publishing needs at least one
student. After the first attempt the exam cannot be edited, unpublished or deleted, and a started student cannot be
removed (`409`).

## Attempts and answers (Student)

| Method | Path                                     | Description                                               |
| ------ | ---------------------------------------- | --------------------------------------------------------- |
| GET    | `/student/exams`                         | Assigned, published exams with my attempt status          |
| POST   | `/student/exams/{examId}/attempt`        | **Start** the exam, or **resume** the attempt in progress |
| PUT    | `/student/attempts/{attemptId}/answers`  | Save one or more answers (batch)                          |
| POST   | `/student/attempts/{attemptId}/submit`   | Submit (final)                                            |
| POST   | `/student/attempts/{attemptId}/activity` | Record a browser activity event (`204`)                   |
| GET    | `/student/results`                       | My results for exams whose results are published          |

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
      "selectedOptionId": null
    }
  ]
}
```

- Options never include the correct answer.
- `deadlineUtc` = earlier of (start + duration) and the exam's end time, calculated by the server.
- `serverNowUtc` lets the browser correct its countdown for a wrong device clock.
- Errors: `403` "This exam has not started yet." / "This exam has ended. It can no longer be started.",
  `404` not assigned or not published, `409` "You have already submitted this exam." or "Time is over. Your exam was submitted automatically."

### Save answers

`PUT /student/attempts/1/answers`

```json
{
  "answers": [
    { "questionId": 1, "selectedOptionId": 2 },
    { "questionId": 2, "selectedOptionId": null }
  ]
}
```

`200 OK` → `{ "savedCount": 2, "serverNowUtc": "...", "deadlineUtc": "..." }`. `null` clears an answer.
Errors: `400` question not in the exam / option of another question / same question twice / empty list,
`404` another student's attempt, `409` already submitted or time over (the attempt is finalized at that moment).

### Submit

`POST /student/attempts/1/submit` → `200 OK`

```json
{ "status": "Submitted", "submittedAtUtc": "2026-12-15T06:40:10.2Z", "result": null }
```

`result` is filled only if the examiner already published results. Submitting again returns
`409` "You have already submitted this exam." A submit that arrives after the deadline is stored as `AutoSubmitted`.

**Automatic submission:** a background service finalizes every in-progress attempt when its deadline passes (checked
every 5 seconds), even if the browser is closed. `submittedAtUtc` is then the deadline itself.

### Evaluation

Correct answer = the question's marks; wrong or unanswered = 0 (no negative marking).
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

`eventType`: `TabHidden`, `WindowBlur`, `FullscreenExit`, `Copy`, `Cut`, `Paste`, `ContextMenu`.
Only for your own attempt while it is in progress (`404` / `409` otherwise). The server stores its own receive time.

## Results

| Method | Path                      | Role                              | Description                      |
| ------ | ------------------------- | --------------------------------- | -------------------------------- |
| GET    | `/results?examId=`        | Admin (all), Examiner (own exams) | Results, optionally for one exam |
| GET    | `/results/export?examId=` | Admin (all), Examiner (own exams) | One exam's results as a CSV file |
| GET    | `/student/results`        | Student                           | Own results, published only      |

Result item:

```json
{
  "attemptId": 1,
  "examId": 1,
  "examTitle": "C# and Web Basics Quiz",
  "studentId": 3,
  "studentName": "Rahul Verma",
  "studentEmail": "student1@examsphere.test",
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
Rahul Verma,student1@examsphere.test,Submitted,2026-12-15T06:35:33Z,2026-12-15T06:40:10Z,2,15,13.33,Fail,1,1,4
```

`examId` is required (`400` without it); an exam that does not exist or belongs to another examiner returns `404`.

**CSV format (all exports):** UTF-8 with a byte order mark (Excel shows names in any language correctly), CRLF line
endings and RFC 4180 quoting. Times are UTC in ISO 8601 and numbers use a dot for decimals. A cell that starts with
`=`, `+`, `-`, `@`, a tab or a carriage return gets a leading `'`, so a spreadsheet shows it as text instead of running
it as a formula (CSV injection); this matters because activity details are sent by the student's browser.

## Monitoring and dashboard (Admin, Examiner)

Examiners only see their own exams and the students assigned to them; admins see everything.

| Method | Path                                                    | Description                                                                    |
| ------ | ------------------------------------------------------- | ------------------------------------------------------------------------------ |
| GET    | `/dashboard`                                            | Totals, exam status counts, per-exam participation and pass/fail, event counts |
| GET    | `/monitoring/logs?examId=&studentId=&attemptId=`        | Activity log entries, newest first (max 1000)                                  |
| GET    | `/monitoring/logs/export?examId=&studentId=&attemptId=` | The same entries (same filters and limit) as a CSV file, `activity-logs.csv`   |
| GET    | `/monitoring/exams/{examId}`                            | Live monitor: each assigned student's attempt, progress and event counts       |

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
    "ContextMenu": 0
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
Recorded (UTC),Exam,Student,Email,Event,Details,Warning shown,Away (seconds),Device time (UTC)
2026-12-15T06:41:16Z,C# and Web Basics Quiz,Ananya Gupta,student2@examsphere.test,TabHidden,Left the exam tab,Tab switch recorded (1). Leaving the exam is logged for the examiner.,5,2026-12-15T06:41:15Z
```

`GET /monitoring/exams/1` item:

```json
{
  "studentId": 4,
  "studentName": "Ananya Gupta",
  "studentEmail": "student2@examsphere.test",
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
    "ContextMenu": 0
  },
  "lastEventAtUtc": "2026-12-15T06:41:16.574Z"
}
```

> Browser monitoring is **best-effort**. Events are review signals for the examiner; they never change marks and do not
> prove or prevent cheating.
