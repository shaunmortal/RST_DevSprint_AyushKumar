using Invigilo.Api.Models;
using Invigilo.Api.Services;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Invigilo.Api.Data;

/// <summary>
/// Applies pending migrations and fills an empty database with demo data (development only).
/// Demo credentials are listed in README.md; they are not real passwords.
/// </summary>
public static class DbSeeder
{
    public static async Task MigrateAndSeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;

        await db.Database.MigrateAsync();
        if (await db.Users.AnyAsync())
        {
            return;
        }

        // All or nothing: the seed only runs while there are no users, so a half-written seed could never be finished.
        await using var transaction = await db.Database.BeginTransactionAsync();

        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();
        User NewUser(string name, string email, UserRole role, string password)
        {
            var user = new User
            {
                FullName = name,
                Email = email,
                Role = role,
                CreatedAtUtc = now,
            };
            user.PasswordHash = hasher.HashPassword(user, password);
            return user;
        }

        var examiner = NewUser("Priya Sharma", "examiner@invigilo.test", UserRole.Examiner, "Examiner@123");
        User[] students =
        [
            NewUser("Rahul Verma", "student1@invigilo.test", UserRole.Student, "Student@123"),
            NewUser("Ananya Gupta", "student2@invigilo.test", UserRole.Student, "Student@123"),
        ];
        db.Users.Add(NewUser("System Admin", "admin@invigilo.test", UserRole.Admin, "Admin@123"));
        db.Users.Add(examiner);
        db.Users.AddRange(students);
        db.StudentGroups.Add(
            new StudentGroup
            {
                Name = "BCA Semester 5",
                Members = [.. students.Select(student => new StudentGroupMember { Student = student })],
            }
        );

        var computerScience = new Subject
        {
            Name = "Computer Science",
            Description = "Programming, .NET and data structures",
            CreatedAtUtc = now,
        };
        var mathematics = new Subject
        {
            Name = "Mathematics",
            Description = "Arithmetic and algebra basics",
            CreatedAtUtc = now,
        };
        db.Subjects.AddRange(computerScience, mathematics);

        Question NewQuestion(Subject subject, string text, int marks, Difficulty level, int correct, params string[] options) =>
            new()
            {
                Subject = subject,
                Text = text,
                Marks = marks,
                Difficulty = level,
                CreatedBy = examiner,
                CreatedAtUtc = now,
                Options = options
                    .Select((option, index) => new QuestionOption
                    {
                        Text = option,
                        IsCorrect = index == correct,
                        DisplayOrder = index + 1,
                    })
                    .ToList(),
            };

        Question[] csQuestions =
        [
            NewQuestion(computerScience, "Which C# keyword stops a class from being inherited?", 2, Difficulty.Easy, 1, "static", "sealed", "abstract", "readonly"),
            NewQuestion(computerScience, "Which data structure works on First-In-First-Out (FIFO)?", 2, Difficulty.Easy, 1, "Stack", "Queue", "Tree", "Graph"),
            NewQuestion(computerScience, "Inside an async method, which keyword waits for a Task without blocking the thread?", 2, Difficulty.Easy, 0, "await", "yield", "lock", "wait"),
            NewQuestion(computerScience, "Which HTTP status code means the user is logged in but not allowed to access the resource?", 3, Difficulty.Medium, 1, "401 Unauthorized", "403 Forbidden", "404 Not Found", "500 Internal Server Error"),
            NewQuestion(computerScience, "Which command creates a new Entity Framework Core migration?", 3, Difficulty.Medium, 0, "dotnet ef migrations add", "dotnet ef database drop", "dotnet new migration", "dotnet build --migrate"),
            NewQuestion(computerScience, "What is the time complexity of searching a balanced binary search tree?", 3, Difficulty.Hard, 1, "O(1)", "O(log n)", "O(n)", "O(n log n)"),
        ];
        Question[] mathQuestions =
        [
            NewQuestion(mathematics, "What is 15% of 200?", 2, Difficulty.Easy, 1, "15", "30", "20", "25"),
            NewQuestion(mathematics, "If x + 3 = 10, what is x?", 2, Difficulty.Easy, 1, "6", "7", "8", "13"),
        ];
        Question[] aptitudeQuestions =
        [
            NewQuestion(mathematics, "What is 12 × 8?", 2, Difficulty.Easy, 0, "96", "86", "108", "98"),
            NewQuestion(mathematics, "What is the square root of 144?", 2, Difficulty.Easy, 2, "14", "16", "12", "11"),
            NewQuestion(mathematics, "A train covers 120 km in 2 hours. What is its average speed?", 3, Difficulty.Medium, 1, "240 km/h", "60 km/h", "50 km/h", "70 km/h"),
        ];
        Question[] dataStructureQuestions =
        [
            NewQuestion(computerScience, "Which data structure works on Last-In-First-Out (LIFO)?", 2, Difficulty.Easy, 1, "Queue", "Stack", "Heap", "Linked list"),
            NewQuestion(computerScience, "What is the worst-case time complexity of quicksort?", 3, Difficulty.Medium, 2, "O(n log n)", "O(log n)", "O(n^2)", "O(n)"),
            NewQuestion(computerScience, "Which data structure finds a value by its key in O(1) time on average?", 3, Difficulty.Medium, 0, "Hash table", "Binary search tree", "Linked list", "Queue"),
            NewQuestion(computerScience, "Which traversal visits the keys of a binary search tree in sorted order?", 2, Difficulty.Hard, 3, "Pre-order", "Post-order", "Level-order", "In-order"),
        ];
        db.Questions.AddRange([.. csQuestions, .. mathQuestions, .. aptitudeQuestions, .. dataStructureQuestions]);

        // Active now and without the webcam, so the student flow works on any laptop.
        db.Examinations.Add(NewExam("C# and Web Basics Quiz", computerScience, csQuestions, now.AddMinutes(-5), now.AddDays(7), 30));
        // Active now with the webcam, to show the recording and the clips in the live monitor.
        db.Examinations.Add(NewExam("Aptitude Quiz with Webcam", mathematics, aptitudeQuestions, now.AddMinutes(-5), now.AddDays(7), 15, requireCamera: true));
        // Starts tomorrow, to show that students cannot start before the scheduled time.
        db.Examinations.Add(NewExam("Mathematics Unit Test", mathematics, mathQuestions, now.AddDays(1), now.AddDays(1).AddHours(2), 20));
        // Ended an hour ago with results published: the first student has a result, the second never
        // started, to show that an exam cannot be started after its end time.
        var endedExam = NewExam("Data Structures Mock Test", computerScience, dataStructureQuestions, now.AddHours(-3), now.AddHours(-1), 30);
        db.Examinations.Add(endedExam);

        await db.SaveChangesAsync();
        var finalizer = scope.ServiceProvider.GetRequiredService<AttemptFinalizer>();
        await AddFinishedAttemptAsync(db, finalizer, endedExam, dataStructureQuestions, students[0]);
        await transaction.CommitAsync();

        Examination NewExam(string title, Subject subject, Question[] questions, DateTime start, DateTime end, int minutes, bool requireCamera = false)
        {
            var total = questions.Sum(q => q.Marks);
            return new Examination
            {
                Title = title,
                Description = requireCamera
                    ? "This exam records your webcam: allow the camera when the browser asks. Answers are saved automatically."
                    : "Read each question carefully. Answers are saved automatically.",
                Subject = subject,
                CreatedBy = examiner,
                TotalMarks = total,
                PassingMarks = (int)Math.Ceiling(total * 0.4),
                StartAtUtc = start,
                EndAtUtc = end,
                DurationMinutes = minutes,
                RequireCamera = requireCamera,
                IsPublished = true,
                // Results of an exam that has already ended are out, so students can see them.
                ResultsPublished = end <= now,
                CreatedAtUtc = now,
                Questions = questions
                    .Select((question, index) => new ExamQuestion { Question = question, DisplayOrder = index + 1 })
                    .ToList(),
                Assignments = students
                    .Select(student => new ExamAssignment { Student = student, AssignedAtUtc = now })
                    .ToList(),
            };
        }
    }

    /// <summary>
    /// A student's attempt at an exam that has ended: two right answers, one wrong, one question left open.
    /// The deadline has passed, so it is finalized the way the auto-submit service finalizes attempts,
    /// with the real scoring code: the stored result always matches the marking rules.
    /// </summary>
    private static async Task AddFinishedAttemptAsync(
        AppDbContext db,
        AttemptFinalizer finalizer,
        Examination exam,
        Question[] questions,
        User student
    )
    {
        var startedAt = exam.StartAtUtc.AddMinutes(20);
        StudentAnswer Answer(Question question, bool correct, int minutesIn) =>
            new()
            {
                QuestionId = question.Id,
                SelectedOptionId = question.Options.First(o => o.IsCorrect == correct).Id,
                UpdatedAtUtc = startedAt.AddMinutes(minutesIn),
            };

        var attempt = new ExamAttempt
        {
            ExaminationId = exam.Id,
            StudentId = student.Id,
            StartedAtUtc = startedAt,
            DeadlineUtc = ExamSchedule.AttemptDeadline(startedAt, exam.EndAtUtc, exam.DurationMinutes),
            Status = AttemptStatus.InProgress,
            Answers =
            [
                Answer(questions[0], correct: true, minutesIn: 4),
                Answer(questions[1], correct: true, minutesIn: 9),
                Answer(questions[2], correct: false, minutesIn: 15),
            ],
        };
        db.ExamAttempts.Add(attempt);
        await db.SaveChangesAsync();
        await finalizer.FinalizeAsync(attempt, AttemptStatus.AutoSubmitted, CancellationToken.None);
    }
}
