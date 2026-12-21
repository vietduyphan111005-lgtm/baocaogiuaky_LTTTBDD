using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using TOEIC.Toeic.Dto;

namespace TOEIC.Toeic
{
    public class ParsedChoice
    {
        public string Label { get; set; } = "A";
        public string Text { get; set; } = string.Empty;
        public bool IsCorrect { get; set; }
    }

    public class ParsedQuestion
    {
        public int QuestionNumber { get; set; }
        public byte PartNumber { get; set; } = 5;
        public string Content { get; set; } = string.Empty;
        public string Hint { get; set; } = string.Empty;
        public bool AllowShuffleQuestion { get; set; }
        public bool AllowShuffleAnswers { get; set; }
        public string TagCode { get; set; } = string.Empty;
        public string? PassageTagCode { get; set; }
        public List<ParsedChoice> Choices { get; set; } = new();
    }

    public class ParsedPassage
    {
        public string TagCode { get; set; } = string.Empty;
        public byte PartNumber { get; set; } = 6;
        public string Title { get; set; } = string.Empty;
        public string ContentText { get; set; } = string.Empty;
        public string? ImageUrl { get; set; }
        public int OrderIndex { get; set; } = 1;
    }

    public class DocxParseResult
    {
        public string Title { get; set; } = "Đề thi TOEIC Reading";
        public int DurationMinutes { get; set; } = 75;
        public bool AllowShuffleQuestions { get; set; }
        public bool AllowShuffleAnswers { get; set; }
        public List<ParsedPassage> Passages { get; set; } = new();
        public List<ParsedQuestion> Questions { get; set; } = new();
        public List<ImportIssueDto> Errors { get; set; } = new();
        public bool IsValid => Errors.Count == 0 && Questions.Count > 0;
    }

    /// <summary>
    /// Parses .docx files with paired tags prefixed by [2380600375_...]:
    ///   [2380600375_QUESTION_101]...content...[2380600375_QUESTION_101_END]
    ///   [2380600375_ANSWER_101_A]...text...[2380600375_ANSWER_101_A_END]
    ///   [2380600375_CORRECT_101]B[2380600375_CORRECT_101_END]
    ///   [2380600375_HINT_101]...hint...[2380600375_HINT_101_END]
    ///   [2380600375_SHUFFLE_ANSWER_101]...[2380600375_SHUFFLE_ANSWER_101_END]
    ///   [2380600375_SHUFFLE_QUESTION_101_130]
    /// </summary>
    public static class ToeicDocxParser
    {
        private const string TagPrefix = "2380600375_";

        public static DocxParseResult Parse(Stream docxStream, string fileName)
        {
            var result = new DocxParseResult
            {
                Title = Path.GetFileNameWithoutExtension(fileName)
            };

            List<string> lines;
            try
            {
                lines = ExtractParagraphs(docxStream);
            }
            catch (Exception ex)
            {
                result.Errors.Add(new ImportIssueDto
                {
                    Badge = "FILE_ERROR",
                    Title = "Không đọc được file .docx",
                    Detail = $"File không hợp lệ hoặc bị hỏng: {ex.Message}"
                });
                return result;
            }

            if (lines.Count == 0)
            {
                result.Errors.Add(new ImportIssueDto
                {
                    Badge = "EMPTY_FILE",
                    Title = "Nội dung file trống",
                    Detail = "Không tìm thấy đoạn văn bản nào trong file .docx."
                });
                return result;
            }

            var fullText = string.Join("\n", lines);
            if (!fullText.Contains(TagPrefix, StringComparison.OrdinalIgnoreCase))
            {
                result.Errors.Add(new ImportIssueDto
                {
                    Badge = "MISSING_TAG",
                    Title = $"Thiếu tag tiền tố {TagPrefix}",
                    Detail = $"File .docx phải chứa các tag bắt đầu bằng [{TagPrefix}...]."
                });
                return result;
            }

            // Use first non-tag line as exam title if present
            var firstTitle = lines.FirstOrDefault(l => !l.Contains("[") && l.Trim().Length > 2);
            if (!string.IsNullOrWhiteSpace(firstTitle))
            {
                result.Title = firstTitle.Trim();
            }

            // Check shuffle question ranges e.g. [2380600375_SHUFFLE_QUESTION_101_130]
            var shuffleQuestionRanges = new List<(int Start, int End)>();
            foreach (Match m in Regex.Matches(fullText, $@"\[{TagPrefix}SHUFFLE_QUESTION_(\d+)_(\d+)\]", RegexOptions.IgnoreCase))
            {
                shuffleQuestionRanges.Add((int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value)));
                result.AllowShuffleQuestions = true;
            }

            // Check shuffle answer flags e.g. [2380600375_SHUFFLE_ANSWER_101]
            var shuffleAnswerSet = new HashSet<int>();
            foreach (Match m in Regex.Matches(fullText, $@"\[{TagPrefix}SHUFFLE_ANSWER_(\d+)\]", RegexOptions.IgnoreCase))
            {
                shuffleAnswerSet.Add(int.Parse(m.Groups[1].Value));
                result.AllowShuffleAnswers = true;
            }

            // Parse paired QUESTION tags
            var qMatches = Regex.Matches(
                fullText,
                $@"\[{TagPrefix}QUESTION_(\d+)\](.*?)\[{TagPrefix}QUESTION_\1_END\]",
                RegexOptions.IgnoreCase | RegexOptions.Singleline);

            var questionsByNo = new Dictionary<int, ParsedQuestion>();
            foreach (Match qm in qMatches)
            {
                var qNo = int.Parse(qm.Groups[1].Value);
                var qText = qm.Groups[2].Value.Trim();

                if (questionsByNo.ContainsKey(qNo))
                {
                    result.Errors.Add(new ImportIssueDto
                    {
                        Badge = "DUPLICATE_Q",
                        Title = $"Trùng câu hỏi số {qNo}",
                        Detail = $"Phát hiện tag [{TagPrefix}QUESTION_{qNo}] bị lặp lại trong file .docx."
                    });
                    continue;
                }

                byte part = qNo <= 130 ? (byte)5 : qNo <= 146 ? (byte)6 : (byte)7;
                var allowShuffleQ = shuffleQuestionRanges.Any(r => qNo >= r.Start && qNo <= r.End);

                questionsByNo[qNo] = new ParsedQuestion
                {
                    QuestionNumber = qNo,
                    PartNumber = part,
                    Content = string.IsNullOrWhiteSpace(qText) ? $"Question {qNo}" : qText,
                    TagCode = $"[{TagPrefix}QUESTION_{qNo}]",
                    AllowShuffleQuestion = allowShuffleQ,
                    AllowShuffleAnswers = shuffleAnswerSet.Contains(qNo)
                };
            }

            if (questionsByNo.Count == 0)
            {
                result.Errors.Add(new ImportIssueDto
                {
                    Badge = "NO_QUESTIONS",
                    Title = "Không tìm thấy câu hỏi nào",
                    Detail = $"Sử dụng định dạng [{TagPrefix}QUESTION_101]...[{TagPrefix}QUESTION_101_END]."
                });
                return result;
            }

            // Parse paired ANSWER tags: [2380600375_ANSWER_101_A]...text...[2380600375_ANSWER_101_A_END]
            foreach (Match am in Regex.Matches(
                fullText,
                $@"\[{TagPrefix}ANSWER_(\d+)_([A-D])\](.*?)\[{TagPrefix}ANSWER_\1_\2_END\]",
                RegexOptions.IgnoreCase | RegexOptions.Singleline))
            {
                var qNo = int.Parse(am.Groups[1].Value);
                var label = am.Groups[2].Value.ToUpperInvariant();
                var text = am.Groups[3].Value.Trim();

                if (questionsByNo.TryGetValue(qNo, out var q) && q.Choices.All(c => c.Label != label))
                {
                    q.Choices.Add(new ParsedChoice { Label = label, Text = text });
                }
            }

            // Parse paired CORRECT tags: [2380600375_CORRECT_101]B[2380600375_CORRECT_101_END]
            var correctMap = new Dictionary<int, string>();
            foreach (Match cm in Regex.Matches(
                fullText,
                $@"\[{TagPrefix}CORRECT_(\d+)\]\s*([A-D])\s*\[{TagPrefix}CORRECT_\1_END\]",
                RegexOptions.IgnoreCase | RegexOptions.Singleline))
            {
                var qNo = int.Parse(cm.Groups[1].Value);
                correctMap[qNo] = cm.Groups[2].Value.Trim().ToUpperInvariant();
            }

            // Parse paired HINT tags: [2380600375_HINT_101]...hint...[2380600375_HINT_101_END]
            foreach (Match hm in Regex.Matches(
                fullText,
                $@"\[{TagPrefix}HINT_(\d+)\](.*?)\[{TagPrefix}HINT_\1_END\]",
                RegexOptions.IgnoreCase | RegexOptions.Singleline))
            {
                var qNo = int.Parse(hm.Groups[1].Value);
                if (questionsByNo.TryGetValue(qNo, out var q))
                {
                    q.Hint = hm.Groups[2].Value.Trim();
                }
            }

            // Validate each question
            var orderedQuestions = questionsByNo.Values.OrderBy(q => q.QuestionNumber).ToList();
            foreach (var q in orderedQuestions)
            {
                q.Choices = q.Choices.OrderBy(c => c.Label).ToList();

                if (q.Choices.Count < 4)
                {
                    result.Errors.Add(new ImportIssueDto
                    {
                        Badge = "MISSING_CHOICES",
                        Title = $"Câu {q.QuestionNumber} thiếu đáp án",
                        Detail = $"Cần đủ 4 đáp án A/B/C/D (hiện có {q.Choices.Count})."
                    });
                }

                if (!correctMap.TryGetValue(q.QuestionNumber, out var correctLabel))
                {
                    result.Errors.Add(new ImportIssueDto
                    {
                        Badge = "MISSING_ANSWER",
                        Title = $"Câu {q.QuestionNumber} thiếu đáp án đúng",
                        Detail = $"Cần khai báo [{TagPrefix}CORRECT_{q.QuestionNumber}]A/B/C/D[{TagPrefix}CORRECT_{q.QuestionNumber}_END]."
                    });
                }
                else
                {
                    foreach (var c in q.Choices)
                    {
                        c.IsCorrect = string.Equals(c.Label, correctLabel, StringComparison.OrdinalIgnoreCase);
                    }
                }
            }

            // Validate continuous sequence
            for (var i = 1; i < orderedQuestions.Count; i++)
            {
                var prev = orderedQuestions[i - 1].QuestionNumber;
                var curr = orderedQuestions[i].QuestionNumber;
                if (curr - prev > 1)
                {
                    result.Errors.Add(new ImportIssueDto
                    {
                        Badge = "BAD_SEQUENCE",
                        Title = $"Sai số thứ tự câu hỏi ({prev} -> {curr})",
                        Detail = $"Thiếu câu hỏi trong khoảng từ {prev + 1} đến {curr - 1}."
                    });
                }
            }

            result.Questions = orderedQuestions;
            return result;
        }

        private static List<string> ExtractParagraphs(Stream docxStream)
        {
            using var archive = new ZipArchive(docxStream, ZipArchiveMode.Read, leaveOpen: true);
            var entry = archive.GetEntry("word/document.xml")
                ?? throw new InvalidDataException("Không tìm thấy word/document.xml trong file .docx.");

            using var xmlStream = entry.Open();
            var doc = XDocument.Load(xmlStream);
            XNamespace w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";

            return doc.Descendants(w + "p")
                .Select(p => string.Concat(p.Descendants(w + "t").Select(t => t.Value)))
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .ToList();
        }
    }
}
