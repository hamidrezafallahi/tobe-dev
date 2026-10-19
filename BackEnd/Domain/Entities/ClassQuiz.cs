using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Enums;

namespace LanguageInstitute.Domain.Entities;

/// <summary>DOMAIN §4.6 Class quiz (P040) — MCQ/TF, auto-scored attempts.</summary>
public class ClassQuiz : BaseEntity
{
    public const int TitleMaxLength = 200;

    private ClassQuiz() { }

    public int ClassId { get; private set; }
    public CourseClass Class { get; private set; } = null!;
    public string Title { get; private set; } = string.Empty;
    public int MaxScore { get; private set; }
    public bool IsPublished { get; private set; }
    public int CreatedByTeacherUserId { get; private set; }
    public User CreatedByTeacher { get; private set; } = null!;

    public ICollection<QuizQuestion> Questions { get; private set; } = new List<QuizQuestion>();
    public ICollection<QuizAttempt> Attempts { get; private set; } = new List<QuizAttempt>();

    public static ClassQuiz Create(
        int classId,
        string title,
        int maxScore,
        int createdByTeacherUserId,
        bool isPublished = true,
        int? currentUserId = null)
    {
        if (classId <= 0)
            throw new DomainException("Class is required.");
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("Quiz title is required.");
        if (title.Trim().Length > TitleMaxLength)
            throw new DomainException("Quiz title is too long.");
        if (maxScore <= 0)
            throw new DomainException("Max score must be positive.");
        if (createdByTeacherUserId <= 0)
            throw new DomainException("Teacher is required.");

        var quiz = new ClassQuiz
        {
            ClassId = classId,
            Title = title.Trim(),
            MaxScore = maxScore,
            IsPublished = isPublished,
            CreatedByTeacherUserId = createdByTeacherUserId
        };
        quiz.MarkCreated(currentUserId ?? createdByTeacherUserId);
        return quiz;
    }

    public QuizQuestion AddQuestion(
        string prompt,
        QuizQuestionType type,
        int sortOrder,
        int? currentUserId = null,
        int? bankItemId = null)
    {
        var question = QuizQuestion.Create(Id, prompt, type, sortOrder, currentUserId, bankItemId);
        Questions.Add(question);
        return question;
    }

    /// <summary>Draft ↔ published. Students only see (and can take) published quizzes.</summary>
    public void SetPublished(bool isPublished, int? currentUserId = null)
    {
        if (isPublished && !Questions.Any(q => !q.IsDeleted))
            throw new DomainException("Quiz needs at least one question before publishing.");
        IsPublished = isPublished;
        MarkUpdated(currentUserId);
    }

    /// <summary>Questions can be removed only while nobody has answered the quiz (scores stay consistent).</summary>
    public void RemoveQuestion(int questionId, bool hasAttempts, int? currentUserId = null)
    {
        if (hasAttempts)
            throw new DomainException("Students have already taken this quiz; questions can no longer be removed.");
        var question = Questions.FirstOrDefault(q => q.Id == questionId && !q.IsDeleted)
            ?? throw new DomainException("Question not found.");
        question.Delete(currentUserId);
        foreach (var c in question.Choices)
            c.Delete(currentUserId);
        MarkUpdated(currentUserId);
    }
}

public class QuizQuestion : BaseEntity
{
    public const int PromptMaxLength = 1000;

    private QuizQuestion() { }

    public int QuizId { get; private set; }
    public ClassQuiz Quiz { get; private set; } = null!;
    public string Prompt { get; private set; } = string.Empty;
    public QuizQuestionType Type { get; private set; }
    public int SortOrder { get; private set; }
    public int? BankItemId { get; private set; }
    public QuestionBankItem? BankItem { get; private set; }

    public ICollection<QuizChoice> Choices { get; private set; } = new List<QuizChoice>();

    public static QuizQuestion Create(
        int quizId,
        string prompt,
        QuizQuestionType type,
        int sortOrder,
        int? currentUserId = null,
        int? bankItemId = null)
    {
        if (string.IsNullOrWhiteSpace(prompt))
            throw new DomainException("Question prompt is required.");
        if (prompt.Trim().Length > PromptMaxLength)
            throw new DomainException("Question prompt is too long.");

        var question = new QuizQuestion
        {
            QuizId = quizId,
            Prompt = prompt.Trim(),
            Type = type,
            SortOrder = sortOrder,
            BankItemId = bankItemId is > 0 ? bankItemId : null
        };
        question.MarkCreated(currentUserId);
        return question;
    }

    public QuizChoice AddChoice(string text, bool isCorrect, int sortOrder, int? currentUserId = null)
    {
        var choice = QuizChoice.Create(Id, text, isCorrect, sortOrder, currentUserId);
        Choices.Add(choice);
        return choice;
    }

    public void EnsureValidChoices()
    {
        var live = Choices.Where(c => !c.IsDeleted).ToList();
        if (live.Count < 2)
            throw new DomainException("Each question needs at least two choices.");
        if (!live.Any(c => c.IsCorrect))
            throw new DomainException("Each question needs a correct choice.");
        if (Type == QuizQuestionType.TrueFalse && live.Count != 2)
            throw new DomainException("True/False questions must have exactly two choices.");
    }
}

public class QuizChoice : BaseEntity
{
    public const int TextMaxLength = 500;

    private QuizChoice() { }

    public int QuestionId { get; private set; }
    public QuizQuestion Question { get; private set; } = null!;
    public string Text { get; private set; } = string.Empty;
    public bool IsCorrect { get; private set; }
    public int SortOrder { get; private set; }

    public static QuizChoice Create(
        int questionId,
        string text,
        bool isCorrect,
        int sortOrder,
        int? currentUserId = null)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new DomainException("Choice text is required.");
        if (text.Trim().Length > TextMaxLength)
            throw new DomainException("Choice text is too long.");

        var choice = new QuizChoice
        {
            QuestionId = questionId,
            Text = text.Trim(),
            IsCorrect = isCorrect,
            SortOrder = sortOrder
        };
        choice.MarkCreated(currentUserId);
        return choice;
    }
}

public class QuizAttempt : BaseEntity
{
    private QuizAttempt() { }

    public int QuizId { get; private set; }
    public ClassQuiz Quiz { get; private set; } = null!;
    public int StudentUserId { get; private set; }
    public User Student { get; private set; } = null!;
    public DateTime StartedAt { get; private set; }
    public DateTime? CompletedAt { get; private set; }
    public int? Score { get; private set; }
    public int? CorrectCount { get; private set; }
    public int? TotalQuestions { get; private set; }
    public int? MaxScore { get; private set; }

    public ICollection<QuizAttemptAnswer> Answers { get; private set; } = new List<QuizAttemptAnswer>();

    public bool IsCompleted => CompletedAt is not null;

    public static QuizAttempt Start(int quizId, int studentUserId, int? currentUserId = null)
    {
        if (quizId <= 0)
            throw new DomainException("Quiz is required.");
        if (studentUserId <= 0)
            throw new DomainException("Student is required.");

        var attempt = new QuizAttempt
        {
            QuizId = quizId,
            StudentUserId = studentUserId,
            StartedAt = DateTime.UtcNow
        };
        attempt.MarkCreated(currentUserId ?? studentUserId);
        return attempt;
    }

    public void Complete(int correctCount, int totalQuestions, int maxScore, int? currentUserId = null)
    {
        if (IsCompleted)
            throw new DomainException("Completed quiz attempts are immutable.");
        if (totalQuestions <= 0)
            throw new DomainException("Quiz has no questions.");
        if (correctCount < 0 || correctCount > totalQuestions)
            throw new DomainException("Correct count is out of range.");

        CorrectCount = correctCount;
        TotalQuestions = totalQuestions;
        MaxScore = maxScore;
        Score = QuizScorer.Compute(correctCount, totalQuestions, maxScore);
        CompletedAt = DateTime.UtcNow;
        MarkUpdated(currentUserId ?? StudentUserId);
    }
}

public class QuizAttemptAnswer : BaseEntity
{
    private QuizAttemptAnswer() { }

    public int AttemptId { get; private set; }
    public QuizAttempt Attempt { get; private set; } = null!;
    public int QuestionId { get; private set; }
    public int ChoiceId { get; private set; }

    public static QuizAttemptAnswer Create(int attemptId, int questionId, int choiceId, int? currentUserId = null)
    {
        if (questionId <= 0)
            throw new DomainException("Question is required.");
        if (choiceId <= 0)
            throw new DomainException("Choice is required.");

        var row = new QuizAttemptAnswer
        {
            AttemptId = attemptId,
            QuestionId = questionId,
            ChoiceId = choiceId
        };
        row.MarkCreated(currentUserId);
        return row;
    }
}

public static class QuizScorer
{
    public static int Compute(int correct, int total, int maxScore)
    {
        if (total <= 0 || maxScore <= 0)
            return 0;
        var clamped = Math.Clamp(correct, 0, total);
        return (int)Math.Round(clamped * (double)maxScore / total, MidpointRounding.AwayFromZero);
    }
}
