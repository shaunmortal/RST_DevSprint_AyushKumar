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
| 413    | Camera clip larger than 3 MB, or AI review snapshot larger than 150 KB                         |
| 415    | Camera clip that is not `video/webm` or `video/mp4`                                            |
| 429    | Too many login attempts, camera clip uploads or AI review snapshots                            |
| 500    | Unexpected error (logged on the server; no internal details are returned)                      |
| 503    | AI review queue full: the snapshot is skipped (`Retry-After` says when to send the next one)   |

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
  "isPublished": true,
  "requireCamera": true,
  "wrongAnswerPenalty": 1,
  "unansweredPenalty": 0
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
  "totalMarks": 6,
  "passingMarks": 3,
  "wrongAnswerPenalty": 1,
  "unansweredPenalty": 0,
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

`requireCamera` (optional, default `false`): students must keep their webcam on during the exam; the exam page records
it in short clips for the examiner (see [Camera clips](#camera-clips)).

`wrongAnswerPenalty` and `unansweredPenalty` (optional, 0-100, default `0`): the marking rules. Each wrong answer and each
unanswered question loses that many marks; with the default `0` they get zero marks. The total never goes below 0. Both
are also on every `/student/exams` item, so students see the rules before they start.

## Attempts and answers (Student)

| Method | Path                                         | Description                                               |
| ------ | -------------------------------------------- | --------------------------------------------------------- |
| GET    | `/student/exams`                             | Assigned, published exams with my attempt status          |
| POST   | `/student/exams/{examId}/attempt`            | **Start** the exam, or **resume** the attempt in progress |
| PUT    | `/student/attempts/{attemptId}/answers`      | Save one or more answers (batch)                          |
| POST   | `/student/attempts/{attemptId}/submit`       | Submit (final)                                            |
| POST   | `/student/attempts/{attemptId}/activity`     | Record a browser activity event (`204`)                   |
| POST   | `/student/attempts/{attemptId}/camera-clips` | Upload a webcam clip (`201`)                              |
| POST   | `/student/attempts/{attemptId}/ai-snapshots` | Send a webcam snapshot for the optional AI review (`202`) |
| GET    | `/student/results`                           | My results for exams whose results are published          |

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
  "requireCamera": true,
  "aiSnapshotIntervalSeconds": 30,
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
      "selectedOptionId": null
    }
  ]
}
```

- Options never include the correct answer.
- `deadlineUtc` = earlier of (start + duration) and the exam's end time, calculated by the server.
- `serverNowUtc` lets the browser correct its countdown for a wrong device clock.
- `requireCamera`: the exam page records the webcam (also on every `/student/exams` item, so the browser can ask for the
  camera before the attempt starts).
- `aiSnapshotIntervalSeconds`: how often the exam page sends a webcam snapshot for the
  [AI webcam review](#ai-webcam-review), or `null` when the review is off (no API key on the server, or no camera).
  Also on every `/student/exams` item, so the start dialog can tell the student before they consent.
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
{
  "status": "Submitted",
  "submittedAtUtc": "2026-12-15T06:40:10.2Z",
  "result": null
}
```

`result` is filled only if the examiner already published results. Submitting again returns
`409` "You have already submitted this exam." A submit that arrives after the deadline is stored as `AutoSubmitted`.

**Automatic submission:** a background service finalizes every in-progress attempt when its deadline passes (checked
every 5 seconds), even if the browser is closed. `submittedAtUtc` is then the deadline itself.

### Evaluation

Correct answer = the question's marks; a wrong answer and an unanswered question lose the exam's `wrongAnswerPenalty` and `unansweredPenalty` (both 0 by default, so they get zero marks). The total never goes below 0.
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
webcam stopped or could not be started), `ConnectionLost` (the device was offline), `PaperTampered` (the page was
changed outside the app), and from the AI face and phone checks of camera exams: `FaceMissing`, `MultipleFaces`,
`LookingAway`, `PhoneDetected` and `FaceCheckOff` (the checks could not run on the device; `details` gives the reason).
Only for your own attempt while it is in progress (`404` / `409` otherwise). The server stores its own receive time.
`AiFlag` is recorded only by the server's [AI webcam review](#ai-webcam-review); sending it here returns `400`.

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

### Camera clips

For exams with `requireCamera`, the exam page records the webcam in independent clips of about 30 seconds. Each clip is
a complete, playable file, uploaded as soon as it ends; clips recorded while offline are queued and uploaded later.

`POST /student/attempts/1/camera-clips?startedAt=2026-12-15T06:36:03.120Z&durationMs=30000` with the raw video as the
body and `Content-Type: video/webm` or `video/mp4` (parameters such as `;codecs=vp8` are allowed) → `201 Created`

```json
{
  "id": 12,
  "recordedFromUtc": "2026-12-15T06:36:03.12Z",
  "recordedToUtc": "2026-12-15T06:36:33.12Z",
  "sizeBytes": 452311
}
```

- `startedAt`: when the clip started by the browser's clock, ISO 8601 with offset (URL-encode a `+` as `%2B`).
  `durationMs`: 1000-120000.
- The server keeps every clip inside the attempt: `recordedFromUtc` is `startedAt` moved into [attempt start, now] and
  `recordedToUtc` is `recordedFromUtc` + `durationMs`, but never later than now.
- Accepted while the attempt is in progress and up to **10 minutes after it was submitted**, for clips that arrive late.
- Limits: 3 MB per clip, 400 clips and 400 MB per attempt, 12 uploads per minute per student.
- Errors: `400` missing `startedAt`, `durationMs` out of range or empty body, `404` another student's attempt, `409` the
  attempt ended more than 10 minutes ago or "The recording limit for this attempt was reached.", `413` clip above
  3 MB, `415` other content type, `429` too many uploads.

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
  `AI review (claude-opus-5-5, high confidence): phone visible - A phone is on the desk.`
- Limits: 150 KB per snapshot, and the file must start with the JPEG signature `FF D8 FF` (the declared content type is
  not trusted). Uploads per minute per student: twice the configured rate, so 4 at the default 30-second interval.
- Errors: `400` no `snapshot` file, not a JPEG, or a request body above 200 KB ("Request body too large"), `404` "AI
  webcam review is not enabled on this server." or another student's attempt, `409` the attempt is no longer in
  progress or the exam does not use the camera, `413` a snapshot above 150 KB, `429` too many uploads, `503` the review
  queue is full (with `Retry-After: 30`; this snapshot is skipped).

## Results

| Method | Path               | Role                              | Description                      |
| ------ | ------------------ | --------------------------------- | -------------------------------- |
| GET    | `/results?examId=` | Admin (all), Examiner (own exams) | Results, optionally for one exam |
| GET    | `/student/results` | Student                           | Own results, published only      |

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

## Monitoring and dashboard (Admin, Examiner)

Examiners only see their own exams and the students assigned to them; admins see everything.

| Method | Path                                             | Description                                                                    |
| ------ | ------------------------------------------------ | ------------------------------------------------------------------------------ |
| GET    | `/dashboard`                                     | Totals, exam status counts, per-exam participation and pass/fail, event counts |
| GET    | `/monitoring/logs?examId=&studentId=&attemptId=` | Activity log entries, newest first (max 1000)                                  |
| GET    | `/monitoring/exams/{examId}`                     | Live monitor: assigned students' attempts, progress, events, review priority   |
| GET    | `/monitoring/attempts/{attemptId}/camera-clips`  | Camera clips of one attempt in recording order, without the videos             |
| GET    | `/monitoring/camera-clips/{clipId}`              | Plays one camera clip: the video with its content type                         |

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
    "AiFlag": 0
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
    "ContextMenu": 0,
    "CameraOff": 0,
    "ConnectionLost": 0,
    "PaperTampered": 0,
    "FaceMissing": 0,
    "MultipleFaces": 0,
    "LookingAway": 1,
    "PhoneDetected": 1,
    "FaceCheckOff": 0,
    "AiFlag": 0
  },
  "lastEventAtUtc": "2026-12-15T06:41:16.574Z",
  "cameraClipCount": 4,
  "lastCameraClipAtUtc": "2026-12-15T06:43:12.5Z",
  "reviewPriority": "High",
  "reviewReasons": ["PhoneDetected", "TabHidden", "FullscreenExit"]
}
```

`reviewPriority` (`None`, `Low`, `Medium`, `High`) tells an examiner whose clips and log to check first, and
`reviewReasons` lists up to 3 event types that weighed most. Each event scores 5 points (`PhoneDetected`,
`MultipleFaces`, `PaperTampered`, `AiFlag`), 2 (`FaceMissing`, `TabHidden`, `FullscreenExit`, `CameraOff`, `FaceCheckOff`), 1
(`LookingAway`, `WindowBlur`, `Copy`, `Cut`, `Paste`, `ContextMenu`) or 0 (`ConnectionLost`); `Low` starts at 1 point,
`Medium` at 5 and `High` at 10. The example scores 12. The priority is a review aid only and never changes marks.

`lastCameraClipAtUtc` is the end of the latest clip, so a camera that stopped uploading is easy to spot. Whether the exam
requires the camera is `exam.requireCamera` in `GET /exams/{id}`.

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

> Browser monitoring and the AI face and phone checks are **best-effort**. Events, the review priority and camera clips
> are review signals for the examiner; they never change marks and do not prove or prevent cheating.
