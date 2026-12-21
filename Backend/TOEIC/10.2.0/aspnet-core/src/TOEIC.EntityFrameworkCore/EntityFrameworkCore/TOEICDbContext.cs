using Abp.Zero.EntityFrameworkCore;
using TOEIC.Authorization.Roles;
using TOEIC.Authorization.Users;
using TOEIC.MultiTenancy;
using TOEIC.Toeic;
using Microsoft.EntityFrameworkCore;

namespace TOEIC.EntityFrameworkCore;

public class TOEICDbContext : AbpZeroDbContext<Tenant, Role, User, TOEICDbContext>
{
    /* Define a DbSet for each entity of the application */
    public DbSet<ToeicUser> ToeicUsers { get; set; }
    public DbSet<ToeicExam> ToeicExams { get; set; }
    public DbSet<ToeicPassage> ToeicPassages { get; set; }
    public DbSet<ToeicQuestion> ToeicQuestions { get; set; }
    public DbSet<ToeicAnswer> ToeicAnswers { get; set; }
    public DbSet<ToeicExamAttempt> ToeicExamAttempts { get; set; }
    public DbSet<ToeicAttemptAnswer> ToeicAttemptAnswers { get; set; }
    public DbSet<ToeicImportLog> ToeicImportLogs { get; set; }

    public DbSet<ExamStatisticView> ExamStatistics { get; set; }
    public DbSet<TopWrongQuestionView> TopWrongQuestions { get; set; }

    public TOEICDbContext(DbContextOptions<TOEICDbContext> options)
        : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<ToeicUser>().ToTable("Users", "dbo");
        modelBuilder.Entity<ToeicExam>().ToTable("Exams", "dbo");
        modelBuilder.Entity<ToeicPassage>().ToTable("Passages", "dbo");
        modelBuilder.Entity<ToeicQuestion>(e =>
        {
            e.ToTable("Questions", "dbo");
            e.HasIndex(q => new { q.ExamId, q.QuestionNumber }).IsUnique();
        });
        modelBuilder.Entity<ToeicAnswer>(e =>
        {
            e.ToTable("Answers", "dbo");
            e.HasIndex(a => new { a.QuestionId, a.OptionLabel }).IsUnique();
        });
        modelBuilder.Entity<ToeicExamAttempt>().ToTable("ExamAttempts", "dbo");
        modelBuilder.Entity<ToeicAttemptAnswer>(e =>
        {
            e.ToTable("AttemptAnswers", "dbo");
            e.HasIndex(aa => new { aa.AttemptId, aa.QuestionId }).IsUnique();
        });
        modelBuilder.Entity<ToeicImportLog>().ToTable("ImportLogs", "dbo");

        modelBuilder.Entity<ExamStatisticView>(e =>
        {
            e.HasNoKey();
            e.ToView("vw_ExamStatistics", "dbo");
        });

        modelBuilder.Entity<TopWrongQuestionView>(e =>
        {
            e.HasNoKey();
            e.ToView("vw_Top10MostWrongQuestions", "dbo");
            e.Property(x => x.WrongRatePercent).HasPrecision(5, 2);
        });
    }
}
