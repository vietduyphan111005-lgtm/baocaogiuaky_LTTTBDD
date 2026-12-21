using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Abp.Domain.Uow;
using Abp.EntityFrameworkCore;
using Abp.Web.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TOEIC.EntityFrameworkCore;
using TOEIC.Toeic;
using TOEIC.Toeic.Dto;

namespace TOEIC.Controllers
{
    [Route("api")]
    [ApiController]
    [IgnoreAntiforgeryToken]
    [DontWrapResult]
    public class ToeicExamController : TOEICControllerBase
    {
        private readonly IDbContextProvider<TOEICDbContext> _dbContextProvider;
        private TOEICDbContext _db { get { return _dbContextProvider.GetDbContext(); } }

        public ToeicExamController(IDbContextProvider<TOEICDbContext> dbContextProvider)
        {
            _dbContextProvider = dbContextProvider;
        }

        // 4. Danh sách đề thi (Sinh viên: ?status=published | Giảng viên: tất cả)
        [HttpGet("exams")]
        public async Task<ActionResult<List<ExamDto>>> ListExams([FromQuery] string status = null)
        {
            var query = _db.ToeicExams.AsNoTracking().AsQueryable();

            if (!string.IsNullOrWhiteSpace(status))
            {
                var normalized = NormalizeStatusForDb(status);
                query = query.Where(e => e.Status == normalized);
            }

            var exams = await query
                .OrderByDescending(e => e.ExamId)
                .Select(e => new ExamDto
                {
                    Id = e.ExamId.ToString(),
                    Name = e.Title,
                    Code = "TOEIC-" + e.ExamId,
                    Status = e.Status.ToLowerInvariant(),
                    Active = e.Status == "Published",
                    Attempts = e.Attempts.Count(a => a.Status == "Submitted" || a.Status == "AutoSubmitted"),
                    DurationMinutes = e.DurationMinutes,
                    TotalQuestions = e.TotalQuestions,
                    AllowShuffleQuestions = e.AllowShuffleQuestions,
                    AllowShuffleAnswers = e.AllowShuffleAnswers
                })
                .ToListAsync();

            return Ok(exams);
        }

        // 2. Xem trước đề thi (Level 1: Part 5 độc lập | Level 2: Part 6 & 7 + Passage)
        [HttpGet("exams/{examId:int}/content")]
        public async Task<ActionResult<ExamContentDto>> GetExamContent(int examId)
        {
            var examExists = await _db.ToeicExams.AnyAsync(e => e.ExamId == examId);
            if (!examExists) return NotFound("Không tìm thấy đề thi.");

            var passages = await _db.ToeicPassages
                .AsNoTracking()
                .Where(p => p.ExamId == examId)
                .OrderBy(p => p.OrderIndex)
                .ToListAsync();

            var questions = await _db.ToeicQuestions
                .AsNoTracking()
                .Include(q => q.Answers)
                .Where(q => q.ExamId == examId)
                .OrderBy(q => q.QuestionNumber)
                .ToListAsync();

            var dto = new ExamContentDto
            {
                Passages = passages.Select(p =>
                {
                    var pQuestions = questions.Where(q => q.PassageId == p.PassageId).Select(q => q.QuestionNumber).ToList();
                    var range = pQuestions.Count > 0 ? pQuestions.Min() + "-" + pQuestions.Max() : "";
                    return new PassageDto
                    {
                        Id = p.PassageId,
                        PartNumber = p.PartNumber,
                        Title = p.Title ?? string.Empty,
                        Range = range,
                        Eyebrow = "Part " + p.PartNumber,
                        Body = p.ContentText ?? string.Empty,
                        ImageUrl = p.ImageUrl
                    };
                }).ToList(),
                Questions = questions.Select(MapQuestionDto).ToList()
            };

            return Ok(dto);
        }

        // 2. Chỉnh sửa câu hỏi / đáp án / gợi ý / cờ shuffle
        [HttpPut("exams/{examId:int}/questions/{questionNo:int}")]
        public async Task<IActionResult> UpdateQuestion(int examId, int questionNo, [FromBody] QuestionDto input)
        {
            var question = await _db.ToeicQuestions
                .Include(q => q.Answers)
                .FirstOrDefaultAsync(q => q.ExamId == examId && q.QuestionNumber == questionNo);

            if (question == null) return NotFound("Không tìm thấy câu hỏi.");

            question.Content = input.Prompt ?? question.Content;
            question.Hint = input.Hint;
            question.AllowShuffleQuestion = input.AllowShuffleQuestion;
            question.AllowShuffleAnswers = input.AllowShuffleAnswers;

            if (input.Choices != null && input.Choices.Count > 0)
            {
                foreach (var choice in input.Choices)
                {
                    var label = (choice.Key ?? string.Empty).Trim().ToUpperInvariant();
                    var ans = question.Answers.FirstOrDefault(a => a.OptionLabel == label);
                    if (ans != null)
                    {
                        ans.Content = choice.Text ?? string.Empty;
                        ans.IsCorrect = string.Equals(label, input.Answer, StringComparison.OrdinalIgnoreCase);
                    }
                    else
                    {
                        question.Answers.Add(new ToeicAnswer
                        {
                            OptionLabel = label,
                            Content = choice.Text ?? string.Empty,
                            IsCorrect = string.Equals(label, input.Answer, StringComparison.OrdinalIgnoreCase)
                        });
                    }
                }
            }

            await _db.SaveChangesAsync();
            return NoContent();
        }

        // 3. Bật / tắt trạng thái đề thi
        [HttpPatch("exams/{examId:int}/availability")]
        public async Task<IActionResult> SetExamActive(int examId, [FromBody] SetExamActiveInput input)
        {
            var exam = await _db.ToeicExams.FirstOrDefaultAsync(e => e.ExamId == examId);
            if (exam == null) return NotFound("Không tìm thấy đề thi.");

            exam.Status = input.Active ? "Published" : "Closed";
            exam.UpdatedAt = DateTime.UtcNow;
            if (input.Active && !exam.PublishedAt.HasValue)
            {
                exam.PublishedAt = DateTime.UtcNow;
            }

            await _db.SaveChangesAsync();
            return NoContent();
        }

        // 1. Giảng viên — Import .docx (parse tag 2380600375_, validate nghiêm ngặt, rollback + ghi ImportLogs khi lỗi)
        [HttpPost("exams/import")]
        [RequestSizeLimit(20 * 1024 * 1024)]
        public async Task<ActionResult<ImportResultDto>> ImportDocx(IFormFile file)
        {
            if (file == null || file.Length == 0)
            {
                return BadRequest(new ImportResultDto
                {
                    Ok = false,
                    Errors = new List<ImportIssueDto>
                    {
                        new ImportIssueDto { Badge = "EMPTY_FILE", Title = "Chưa chọn file", Detail = "Vui lòng chọn file .docx hợp lệ." }
                    }
                });
            }

            var lecturerId = await GetDefaultUserIdAsync("Lecturer");
            DocxParseResult parsed;
            using (var stream = file.OpenReadStream())
            {
                parsed = ToeicDocxParser.Parse(stream, file.FileName);
            }

            if (!parsed.IsValid)
            {
                var errorSummary = string.Join(" | ", parsed.Errors.Select(e => e.Badge + ": " + e.Title + " (" + e.Detail + ")"));
                _db.ToeicImportLogs.Add(new ToeicImportLog
                {
                    FileName = file.FileName,
                    UploadedBy = lecturerId,
                    Status = "Failed_Rollback",
                    ErrorMessage = errorSummary,
                    ExamId = null,
                    CreatedAt = DateTime.UtcNow
                });
                await _db.SaveChangesAsync();

                return Ok(new ImportResultDto
                {
                    Ok = false,
                    Errors = parsed.Errors
                });
            }

            var ownTx = _db.Database.CurrentTransaction == null
                ? await _db.Database.BeginTransactionAsync()
                : null;
            using (ownTx)
            {
                try
                {
                    var exam = new ToeicExam
                    {
                        Title = parsed.Title,
                        DurationMinutes = parsed.DurationMinutes > 0 ? parsed.DurationMinutes : 75,
                        TotalQuestions = parsed.Questions.Count,
                        Status = "Draft",
                        AllowShuffleQuestions = parsed.AllowShuffleQuestions,
                        AllowShuffleAnswers = parsed.AllowShuffleAnswers,
                        SourceFileName = file.FileName,
                        CreatedBy = lecturerId,
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow
                    };
                    _db.ToeicExams.Add(exam);
                    await _db.SaveChangesAsync();

                    var passageMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                    foreach (var p in parsed.Passages)
                    {
                        var entity = new ToeicPassage
                        {
                            ExamId = exam.ExamId,
                            PartNumber = p.PartNumber,
                            Title = p.Title,
                            ContentText = p.ContentText,
                            ImageUrl = p.ImageUrl,
                            OrderIndex = p.OrderIndex,
                            TagCode = p.TagCode
                        };
                        _db.ToeicPassages.Add(entity);
                        await _db.SaveChangesAsync();
                        passageMap[p.TagCode] = entity.PassageId;
                    }

                    foreach (var q in parsed.Questions.OrderBy(x => x.QuestionNumber))
                    {
                        int? passageId = null;
                        if (!string.IsNullOrEmpty(q.PassageTagCode) && passageMap.ContainsKey(q.PassageTagCode))
                        {
                            passageId = passageMap[q.PassageTagCode];
                        }

                        var qEntity = new ToeicQuestion
                        {
                            ExamId = exam.ExamId,
                            PassageId = passageId,
                            PartNumber = q.PartNumber,
                            QuestionNumber = q.QuestionNumber,
                            Content = q.Content,
                            Hint = q.Hint,
                            AllowShuffleQuestion = q.AllowShuffleQuestion,
                            AllowShuffleAnswers = q.AllowShuffleAnswers,
                            TagCode = q.TagCode,
                            CreatedAt = DateTime.UtcNow
                        };
                        _db.ToeicQuestions.Add(qEntity);
                        await _db.SaveChangesAsync();

                        foreach (var c in q.Choices)
                        {
                            _db.ToeicAnswers.Add(new ToeicAnswer
                            {
                                QuestionId = qEntity.QuestionId,
                                OptionLabel = c.Label,
                                Content = c.Text,
                                IsCorrect = c.IsCorrect
                            });
                        }
                    }

                    _db.ToeicImportLogs.Add(new ToeicImportLog
                    {
                        FileName = file.FileName,
                        UploadedBy = lecturerId,
                        Status = "Success",
                        ExamId = exam.ExamId,
                        CreatedAt = DateTime.UtcNow
                    });

                    await _db.SaveChangesAsync();
                    if (ownTx != null) await ownTx.CommitAsync();

                    return Ok(new ImportResultDto
                    {
                        Ok = true,
                        Exam = new ExamDto
                        {
                            Id = exam.ExamId.ToString(),
                            Name = exam.Title,
                            Code = "TOEIC-" + exam.ExamId,
                            Status = exam.Status.ToLowerInvariant(),
                            Active = false,
                            Attempts = 0,
                            DurationMinutes = exam.DurationMinutes,
                            TotalQuestions = exam.TotalQuestions,
                            AllowShuffleQuestions = exam.AllowShuffleQuestions,
                            AllowShuffleAnswers = exam.AllowShuffleAnswers
                        }
                    });
                }
                catch (Exception ex)
                {
                    if (ownTx != null) await ownTx.RollbackAsync();

                    _db.ToeicImportLogs.Add(new ToeicImportLog
                    {
                        FileName = file.FileName,
                        UploadedBy = lecturerId,
                        Status = "Failed_Rollback",
                        ErrorMessage = "DB_ROLLBACK: " + ex.Message,
                        ExamId = null,
                        CreatedAt = DateTime.UtcNow
                    });
                    await _db.SaveChangesAsync();

                    return Ok(new ImportResultDto
                    {
                        Ok = false,
                        Errors = new List<ImportIssueDto>
                        {
                            new ImportIssueDto { Badge = "DB_ROLLBACK", Title = "Lỗi lưu CSDL (đã rollback)", Detail = ex.Message }
                        }
                    });
                }
            }
        }

        // 3. Xuất bản ca thi — gọi stored procedure dbo.sp_PublishExam
        [HttpPost("exams/{examId:int}/sessions")]
        public async Task<IActionResult> PublishExam(int examId, [FromBody] SessionInputDto session)
        {
            var exam = await _db.ToeicExams.FirstOrDefaultAsync(e => e.ExamId == examId);
            if (exam == null) return NotFound("Không tìm thấy đề thi.");

            if (session != null && session.DurationMinutes > 0)
            {
                exam.DurationMinutes = session.DurationMinutes;
                await _db.SaveChangesAsync();
            }

            await _db.Database.ExecuteSqlRawAsync(
                "EXEC dbo.sp_PublishExam @ExamId",
                new SqlParameter("@ExamId", examId));

            return NoContent();
        }

        // 3. Danh sách ca thi (từ các đề đã Published)
        [HttpGet("sessions")]
        public async Task<ActionResult<List<ExamSessionDto>>> ListSessions()
        {
            var sessions = await _db.ToeicExams
                .AsNoTracking()
                .Where(e => e.Status == "Published" || e.Status == "Closed")
                .OrderByDescending(e => e.PublishedAt ?? e.UpdatedAt)
                .Select(e => new ExamSessionDto
                {
                    Id = "SES-" + e.ExamId,
                    ExamId = e.ExamId.ToString(),
                    Name = e.Title,
                    StartAt = (e.PublishedAt ?? e.CreatedAt).ToString("O"),
                    EndAt = (e.PublishedAt ?? e.CreatedAt).AddDays(7).ToString("O"),
                    DurationMinutes = e.DurationMinutes,
                    Status = e.Status == "Published" ? "open" : "closed",
                    Attempts = e.Attempts.Count(a => a.Status == "Submitted" || a.Status == "AutoSubmitted")
                })
                .ToListAsync();

            return Ok(sessions);
        }

        // 3. Thống kê đề thi — đọc vw_ExamStatistics & vw_Top10MostWrongQuestions
        [HttpGet("exams/{examId:int}/analytics")]
        public async Task<ActionResult<ExamAnalyticsDto>> GetAnalytics(int examId)
        {
            var submittedAttempts = await _db.ToeicExamAttempts
                .AsNoTracking()
                .Where(a => a.ExamId == examId &&
                    (a.Status == "Submitted" || a.Status == "AutoSubmitted"))
                .Select(a => new { a.TotalCorrect, a.Status })
                .ToListAsync();

            var answeredRows = await _db.ToeicAttemptAnswers
                .AsNoTracking()
                .Where(aa => aa.Attempt != null && aa.Attempt.ExamId == examId &&
                    (aa.Attempt.Status == "Submitted" || aa.Attempt.Status == "AutoSubmitted") &&
                    aa.SelectedAnswerId.HasValue && aa.IsCorrect.HasValue)
                .Select(aa => new
                {
                    aa.QuestionId,
                    QuestionNo = aa.Question.QuestionNumber,
                    PartNumber = aa.Question.PartNumber,
                    Content = aa.Question.Content,
                    aa.IsCorrect
                })
                .ToListAsync();

            var topWrong = answeredRows
                .GroupBy(row => new { row.QuestionId, row.QuestionNo, row.PartNumber, row.Content })
                .Select(group =>
                {
                    var totalAnswered = group.Count();
                    var wrongCount = group.Count(row => row.IsCorrect == false);
                    return new TopMissDto
                    {
                        QuestionNo = group.Key.QuestionNo,
                        PartNumber = group.Key.PartNumber,
                        WrongCount = wrongCount,
                        WrongRate = totalAnswered == 0 ? 0 : (decimal)wrongCount * 100 / totalAnswered,
                        Content = group.Key.Content
                    };
                })
                .Where(item => item.WrongCount > 0)
                .OrderByDescending(item => item.WrongCount)
                .ThenByDescending(item => item.WrongRate)
                .ToList();

            return Ok(new ExamAnalyticsDto
            {
                Attempts = submittedAttempts.Count,
                AverageCorrect = submittedAttempts.Count == 0 ? 0 : submittedAttempts.Average(a => a.TotalCorrect),
                ManualSubmissions = submittedAttempts.Count(a => a.Status == "Submitted"),
                TopMisses = topWrong
            });
        }

        // 5. Sinh viên bắt đầu làm bài (DeadlineAt = StartedAt + DurationMinutes, áp dụng hoán vị)
        [HttpPost("exams/{examId:int}/attempts")]
        public async Task<ActionResult<StartAttemptResultDto>> StartAttempt(int examId)
        {
            var exam = await _db.ToeicExams.FirstOrDefaultAsync(e => e.ExamId == examId && e.Status == "Published");
            if (exam == null) return NotFound("Đề thi chưa được xuất bản hoặc không tồn tại.");

            var studentId = await GetDefaultUserIdAsync("Student");
            var startedAt = DateTime.UtcNow;
            var duration = exam.DurationMinutes > 0 ? exam.DurationMinutes : 75;
            var deadlineAt = startedAt.AddMinutes(duration);

            var attempt = new ToeicExamAttempt
            {
                ExamId = exam.ExamId,
                StudentId = studentId,
                StartedAt = startedAt,
                DeadlineAt = deadlineAt,
                Status = "InProgress"
            };
            _db.ToeicExamAttempts.Add(attempt);
            await _db.SaveChangesAsync();

            var questions = await _db.ToeicQuestions
                .AsNoTracking()
                .Include(q => q.Answers)
                .Where(q => q.ExamId == examId)
                .OrderBy(q => q.QuestionNumber)
                .ToListAsync();

            var rng = new Random();
            var questionDtos = questions.Select(MapQuestionDto).ToList();

            if (exam.AllowShuffleQuestions)
            {
                // Shuffle Part 5 independent questions only, keep Part 6/7 grouped by passage
                var part5 = questionDtos.Where(q => q.PartNumber == 5 && q.AllowShuffleQuestion).OrderBy(_ => rng.Next()).ToList();
                var others = questionDtos.Where(q => !(q.PartNumber == 5 && q.AllowShuffleQuestion)).ToList();
                part5.AddRange(others);
                questionDtos = part5;
            }

            if (exam.AllowShuffleAnswers)
            {
                foreach (var q in questionDtos)
                {
                    if (q.AllowShuffleAnswers)
                    {
                        q.Choices = q.Choices.OrderBy(_ => rng.Next()).ToList();
                    }
                }
            }

            return Ok(new StartAttemptResultDto
            {
                AttemptId = attempt.AttemptId.ToString(),
                StartedAt = startedAt.ToString("O"),
                DeadlineAt = deadlineAt.ToString("O"),
                DurationMinutes = duration,
                AllowShuffleQuestions = exam.AllowShuffleQuestions,
                AllowShuffleAnswers = exam.AllowShuffleAnswers,
                Questions = questionDtos
            });
        }

        // 5. Lưu tạm / đổi / hủy chọn đáp án (AttemptAnswers)
        [HttpPut("attempts/{attemptId:int}/answers/{questionNo:int}")]
        public async Task<IActionResult> SaveAnswer(int attemptId, int questionNo, [FromBody] SaveAnswerInputDto input)
        {
            var attempt = await _db.ToeicExamAttempts.FirstOrDefaultAsync(a => a.AttemptId == attemptId);
            if (attempt == null) return NotFound("Không tìm thấy lượt thi.");

            if (attempt.Status != "InProgress")
            {
                return BadRequest("Bài thi đã nộp, không thể thay đổi đáp án.");
            }

            if (DateTime.UtcNow > attempt.DeadlineAt)
            {
                return BadRequest("Đã hết giờ làm bài, hệ thống đã khóa chọn đáp án.");
            }

            var question = await _db.ToeicQuestions
                .Include(q => q.Answers)
                .FirstOrDefaultAsync(q => q.ExamId == attempt.ExamId && q.QuestionNumber == questionNo);

            if (question == null) return NotFound("Không tìm thấy câu hỏi.");

            int? selectedAnswerId = null;
            if (!string.IsNullOrWhiteSpace(input.AnswerKey))
            {
                var label = input.AnswerKey.Trim().ToUpperInvariant();
                var answer = question.Answers.FirstOrDefault(a => a.OptionLabel == label);
                if (answer != null) selectedAnswerId = answer.AnswerId;
            }

            var existing = await _db.ToeicAttemptAnswers
                .FirstOrDefaultAsync(aa => aa.AttemptId == attemptId && aa.QuestionId == question.QuestionId);

            if (existing == null)
            {
                _db.ToeicAttemptAnswers.Add(new ToeicAttemptAnswer
                {
                    AttemptId = attemptId,
                    QuestionId = question.QuestionId,
                    SelectedAnswerId = selectedAnswerId,
                    IsMarked = input.IsMarked,
                    UpdatedAt = DateTime.UtcNow
                });
            }
            else
            {
                existing.SelectedAnswerId = selectedAnswerId;
                existing.IsMarked = input.IsMarked;
                existing.UpdatedAt = DateTime.UtcNow;
            }

            await _db.SaveChangesAsync();
            return NoContent();
        }

        // 6. Nộp bài & hiển thị kết quả — gọi sp_SubmitAndGradeAttempt
        [HttpPost("attempts/{attemptId:int}/submit")]
        public async Task<ActionResult<ExamResultDto>> SubmitAttempt(int attemptId, [FromBody] SubmitAttemptInputDto input)
        {
            var attempt = await _db.ToeicExamAttempts.FirstOrDefaultAsync(a => a.AttemptId == attemptId);
            if (attempt == null) return NotFound("Không tìm thấy lượt thi.");

            // Persist the client snapshot before grading. The final answer PUT can
            // still be in flight when the student confirms submission.
            if (attempt.Status == "InProgress" && input != null && input.Answers != null && input.Answers.Count > 0)
            {
                var questionNumbers = input.Answers.Keys.ToList();
                var submittedQuestions = await _db.ToeicQuestions
                    .Include(q => q.Answers)
                    .Where(q => q.ExamId == attempt.ExamId && questionNumbers.Contains(q.QuestionNumber))
                    .ToListAsync();
                var questionIds = submittedQuestions.Select(q => q.QuestionId).ToList();
                var existingAnswers = await _db.ToeicAttemptAnswers
                    .Where(aa => aa.AttemptId == attemptId && questionIds.Contains(aa.QuestionId))
                    .ToListAsync();
                var existingByQuestion = existingAnswers.ToDictionary(aa => aa.QuestionId);

                foreach (var question in submittedQuestions)
                {
                    var answerKey = input.Answers.ContainsKey(question.QuestionNumber)
                        ? input.Answers[question.QuestionNumber]
                        : null;
                    ToeicAnswer selected = null;
                    if (!string.IsNullOrWhiteSpace(answerKey))
                    {
                        selected = question.Answers.FirstOrDefault(a =>
                            string.Equals(a.OptionLabel, answerKey.Trim(), StringComparison.OrdinalIgnoreCase));
                        if (selected == null)
                            return BadRequest("Đáp án gửi lên không hợp lệ ở câu " + question.QuestionNumber + ".");
                    }

                    ToeicAttemptAnswer saved;
                    if (!existingByQuestion.TryGetValue(question.QuestionId, out saved))
                    {
                        saved = new ToeicAttemptAnswer
                        {
                            AttemptId = attemptId,
                            QuestionId = question.QuestionId
                        };
                        _db.ToeicAttemptAnswers.Add(saved);
                    }
                    saved.SelectedAnswerId = selected != null ? (int?)selected.AnswerId : null;
                    saved.IsCorrect = null;
                    saved.UpdatedAt = DateTime.UtcNow;
                }

                await _db.SaveChangesAsync();
            }

            var isAuto = (input != null && input.AutoSubmitted) || DateTime.UtcNow > attempt.DeadlineAt;

            if (attempt.Status == "InProgress")
            {
                await _db.Database.ExecuteSqlRawAsync(
                    "EXEC dbo.sp_SubmitAndGradeAttempt @AttemptId, @IsAutoSubmit",
                    new SqlParameter("@AttemptId", attemptId),
                    new SqlParameter("@IsAutoSubmit", isAuto ? 1 : 0));

                await _db.Entry(attempt).ReloadAsync();
            }

            var questions = await _db.ToeicQuestions
                .AsNoTracking()
                .Include(q => q.Answers)
                .Where(q => q.ExamId == attempt.ExamId)
                .OrderBy(q => q.QuestionNumber)
                .ToListAsync();

            var attemptAnswers = await _db.ToeicAttemptAnswers
                .AsNoTracking()
                .Include(aa => aa.SelectedAnswer)
                .Where(aa => aa.AttemptId == attemptId)
                .ToListAsync();

            var answersDict = new Dictionary<int, string>();
            var hintsDict = new Dictionary<int, string>();
            var partSummaries = new List<PartSummaryDto>();

            foreach (var part in new[] { 5, 6, 7 })
            {
                var pQuestions = questions.Where(q => q.PartNumber == part).ToList();
                if (pQuestions.Count == 0) continue;

                int pCorrect = 0, pWrong = 0, pSkipped = 0;
                foreach (var q in pQuestions)
                {
                    if (!string.IsNullOrWhiteSpace(q.Hint)) hintsDict[q.QuestionNumber] = q.Hint;

                    var aa = attemptAnswers.FirstOrDefault(x => x.QuestionId == q.QuestionId);
                    if (aa == null || !aa.SelectedAnswerId.HasValue || aa.SelectedAnswer == null)
                    {
                        pSkipped++;
                    }
                    else
                    {
                        answersDict[q.QuestionNumber] = aa.SelectedAnswer.OptionLabel;
                        if (aa.IsCorrect == true) pCorrect++;
                        else pWrong++;
                    }
                }

                partSummaries.Add(new PartSummaryDto
                {
                    PartNumber = part,
                    Correct = pCorrect,
                    Wrong = pWrong,
                    Skipped = pSkipped,
                    Total = pQuestions.Count
                });
            }

            return Ok(new ExamResultDto
            {
                Correct = attempt.TotalCorrect,
                Wrong = attempt.TotalWrong,
                Skipped = attempt.TotalSkipped,
                Score = attempt.Score,
                Answers = answersDict,
                Hints = hintsDict,
                PartSummaries = partSummaries,
                SubmittedAt = (attempt.SubmittedAt ?? DateTime.UtcNow).ToString("O"),
                AutoSubmitted = attempt.Status == "AutoSubmitted"
            });
        }

        private async Task<int> GetDefaultUserIdAsync(string role)
        {
            var user = await _db.ToeicUsers.AsNoTracking().FirstOrDefaultAsync(u => u.Role == role);
            if (user != null) return user.UserId;

            var anyUser = await _db.ToeicUsers.AsNoTracking().FirstOrDefaultAsync();
            if (anyUser != null) return anyUser.UserId;

            return 1;
        }

        private static string NormalizeStatusForDb(string status)
        {
            var s = status.Trim().ToLowerInvariant();
            if (s == "published") return "Published";
            if (s == "closed") return "Closed";
            return "Draft";
        }

        private static QuestionDto MapQuestionDto(ToeicQuestion q)
        {
            var type = q.PartNumber == 5 ? "independent" : (q.PartNumber == 6 ? "blank" : "dependent");
            var correct = q.Answers.FirstOrDefault(a => a.IsCorrect);

            return new QuestionDto
            {
                No = q.QuestionNumber,
                Type = type,
                Prompt = q.Content,
                Hint = q.Hint ?? string.Empty,
                PassageId = q.PassageId,
                PartNumber = q.PartNumber,
                AllowShuffleQuestion = q.AllowShuffleQuestion,
                AllowShuffleAnswers = q.AllowShuffleAnswers,
                Answer = correct != null ? correct.OptionLabel : "A",
                Choices = q.Answers
                    .OrderBy(a => a.OptionLabel)
                    .Select(a => new ChoiceDto { Key = a.OptionLabel, Text = a.Content })
                    .ToList()
            };
        }
    }
}
