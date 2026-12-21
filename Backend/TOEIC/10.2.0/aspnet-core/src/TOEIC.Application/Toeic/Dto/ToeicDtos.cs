using System;
using System.Collections.Generic;

namespace TOEIC.Toeic.Dto
{
    public class ExamDto
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public string Status { get; set; } = "draft"; // published | draft | closed
        public bool Active { get; set; }
        public int Attempts { get; set; }
        public int DurationMinutes { get; set; } = 75;
        public int TotalQuestions { get; set; } = 100;
        public bool AllowShuffleQuestions { get; set; }
        public bool AllowShuffleAnswers { get; set; }
    }

    public class ChoiceDto
    {
        public string Key { get; set; } = "A";
        public string Text { get; set; } = string.Empty;
    }

    public class QuestionDto
    {
        public int No { get; set; }
        public string Type { get; set; } = "independent"; // independent | blank | dependent
        public string Prompt { get; set; } = string.Empty;
        public List<ChoiceDto> Choices { get; set; } = new();
        public string Answer { get; set; } = "A";
        public string Hint { get; set; } = string.Empty;
        public int? PassageId { get; set; }
        public byte PartNumber { get; set; } = 5;
        public bool AllowShuffleQuestion { get; set; }
        public bool AllowShuffleAnswers { get; set; }
    }

    public class PassageDto
    {
        public int Id { get; set; }
        public int PartNumber { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Range { get; set; } = string.Empty;
        public string Eyebrow { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;
        public string? ImageUrl { get; set; }
    }

    public class ExamContentDto
    {
        public List<PassageDto> Passages { get; set; } = new();
        public List<QuestionDto> Questions { get; set; } = new();
    }

    public class SetExamActiveInput
    {
        public bool Active { get; set; }
    }

    public class ImportIssueDto
    {
        public string Badge { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Detail { get; set; } = string.Empty;
    }

    public class ImportResultDto
    {
        public bool Ok { get; set; }
        public ExamDto? Exam { get; set; }
        public List<ImportIssueDto>? Errors { get; set; }
    }

    public class SessionInputDto
    {
        public string Name { get; set; } = string.Empty;
        public string StartAt { get; set; } = string.Empty;
        public string EndAt { get; set; } = string.Empty;
        public int DurationMinutes { get; set; } = 75;
    }

    public class ExamSessionDto
    {
        public string Id { get; set; } = string.Empty;
        public string ExamId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string StartAt { get; set; } = string.Empty;
        public string EndAt { get; set; } = string.Empty;
        public int DurationMinutes { get; set; }
        public string Status { get; set; } = "open"; // open | closed | scheduled
        public int Attempts { get; set; }
    }

    public class TopMissDto
    {
        public int QuestionNo { get; set; }
        public int PartNumber { get; set; }
        public int WrongCount { get; set; }
        public decimal WrongRate { get; set; }
        public string? Content { get; set; }
    }

    public class ExamAnalyticsDto
    {
        public int Attempts { get; set; }
        public double AverageCorrect { get; set; }
        public int ManualSubmissions { get; set; }
        public List<TopMissDto> TopMisses { get; set; } = new();
    }

    public class StartAttemptResultDto
    {
        public string AttemptId { get; set; } = string.Empty;
        public string StartedAt { get; set; } = string.Empty;
        public string DeadlineAt { get; set; } = string.Empty;
        public int DurationMinutes { get; set; }
        public bool AllowShuffleQuestions { get; set; }
        public bool AllowShuffleAnswers { get; set; }
        public List<QuestionDto> Questions { get; set; } = new();
    }

    public class SaveAnswerInputDto
    {
        public string? AnswerKey { get; set; }
        public bool IsMarked { get; set; }
    }

    public class SubmitAttemptInputDto
    {
        public bool AutoSubmitted { get; set; }
        // Snapshot from the student client closes the race between the last
        // autosave request and pressing Submit.
        public Dictionary<int, string?> Answers { get; set; } = new();
    }

    public class PartSummaryDto
    {
        public int PartNumber { get; set; }
        public int Correct { get; set; }
        public int Wrong { get; set; }
        public int Skipped { get; set; }
        public int Total { get; set; }
    }

    public class ExamResultDto
    {
        public int Correct { get; set; }
        public int Wrong { get; set; }
        public int Skipped { get; set; }
        public int Score { get; set; }
        public Dictionary<int, string> Answers { get; set; } = new();
        public Dictionary<int, string> Hints { get; set; } = new();
        public List<PartSummaryDto> PartSummaries { get; set; } = new();
        public string SubmittedAt { get; set; } = string.Empty;
        public bool AutoSubmitted { get; set; }
    }
}
