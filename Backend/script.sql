-- =========================================================================
-- HỆ THỐNG THI TOEIC READING (100 CÂU) - MICROSOFT SQL SERVER SCRIPT
-- Sinh viên: Phan Viết Duy (MSSV: 2380600375)
-- Mô tả: CSDL đáp ứng cấu trúc phân cấp Level 1 (Part 5) & Level 2 (Part 6, 7),
--        import từ file .docx có tag [2380600375_...], hoán vị câu/đáp án,
--        xuất bản ca thi, làm bài 75 phút, lưu tạm, auto-submit, chấm điểm
--        và thống kê Top 10 câu sai nhiều nhất.
-- =========================================================================

IF NOT EXISTS (SELECT * FROM sys.databases WHERE name = 'TOEIC_Reading_DB')
BEGIN
    CREATE DATABASE TOEIC_Reading_DB;
END
GO

USE TOEIC_Reading_DB;
GO

-- 1. BẢNG NGƯỜI DÙNG (GIẢNG VIÊN / SINH VIÊN)
IF OBJECT_ID('dbo.Users', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Users (
        UserId          INT IDENTITY(1,1) PRIMARY KEY,
        Username        NVARCHAR(50)  NOT NULL UNIQUE,
        PasswordHash    NVARCHAR(255) NOT NULL,
        FullName        NVARCHAR(100) NOT NULL,
        Role            NVARCHAR(20)  NOT NULL CHECK (Role IN ('Lecturer', 'Student')),
        StudentCode     NVARCHAR(20)  NULL, -- MSSV nếu là sinh viên
        CreatedAt       DATETIME2     NOT NULL DEFAULT SYSDATETIME()
    );
END
GO

-- 2. BẢNG ĐỀ THI (Exams)
IF OBJECT_ID('dbo.Exams', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Exams (
        ExamId                  INT IDENTITY(1,1) PRIMARY KEY,
        Title                   NVARCHAR(200) NOT NULL,
        Description             NVARCHAR(MAX) NULL,
        DurationMinutes         INT           NOT NULL DEFAULT 75, -- Mặc định 75 phút
        TotalQuestions          INT           NOT NULL DEFAULT 100,
        Status                  NVARCHAR(20)  NOT NULL DEFAULT 'Draft'
                                CHECK (Status IN ('Draft', 'Published', 'Closed')),
        AllowShuffleQuestions   BIT           NOT NULL DEFAULT 0, -- Tag hoán vị câu hỏi
        AllowShuffleAnswers     BIT           NOT NULL DEFAULT 0, -- Tag hoán vị đáp án
        SourceFileName          NVARCHAR(255) NULL,
        CreatedBy               INT           NOT NULL REFERENCES dbo.Users(UserId),
        PublishedAt             DATETIME2     NULL,
        CreatedAt               DATETIME2     NOT NULL DEFAULT SYSDATETIME(),
        UpdatedAt               DATETIME2     NOT NULL DEFAULT SYSDATETIME()
    );
END
GO

-- 3. BẢNG ĐOẠN VĂN / BÀI ĐỌC (Passages - Dùng cho Level 2: Part 6 & Part 7)
IF OBJECT_ID('dbo.Passages', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Passages (
        PassageId       INT IDENTITY(1,1) PRIMARY KEY,
        ExamId          INT           NOT NULL REFERENCES dbo.Exams(ExamId) ON DELETE CASCADE,
        PartNumber      TINYINT       NOT NULL CHECK (PartNumber IN (6, 7)),
        Title           NVARCHAR(255) NULL,        -- VD: Questions 131-134 refer to the following advertisement
        ContentText     NVARCHAR(MAX) NULL,        -- Nội dung bài đọc (có thể chứa chỗ trống 131, 132...)
        ImageUrl        NVARCHAR(500) NULL,        -- Hình ảnh đính kèm (nếu có ở Part 7)
        OrderIndex      INT           NOT NULL DEFAULT 1,
        TagCode         NVARCHAR(100) NULL         -- Tag định danh từ file .docx
    );
END
GO

-- 4. BẢNG CÂU HỎI (Questions - Level 1: Part 5 độc lập | Level 2: Part 6, 7 phụ thuộc Passage)
IF OBJECT_ID('dbo.Questions', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Questions (
        QuestionId              INT IDENTITY(1,1) PRIMARY KEY,
        ExamId                  INT           NOT NULL REFERENCES dbo.Exams(ExamId) ON DELETE CASCADE,
        PassageId               INT           NULL REFERENCES dbo.Passages(PassageId), -- NULL nếu Part 5
        PartNumber              TINYINT       NOT NULL CHECK (PartNumber IN (5, 6, 7)),
        QuestionNumber          INT           NOT NULL, -- VD: 101..200 hoặc 1..100
        Content                 NVARCHAR(MAX) NOT NULL, -- Nội dung câu hỏi (Part 6 có thể chỉ là số thứ tự)
        Hint                    NVARCHAR(MAX) NULL,     -- Gợi ý câu trả lời
        AllowShuffleQuestion    BIT           NOT NULL DEFAULT 0,
        AllowShuffleAnswers     BIT           NOT NULL DEFAULT 0,
        TagCode                 NVARCHAR(100) NULL,     -- VD: [2380600375_Q101]
        CreatedAt               DATETIME2     NOT NULL DEFAULT SYSDATETIME(),
        CONSTRAINT UQ_Exam_QuestionNumber UNIQUE (ExamId, QuestionNumber)
    );
END
GO

-- 5. BẢNG ĐÁP ÁN (Answers - 4 lựa chọn A/B/C/D cho mỗi câu)
IF OBJECT_ID('dbo.Answers', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Answers (
        AnswerId        INT IDENTITY(1,1) PRIMARY KEY,
        QuestionId      INT           NOT NULL REFERENCES dbo.Questions(QuestionId) ON DELETE CASCADE,
        OptionLabel     CHAR(1)       NOT NULL CHECK (OptionLabel IN ('A', 'B', 'C', 'D')),
        Content         NVARCHAR(MAX) NOT NULL,
        IsCorrect       BIT           NOT NULL DEFAULT 0,
        CONSTRAINT UQ_Question_OptionLabel UNIQUE (QuestionId, OptionLabel)
    );
END
GO

-- 6. BẢNG LƯỢT LÀM BÀI CỦA SINH VIÊN (ExamAttempts)
IF OBJECT_ID('dbo.ExamAttempts', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.ExamAttempts (
        AttemptId       INT IDENTITY(1,1) PRIMARY KEY,
        ExamId          INT           NOT NULL REFERENCES dbo.Exams(ExamId),
        StudentId       INT           NOT NULL REFERENCES dbo.Users(UserId),
        StartedAt       DATETIME2     NOT NULL DEFAULT SYSDATETIME(),
        DeadlineAt      DATETIME2     NOT NULL, -- StartedAt + DurationMinutes
        SubmittedAt     DATETIME2     NULL,
        Status          NVARCHAR(20)  NOT NULL DEFAULT 'InProgress'
                        CHECK (Status IN ('InProgress', 'Submitted', 'AutoSubmitted')),
        TotalCorrect    INT           NOT NULL DEFAULT 0,
        TotalWrong      INT           NOT NULL DEFAULT 0,
        TotalSkipped    INT           NOT NULL DEFAULT 0,
        Score           INT           NOT NULL DEFAULT 0 -- Điểm quy đổi hoặc số câu đúng
    );
END
GO

-- 7. BẢNG CHI TIẾT BÀI LÀM / LƯU TẠM ĐÁP ÁN (AttemptAnswers)
IF OBJECT_ID('dbo.AttemptAnswers', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.AttemptAnswers (
        AttemptAnswerId     INT IDENTITY(1,1) PRIMARY KEY,
        AttemptId           INT       NOT NULL REFERENCES dbo.ExamAttempts(AttemptId) ON DELETE CASCADE,
        QuestionId          INT       NOT NULL REFERENCES dbo.Questions(QuestionId),
        SelectedAnswerId    INT       NULL REFERENCES dbo.Answers(AnswerId), -- NULL nếu bỏ qua/hủy chọn
        IsCorrect           BIT       NULL, -- Cập nhật khi chấm điểm
        IsMarked            BIT       NOT NULL DEFAULT 0, -- Đánh dấu xem lại
        UpdatedAt           DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
        CONSTRAINT UQ_Attempt_Question UNIQUE (AttemptId, QuestionId)
    );
END
GO

-- 8. BẢNG NHẬT KÝ IMPORT FILE .DOCX (ImportLogs - Hỗ trợ truy vết lỗi validate)
IF OBJECT_ID('dbo.ImportLogs', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.ImportLogs (
        LogId           INT IDENTITY(1,1) PRIMARY KEY,
        FileName        NVARCHAR(255) NOT NULL,
        UploadedBy      INT           NOT NULL REFERENCES dbo.Users(UserId),
        Status          NVARCHAR(30)  NOT NULL CHECK (Status IN ('Success', 'Failed_Rollback')),
        ErrorMessage    NVARCHAR(MAX) NULL, -- Liệt kê lỗi thiếu tag, thiếu đáp án, sai STT, trùng câu
        ExamId          INT           NULL REFERENCES dbo.Exams(ExamId),
        CreatedAt       DATETIME2     NOT NULL DEFAULT SYSDATETIME()
    );
END
GO

-- =========================================================================
-- INDEXES TỐI ƯU HIỆU NĂNG TRUY VẤN
-- =========================================================================
CREATE NONCLUSTERED INDEX IX_Questions_Exam_Part ON dbo.Questions(ExamId, PartNumber);
CREATE NONCLUSTERED INDEX IX_Questions_Passage ON dbo.Questions(PassageId);
CREATE NONCLUSTERED INDEX IX_Answers_Question ON dbo.Answers(QuestionId);
CREATE NONCLUSTERED INDEX IX_ExamAttempts_Exam_Student ON dbo.ExamAttempts(ExamId, StudentId);
CREATE NONCLUSTERED INDEX IX_AttemptAnswers_Attempt ON dbo.AttemptAnswers(AttemptId);
GO

-- =========================================================================
-- VIEWS & STORED PROCEDURES NGHIỆP VỤ
-- =========================================================================

-- VIEW 1: Thống kê số lượt làm bài & điểm trung bình theo từng đề
CREATE OR ALTER VIEW dbo.vw_ExamStatistics
AS
SELECT
    e.ExamId,
    e.Title,
    e.Status,
    e.DurationMinutes,
    e.TotalQuestions,
    COUNT(a.AttemptId) AS TotalAttempts,
    ISNULL(AVG(CAST(a.Score AS FLOAT)), 0) AS AverageScore
FROM dbo.Exams e
LEFT JOIN dbo.ExamAttempts a
    ON e.ExamId = a.ExamId AND a.Status IN ('Submitted', 'AutoSubmitted')
GROUP BY e.ExamId, e.Title, e.Status, e.DurationMinutes, e.TotalQuestions;
GO

-- VIEW 2: Top 10 câu hỏi nhiều sinh viên làm sai nhất (Toàn hệ thống)
CREATE OR ALTER VIEW dbo.vw_Top10MostWrongQuestions
AS
SELECT TOP 10
    q.QuestionId,
    q.ExamId,
    e.Title AS ExamTitle,
    q.PartNumber,
    q.QuestionNumber,
    q.Content,
    COUNT(CASE WHEN aa.IsCorrect = 0 THEN 1 END) AS WrongCount,
    COUNT(aa.AttemptAnswerId) AS TotalAnswered,
    CAST(
        CASE WHEN COUNT(aa.AttemptAnswerId) = 0 THEN 0
             ELSE COUNT(CASE WHEN aa.IsCorrect = 0 THEN 1 END) * 100.0 / COUNT(aa.AttemptAnswerId)
        END AS DECIMAL(5,2)
    ) AS WrongRatePercent
FROM dbo.AttemptAnswers aa
JOIN dbo.ExamAttempts a ON aa.AttemptId = a.AttemptId
JOIN dbo.Questions q ON aa.QuestionId = q.QuestionId
JOIN dbo.Exams e ON q.ExamId = e.ExamId
WHERE a.Status IN ('Submitted', 'AutoSubmitted')
GROUP BY q.QuestionId, q.ExamId, e.Title, q.PartNumber, q.QuestionNumber, q.Content
ORDER BY WrongCount DESC, WrongRatePercent DESC;
GO

-- STORED PROCEDURE 1: Xuất bản đề thi (Kích hoạt ca thi)
CREATE OR ALTER PROCEDURE dbo.sp_PublishExam
    @ExamId INT
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE dbo.Exams
    SET Status = 'Published',
        PublishedAt = SYSDATETIME(),
        UpdatedAt = SYSDATETIME()
    WHERE ExamId = @ExamId;
END
GO

-- STORED PROCEDURE 2: Nộp bài & Chấm điểm tự động
CREATE OR ALTER PROCEDURE dbo.sp_SubmitAndGradeAttempt
    @AttemptId INT,
    @IsAutoSubmit BIT = 0
AS
BEGIN
    SET NOCOUNT ON;
    BEGIN TRANSACTION;
    BEGIN TRY
        DECLARE @ExamId INT, @TotalQuestions INT;
        SELECT @ExamId = a.ExamId, @TotalQuestions = e.TotalQuestions
        FROM dbo.ExamAttempts a
        JOIN dbo.Exams e ON a.ExamId = e.ExamId
        WHERE a.AttemptId = @AttemptId;

        -- Đảm bảo mọi câu hỏi chưa chọn đều được cập nhật IsCorrect = NULL
        UPDATE aa
        SET aa.IsCorrect = CASE
            WHEN aa.SelectedAnswerId IS NULL THEN NULL
            WHEN ans.IsCorrect = 1 THEN 1
            ELSE 0
        END
        FROM dbo.AttemptAnswers aa
        LEFT JOIN dbo.Answers ans ON aa.SelectedAnswerId = ans.AnswerId
        WHERE aa.AttemptId = @AttemptId;

        DECLARE @Correct INT = 0, @Wrong INT = 0, @Skipped INT = 0;

        SELECT
            @Correct = COUNT(CASE WHEN IsCorrect = 1 THEN 1 END),
            @Wrong   = COUNT(CASE WHEN IsCorrect = 0 THEN 1 END)
        FROM dbo.AttemptAnswers
        WHERE AttemptId = @AttemptId;

        SET @Skipped = @TotalQuestions - (@Correct + @Wrong);
        IF @Skipped < 0 SET @Skipped = 0;

        UPDATE dbo.ExamAttempts
        SET Status       = CASE WHEN @IsAutoSubmit = 1 THEN 'AutoSubmitted' ELSE 'Submitted' END,
            SubmittedAt  = SYSDATETIME(),
            TotalCorrect = @Correct,
            TotalWrong   = @Wrong,
            TotalSkipped = @Skipped,
            Score        = @Correct -- Có thể thay đổi công thức quy đổi điểm TOEIC Reading tại đây
        WHERE AttemptId = @AttemptId;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO

-- =========================================================================
-- DỮ LIỆU MẪU (SEED DATA) ĐỂ TEST NHANH
-- =========================================================================
IF NOT EXISTS (SELECT 1 FROM dbo.Users)
BEGIN
    INSERT INTO dbo.Users (Username, PasswordHash, FullName, Role, StudentCode)
    VALUES
        (N'gv_toeic', N'HASHED_PASS_123', N'Giảng viên TOEIC', 'Lecturer', NULL),
        (N'sv_2380600375', N'HASHED_PASS_456', N'Phan Viết Duy', 'Student', N'2380600375');
END
GO