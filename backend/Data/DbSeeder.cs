using ExamSphere.Api.Models;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Data;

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

        var examiner = NewUser("Priya Sharma", "examiner@examsphere.test", UserRole.Examiner, "Examiner@123");
        User[] students =
        [
            NewUser("Rahul Verma", "student1@examsphere.test", UserRole.Student, "Student@123"),
            NewUser("Ananya Gupta", "student2@examsphere.test", UserRole.Student, "Student@123"),
        ];
        db.Users.Add(NewUser("System Admin", "admin@examsphere.test", UserRole.Admin, "Admin@123"));
        db.Users.Add(examiner);
        db.Users.AddRange(students);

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
        db.Questions.AddRange(csQuestions);
        db.Questions.AddRange(mathQuestions);

        // Active now, so the student flow can be demonstrated straight away.
        db.Examinations.Add(NewExam("C# and Web Basics Quiz", computerScience, csQuestions, now.AddMinutes(-5), now.AddDays(7), 30));
        // Starts tomorrow, to show that students cannot start before the scheduled time.
        db.Examinations.Add(NewExam("Mathematics Unit Test", mathematics, mathQuestions, now.AddDays(1), now.AddDays(1).AddHours(2), 20));

        await db.SaveChangesAsync();

        Examination NewExam(string title, Subject subject, Question[] questions, DateTime start, DateTime end, int minutes)
        {
            var total = questions.Sum(q => q.Marks);
            return new Examination
            {
                Title = title,
                Description = "Read each question carefully. Answers are saved automatically.",
                Subject = subject,
                CreatedBy = examiner,
                TotalMarks = total,
                PassingMarks = (int)Math.Ceiling(total * 0.4),
                StartAtUtc = start,
                EndAtUtc = end,
                DurationMinutes = minutes,
                RequireCamera = true,
                IsPublished = true,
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
}
