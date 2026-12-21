using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TOEIC.Toeic
{
    [Table("Users", Schema = "dbo")]
    public class ToeicUser
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int UserId { get; set; }

        [Required, MaxLength(50)]
        public string Username { get; set; } = string.Empty;

        [Required, MaxLength(255)]
        public string PasswordHash { get; set; } = string.Empty;

        [Required, MaxLength(100)]
        public string FullName { get; set; } = string.Empty;

        [Required, MaxLength(20)]
        public string Role { get; set; } = "Student";

        [MaxLength(20)]
        public string? StudentCode { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    [Table("Exams", Schema = "dbo")]
    public class ToeicExam
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int ExamId { get; set; }

        [Required, MaxLength(200)]
        public string Title { get; set; } = string.Empty;

        public string? Description { get; set; }

        public int DurationMinutes { get; set; } = 75;

        public int TotalQuestions { get; set; } = 100;

        [Required, MaxLength(20)]
        public string Status { get; set; } = "Draft";

        public bool AllowShuffleQuestions { get; set; }

        public bool AllowShuffleAnswers { get; set; }

        [MaxLength(255)]
        public string? SourceFileName { get; set; }

        public int CreatedBy { get; set; }

        public DateTime? PublishedAt { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        public ICollection<ToeicPassage> Passages { get; set; } = new List<ToeicPassage>();
        public ICollection<ToeicQuestion> Questions { get; set; } = new List<ToeicQuestion>();
        public ICollection<ToeicExamAttempt> Attempts { get; set; } = new List<ToeicExamAttempt>();
    }

    [Table("Passages", Schema = "dbo")]
    public class ToeicPassage
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int PassageId { get; set; }

        public int ExamId { get; set; }

        public byte PartNumber { get; set; }

        [MaxLength(255)]
        public string? Title { get; set; }

        public string? ContentText { get; set; }

        [MaxLength(500)]
        public string? ImageUrl { get; set; }

        public int OrderIndex { get; set; } = 1;

        [MaxLength(100)]
        public string? TagCode { get; set; }

        [ForeignKey(nameof(ExamId))]
        public ToeicExam? Exam { get; set; }

        public ICollection<ToeicQuestion> Questions { get; set; } = new List<ToeicQuestion>();
    }

    [Table("Questions", Schema = "dbo")]
    public class ToeicQuestion
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int QuestionId { get; set; }

        public int ExamId { get; set; }

        public int? PassageId { get; set; }

        public byte PartNumber { get; set; }

        public int QuestionNumber { get; set; }

        [Required]
        public string Content { get; set; } = string.Empty;

        public string? Hint { get; set; }

        public bool AllowShuffleQuestion { get; set; }

        public bool AllowShuffleAnswers { get; set; }

        [MaxLength(100)]
        public string? TagCode { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        [ForeignKey(nameof(ExamId))]
        public ToeicExam? Exam { get; set; }

        [ForeignKey(nameof(PassageId))]
        public ToeicPassage? Passage { get; set; }

        public ICollection<ToeicAnswer> Answers { get; set; } = new List<ToeicAnswer>();
    }

    [Table("Answers", Schema = "dbo")]
    public class ToeicAnswer
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int AnswerId { get; set; }

        public int QuestionId { get; set; }

        [Required, MaxLength(1)]
        public string OptionLabel { get; set; } = "A";

        [Required]
        public string Content { get; set; } = string.Empty;

        public bool IsCorrect { get; set; }

        [ForeignKey(nameof(QuestionId))]
        public ToeicQuestion? Question { get; set; }
    }

    [Table("ExamAttempts", Schema = "dbo")]
    public class ToeicExamAttempt
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int AttemptId { get; set; }

        public int ExamId { get; set; }

        public int StudentId { get; set; }

        public DateTime StartedAt { get; set; } = DateTime.UtcNow;

        public DateTime DeadlineAt { get; set; }

        public DateTime? SubmittedAt { get; set; }

        [Required, MaxLength(20)]
        public string Status { get; set; } = "InProgress";

        public int TotalCorrect { get; set; }

        public int TotalWrong { get; set; }

        public int TotalSkipped { get; set; }

        public int Score { get; set; }

        [ForeignKey(nameof(ExamId))]
        public ToeicExam? Exam { get; set; }

        public ICollection<ToeicAttemptAnswer> AttemptAnswers { get; set; } = new List<ToeicAttemptAnswer>();
    }

    [Table("AttemptAnswers", Schema = "dbo")]
    public class ToeicAttemptAnswer
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int AttemptAnswerId { get; set; }

        public int AttemptId { get; set; }

        public int QuestionId { get; set; }

        public int? SelectedAnswerId { get; set; }

        public bool? IsCorrect { get; set; }

        public bool IsMarked { get; set; }

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        [ForeignKey(nameof(AttemptId))]
        public ToeicExamAttempt? Attempt { get; set; }

        [ForeignKey(nameof(QuestionId))]
        public ToeicQuestion? Question { get; set; }

        [ForeignKey(nameof(SelectedAnswerId))]
        public ToeicAnswer? SelectedAnswer { get; set; }
    }

    [Table("ImportLogs", Schema = "dbo")]
    public class ToeicImportLog
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int LogId { get; set; }

        [Required, MaxLength(255)]
        public string FileName { get; set; } = string.Empty;

        public int UploadedBy { get; set; }

        [Required, MaxLength(30)]
        public string Status { get; set; } = "Success";

        public string? ErrorMessage { get; set; }

        public int? ExamId { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    // Keyless SQL Views
    public class ExamStatisticView
    {
        public int ExamId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public int DurationMinutes { get; set; }
        public int TotalQuestions { get; set; }
        public int TotalAttempts { get; set; }
        public double AverageScore { get; set; }
    }

    public class TopWrongQuestionView
    {
        public int QuestionId { get; set; }
        public int ExamId { get; set; }
        public string ExamTitle { get; set; } = string.Empty;
        public byte PartNumber { get; set; }
        public int QuestionNumber { get; set; }
        public string Content { get; set; } = string.Empty;
        public int WrongCount { get; set; }
        public int TotalAnswered { get; set; }
        public decimal WrongRatePercent { get; set; }
    }
}
