# ER Diagram

Invigilo uses **PostgreSQL** through **Entity Framework Core** (code-first). The schema is created by the migration
`backend/Migrations/20261215061204_InitialSchema.cs` and the later migrations in `backend/Migrations` (the latest,
`AddStudentGroups`, adds the `StudentGroups` and `StudentGroupMembers` tables), and is applied automatically when the
API starts in Development.

## Entity relationships

```mermaid
erDiagram
    Users ||--o{ Questions : "creates (CreatedById)"
    Users ||--o{ Examinations : "creates (CreatedById)"
    Users ||--o{ ExamAssignments : "is assigned (StudentId)"
    Users ||--o{ ExamAttempts : "attempts (StudentId)"
    Users ||--o{ StudentGroupMembers : "belongs to (StudentId)"
    StudentGroups ||--o{ StudentGroupMembers : "contains"
    Subjects ||--o{ Questions : "groups"
    Subjects ||--o{ Examinations : "groups"
    Questions ||--|{ QuestionOptions : "has exactly 4"
    Questions ||--o{ ExamQuestions : "used in"
    Examinations ||--o{ ExamQuestions : "contains"
    Examinations ||--o{ ExamAssignments : "assigned to"
    Examinations ||--o{ ExamAttempts : "attempted in"
    ExamAttempts ||--o{ StudentAnswers : "saves"
    ExamAttempts ||--o| ExamResults : "evaluated as"
    ExamAttempts ||--o{ ExamActivityLogs : "records"
    Users |o--o{ ExamActivityLogs : "warns or ends (ExaminerId)"
    ExamAttempts ||--o{ CameraClips : "recorded in"
    ExamAttempts ||--o{ IdentityPhotos : "identified by"
    Questions ||--o{ StudentAnswers : "answered"
    QuestionOptions ||--o{ StudentAnswers : "selected"

    Users {
        int Id PK
        varchar(120) FullName
        varchar(256) Email UK "stored lowercase"
        text PasswordHash "PBKDF2 (ASP.NET Core Identity hasher)"
        varchar(30) Role "Admin | Examiner | Student"
        boolean IsActive
        timestamptz CreatedAtUtc
    }
    StudentGroups {
        int Id PK
        varchar(80) Name UK "compared without letter case"
    }
    StudentGroupMembers {
        int StudentGroupId PK, FK
        int StudentId PK, FK
    }
    Subjects {
        int Id PK
        varchar(100) Name UK
        varchar(500) Description "nullable"
        timestamptz CreatedAtUtc
    }
    Questions {
        int Id PK
        int SubjectId FK
        varchar(2000) Text
        int Marks "CHECK > 0"
        varchar(30) Difficulty "Easy | Medium | Hard"
        int CreatedById FK
        timestamptz CreatedAtUtc
    }
    QuestionOptions {
        int Id PK
        int QuestionId FK
        varchar(500) Text
        boolean IsCorrect "exactly one per question"
        int DisplayOrder "1-4"
    }
    Examinations {
        int Id PK
        varchar(200) Title
        varchar(2000) Description "instructions, nullable"
        int SubjectId FK
        int CreatedById FK
        int TotalMarks "sum of question marks"
        int PassingMarks
        int WrongAnswerPenalty "marks lost per wrong answer, default 0"
        int UnansweredPenalty "marks lost per unanswered question, default 0"
        timestamptz StartAtUtc
        timestamptz EndAtUtc "CHECK > StartAtUtc"
        int DurationMinutes "nullable, CHECK > 0"
        boolean IsPublished
        boolean ResultsPublished
        boolean RequireCamera "record the webcam during attempts"
        boolean ShuffleQuestions "own question order per student, default false"
        boolean ShuffleOptions "own option order per student, default false"
        timestamptz CreatedAtUtc
    }
    ExamQuestions {
        int ExaminationId PK, FK
        int QuestionId PK, FK
        int DisplayOrder
    }
    ExamAssignments {
        int ExaminationId PK, FK
        int StudentId PK, FK
        timestamptz AssignedAtUtc
    }
    ExamAttempts {
        int Id PK
        int ExaminationId FK "UK with StudentId"
        int StudentId FK
        timestamptz StartedAtUtc
        timestamptz DeadlineUtc "min(start + duration, exam end)"
        timestamptz SubmittedAtUtc "nullable"
        varchar(30) Status "InProgress | Submitted | AutoSubmitted | EndedByExaminer"
        bigint ShuffleSeed "random, set at start; gives the student's order"
        xid xmin "row version (concurrency token)"
    }
    StudentAnswers {
        int Id PK
        int AttemptId FK "UK with QuestionId"
        int QuestionId FK
        int SelectedOptionId FK "nullable = not answered"
        boolean MarkedForReview "reminder only, never scored"
        timestamptz UpdatedAtUtc
    }
    ExamResults {
        int Id PK
        int AttemptId FK, UK "one result per attempt"
        int TotalMarks
        int ObtainedMarks
        numeric Percentage "numeric(5,2)"
        boolean IsPassed
        int CorrectCount
        int WrongCount
        int UnansweredCount
        timestamptz EvaluatedAtUtc
    }
    ExamActivityLogs {
        bigint Id PK
        int AttemptId FK
        varchar(30) EventType "TabHidden | WindowBlur | FullscreenExit | Copy | Cut | Paste | ContextMenu | CameraOff | ConnectionLost | PaperTampered | FaceMissing | MultipleFaces | LookingAway | PhoneDetected | FaceCheckOff | ExaminerWarning | ExaminerEndedAttempt | AiFlag | VoiceDetected | MicrophoneOff"
        varchar(500) Details "nullable"
        varchar(300) WarningShown "nullable; the examiner's text for their entries"
        int ExaminerId FK "nullable; who warned or ended (examiner entries only)"
        int DurationSeconds "nullable"
        timestamptz RecordedAtUtc "server time (authoritative)"
        timestamptz ClientTimeUtc "browser time (informational)"
    }
    CameraClips {
        bigint Id PK
        int AttemptId FK
        timestamptz RecordedFromUtc "kept inside the attempt by the server"
        timestamptz RecordedToUtc
        timestamptz ReceivedAtUtc "server receive time"
        varchar(100) ContentType "video/webm or video/mp4, with or without audio"
        int SizeBytes "at most 3 MB"
        bytea Data "the video clip"
    }
    IdentityPhotos {
        bigint Id PK
        int AttemptId FK "UK with Pose"
        varchar(30) Pose "Centre | Left | Right"
        varchar(100) ContentType "image/jpeg"
        bytea Data "the JPEG photo"
        int SizeBytes "at most 150 KB"
        timestamptz CapturedAtUtc "server receive time"
    }
```

## Tables

All timestamps are `timestamp with time zone` and are always written in **UTC**; the React app shows them in the
configured time zone (`REACT_APP_TIME_ZONE`, or the browser's zone when it is unset). Enums are stored as readable
text (`varchar(30)`), not numbers.

| Table                 | Purpose                                                                                                      | Key columns / rules                                                                                                                      |
| --------------------- | ------------------------------------------------------------------------------------------------------------ | ---------------------------------------------------------------------------------------------------------------------------------------- |
| `Users`               | Admins, examiners and students                                                                               | `Email` unique (lowercase); only `PasswordHash` is stored; `IsActive = false` blocks login and existing tokens                           |
| `StudentGroups`       | Named lists of students, used to pick the students of an exam                                                | `Name` unique in any letter case (collation `case_insensitive`); not linked to exams                                                     |
| `StudentGroupMembers` | Students in a group                                                                                          | Composite key (`StudentGroupId`, `StudentId`)                                                                                            |
| `Subjects`            | Groups questions and exams                                                                                   | `Name` unique                                                                                                                            |
| `Questions`           | MCQ question bank, owned by the examiner who created it                                                      | `Marks > 0`                                                                                                                              |
| `QuestionOptions`     | The 4 options of a question                                                                                  | Exactly one `IsCorrect`; ids stay the same when a question is edited (answers point to them)                                             |
| `Examinations`        | Scheduled exam with optional duration                                                                        | `EndAtUtc > StartAtUtc`; `DurationMinutes` null or `> 0`; `TotalMarks` calculated from the chosen questions                              |
| `ExamQuestions`       | Questions in an exam, in the examiner's order                                                                | Composite key (`ExaminationId`, `QuestionId`)                                                                                            |
| `ExamAssignments`     | Students allowed to take an exam                                                                             | Composite key (`ExaminationId`, `StudentId`)                                                                                             |
| `ExamAttempts`        | One attempt per student per exam                                                                             | Unique (`ExaminationId`, `StudentId`); `xmin` row version; index (`Status`, `DeadlineUtc`) for the auto-submit service                   |
| `StudentAnswers`      | The selected option and review mark per question                                                             | Unique (`AttemptId`, `QuestionId`); `SelectedOptionId` null = not answered; `MarkedForReview` never changes the score                    |
| `ExamResults`         | Evaluation of a finalized attempt                                                                            | Unique `AttemptId`, so a result can only be created once                                                                                 |
| `ExamActivityLogs`    | Attempt timeline: browser, face check, voice and AI review events (review signals only) and examiner actions | Index (`AttemptId`, `RecordedAtUtc`)                                                                                                     |
| `CameraClips`         | Webcam clips of about 30 seconds (review evidence only)                                                      | Index (`AttemptId`, `RecordedFromUtc`); at most 4 clips per planned minute + 40, and 400 MB, per attempt; list queries never read `Data` |
| `IdentityPhotos`      | Photos taken before a camera exam (review evidence)                                                          | Unique (`AttemptId`, `Pose`); one JPEG of at most 150 KB per pose; exam staff only; list queries never read `Data`                       |

## Foreign keys and delete behaviour

| Foreign key                                             | On delete | Why                                                                   |
| ------------------------------------------------------- | --------- | --------------------------------------------------------------------- |
| `StudentGroupMembers.StudentGroupId → StudentGroups.Id` | Cascade   | Deleting a group removes its memberships only                         |
| `StudentGroupMembers.StudentId → Users.Id`              | Restrict  | Users are deactivated, never deleted                                  |
| `Questions.SubjectId → Subjects.Id`                     | Restrict  | A subject in use cannot be deleted (the API returns 409)              |
| `Questions.CreatedById → Users.Id`                      | Restrict  | Users are deactivated, never deleted                                  |
| `QuestionOptions.QuestionId → Questions.Id`             | Cascade   | Options belong to their question                                      |
| `Examinations.SubjectId → Subjects.Id`                  | Restrict  | Same as questions                                                     |
| `Examinations.CreatedById → Users.Id`                   | Restrict  | Same as questions                                                     |
| `ExamQuestions.ExaminationId → Examinations.Id`         | Cascade   | Deleting an exam (only possible before any attempt) removes its links |
| `ExamQuestions.QuestionId → Questions.Id`               | Restrict  | A question used in an exam cannot be deleted                          |
| `ExamAssignments.ExaminationId → Examinations.Id`       | Cascade   | Same as exam questions                                                |
| `ExamAssignments.StudentId → Users.Id`                  | Restrict  | Users are never deleted                                               |
| `ExamAttempts.ExaminationId → Examinations.Id`          | Restrict  | An exam with attempts can never be deleted, so results are kept       |
| `ExamAttempts.StudentId → Users.Id`                     | Restrict  | Users are never deleted                                               |
| `StudentAnswers.AttemptId → ExamAttempts.Id`            | Cascade   | Answers belong to their attempt                                       |
| `StudentAnswers.QuestionId → Questions.Id`              | Restrict  | Keeps answered questions                                              |
| `StudentAnswers.SelectedOptionId → QuestionOptions.Id`  | Restrict  | Keeps answered options                                                |
| `ExamResults.AttemptId → ExamAttempts.Id`               | Cascade   | One-to-one with the attempt                                           |
| `ExamActivityLogs.AttemptId → ExamAttempts.Id`          | Cascade   | Logs belong to their attempt                                          |
| `ExamActivityLogs.ExaminerId → Users.Id`                | Restrict  | Users are never deleted                                               |
| `CameraClips.AttemptId → ExamAttempts.Id`               | Cascade   | Clips belong to their attempt                                         |
| `IdentityPhotos.AttemptId → ExamAttempts.Id`            | Cascade   | Photos belong to their attempt                                        |

## Indexes

| Table              | Index                            | Unique |
| ------------------ | -------------------------------- | ------ |
| `Users`            | `Email`                          | Yes    |
| `StudentGroups`    | `Name` (any letter case)         | Yes    |
| `Subjects`         | `Name`                           | Yes    |
| `ExamAttempts`     | (`ExaminationId`, `StudentId`)   | Yes    |
| `ExamAttempts`     | (`Status`, `DeadlineUtc`)        | No     |
| `StudentAnswers`   | (`AttemptId`, `QuestionId`)      | Yes    |
| `ExamResults`      | `AttemptId`                      | Yes    |
| `ExamActivityLogs` | (`AttemptId`, `RecordedAtUtc`)   | No     |
| `CameraClips`      | (`AttemptId`, `RecordedFromUtc`) | No     |
| `IdentityPhotos`   | (`AttemptId`, `Pose`)            | Yes    |
| Every foreign key  | Single-column index (EF Core)    | No     |
