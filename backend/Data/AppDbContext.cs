using Invigilo.Api.Models;

using Microsoft.EntityFrameworkCore;

namespace Invigilo.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    private const string CaseInsensitive = "case_insensitive";

    public DbSet<User> Users => Set<User>();
    public DbSet<StudentGroup> StudentGroups => Set<StudentGroup>();
    public DbSet<StudentGroupMember> StudentGroupMembers => Set<StudentGroupMember>();
    public DbSet<Subject> Subjects => Set<Subject>();
    public DbSet<Question> Questions => Set<Question>();
    public DbSet<QuestionOption> QuestionOptions => Set<QuestionOption>();
    public DbSet<Examination> Examinations => Set<Examination>();
    public DbSet<ExamQuestion> ExamQuestions => Set<ExamQuestion>();
    public DbSet<ExamAssignment> ExamAssignments => Set<ExamAssignment>();
    public DbSet<ExamAttempt> ExamAttempts => Set<ExamAttempt>();
    public DbSet<StudentAnswer> StudentAnswers => Set<StudentAnswer>();
    public DbSet<ExamResult> ExamResults => Set<ExamResult>();
    public DbSet<ExamActivityLog> ExamActivityLogs => Set<ExamActivityLog>();
    public DbSet<CameraClip> CameraClips => Set<CameraClip>();
    public DbSet<IdentityPhoto> IdentityPhotos => Set<IdentityPhoto>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Store enums as readable text ("Student", "TabHidden") instead of numbers.
        configurationBuilder.Properties<Enum>().HaveConversion<string>().HaveMaxLength(30);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>().HasIndex(u => u.Email).IsUnique();

        // Text in this collation is equal in any letter case, in queries and in unique indexes.
        modelBuilder.HasCollation(CaseInsensitive, locale: "und-u-ks-level2", provider: "icu", deterministic: false);

        modelBuilder.Entity<StudentGroup>(entity =>
        {
            entity.Property(g => g.Name).UseCollation(CaseInsensitive);
            entity.HasIndex(g => g.Name).IsUnique();
            entity
                .HasMany(g => g.Members)
                .WithOne()
                .HasForeignKey(m => m.StudentGroupId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<StudentGroupMember>(entity =>
        {
            entity.HasKey(m => new { m.StudentGroupId, m.StudentId });
            entity.HasOne(m => m.Student).WithMany().OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Subject>().HasIndex(s => s.Name).IsUnique();

        modelBuilder.Entity<Question>(entity =>
        {
            entity.HasOne(q => q.Subject).WithMany().OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(q => q.CreatedBy).WithMany().OnDelete(DeleteBehavior.Restrict);
            entity
                .HasMany(q => q.Options)
                .WithOne()
                .HasForeignKey(o => o.QuestionId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.ToTable(t => t.HasCheckConstraint("CK_Question_Marks", "\"Marks\" > 0"));
        });

        modelBuilder.Entity<Examination>(entity =>
        {
            entity.HasOne(e => e.Subject).WithMany().OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.CreatedBy).WithMany().OnDelete(DeleteBehavior.Restrict);
            entity.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Examination_EndAfterStart", "\"EndAtUtc\" > \"StartAtUtc\"");
                t.HasCheckConstraint(
                    "CK_Examination_Duration",
                    "\"DurationMinutes\" IS NULL OR \"DurationMinutes\" > 0"
                );
            });
        });

        modelBuilder.Entity<ExamQuestion>(entity =>
        {
            entity.HasKey(eq => new { eq.ExaminationId, eq.QuestionId });
            entity
                .HasOne(eq => eq.Examination)
                .WithMany(e => e.Questions)
                .OnDelete(DeleteBehavior.Cascade);
            // A question that is part of an exam cannot be deleted from the bank.
            entity.HasOne(eq => eq.Question).WithMany().OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ExamAssignment>(entity =>
        {
            entity.HasKey(ea => new { ea.ExaminationId, ea.StudentId });
            entity
                .HasOne(ea => ea.Examination)
                .WithMany(e => e.Assignments)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(ea => ea.Student).WithMany().OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ExamAttempt>(entity =>
        {
            // One attempt per student per exam: the database itself blocks duplicates.
            entity.HasIndex(a => new { a.ExaminationId, a.StudentId }).IsUnique();
            // The auto-finalizer looks up in-progress attempts whose deadline has passed.
            entity.HasIndex(a => new { a.Status, a.DeadlineUtc });
            entity.HasOne(a => a.Examination).WithMany().OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(a => a.Student).WithMany().OnDelete(DeleteBehavior.Restrict);
            entity
                .HasMany(a => a.Answers)
                .WithOne()
                .HasForeignKey(sa => sa.AttemptId)
                .OnDelete(DeleteBehavior.Cascade);
            // One result per attempt (unique FK): results can never be generated twice.
            entity
                .HasOne(a => a.Result)
                .WithOne(r => r.Attempt)
                .HasForeignKey<ExamResult>(r => r.AttemptId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<StudentAnswer>(entity =>
        {
            entity.HasIndex(sa => new { sa.AttemptId, sa.QuestionId }).IsUnique();
            entity
                .HasOne<Question>()
                .WithMany()
                .HasForeignKey(sa => sa.QuestionId)
                .OnDelete(DeleteBehavior.Restrict);
            entity
                .HasOne<QuestionOption>()
                .WithMany()
                .HasForeignKey(sa => sa.SelectedOptionId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ExamResult>().Property(r => r.Percentage).HasPrecision(5, 2);

        modelBuilder.Entity<ExamActivityLog>(entity =>
        {
            entity
                .HasOne(l => l.Attempt)
                .WithMany()
                .HasForeignKey(l => l.AttemptId)
                .OnDelete(DeleteBehavior.Cascade);
            entity
                .HasOne(l => l.Examiner)
                .WithMany()
                .HasForeignKey(l => l.ExaminerId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(l => new { l.AttemptId, l.RecordedAtUtc });
        });

        modelBuilder.Entity<CameraClip>(entity =>
        {
            entity
                .HasOne(c => c.Attempt)
                .WithMany()
                .HasForeignKey(c => c.AttemptId)
                .OnDelete(DeleteBehavior.Cascade);
            // Clips are listed per attempt in recording order.
            entity.HasIndex(c => new { c.AttemptId, c.RecordedFromUtc });
        });

        modelBuilder.Entity<IdentityPhoto>(entity =>
        {
            entity
                .HasOne(p => p.Attempt)
                .WithMany()
                .HasForeignKey(p => p.AttemptId)
                .OnDelete(DeleteBehavior.Cascade);
            // One photo per pose per attempt: the database itself blocks a second set.
            entity.HasIndex(p => new { p.AttemptId, p.Pose }).IsUnique();
        });
    }
}
