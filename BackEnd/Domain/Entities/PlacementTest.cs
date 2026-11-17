using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Enums;

namespace LanguageInstitute.Domain.Entities;

/// <summary>DOMAIN §4.3 PlacementTest — CEFR MCQ v1.</summary>
public class PlacementTest : BaseEntity
{
    private PlacementTest() { }

    public string Title { get; private set; } = string.Empty;
    public string LevelScale { get; private set; } = "CEFR";
    public bool IsPublished { get; private set; }

    public ICollection<PlacementQuestion> Questions { get; private set; } = new List<PlacementQuestion>();

    public static PlacementTest Create(string title, bool isPublished = false, int? currentUserId = null)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("Title is required.");

        var test = new PlacementTest
        {
            Title = title.Trim(),
            LevelScale = "CEFR",
            IsPublished = isPublished
        };
        test.MarkCreated(currentUserId);
        return test;
    }

    public PlacementQuestion AddQuestion(string prompt, int sortOrder, int? currentUserId = null)
    {
        var question = PlacementQuestion.Create(Id, prompt, sortOrder, currentUserId);
        Questions.Add(question);
        return question;
    }

    public const int TitleMaxLength = 200;
    public const int MaxQuestions = 200;

    /// <summary>Staff edit the title and whether students can take the test; a published test needs questions.</summary>
    public void Update(string title, bool isPublished, int activeQuestionCount, int? currentUserId = null)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("Title is required.");
        if (title.Trim().Length > TitleMaxLength)
            throw new DomainException($"Title can be at most {TitleMaxLength} characters.");
        if (isPublished && activeQuestionCount == 0)
            throw new DomainException("Add at least one question before publishing the test.");
        Title = title.Trim();
        IsPublished = isPublished;
        MarkUpdated(currentUserId);
    }
}

public class PlacementQuestion : BaseEntity
{
    private PlacementQuestion() { }

    public int TestId { get; private set; }
    public PlacementTest Test { get; private set; } = null!;
    public string Prompt { get; private set; } = string.Empty;
    public int SortOrder { get; private set; }

    public ICollection<PlacementChoice> Choices { get; private set; } = new List<PlacementChoice>();

    public static PlacementQuestion Create(int testId, string prompt, int sortOrder, int? currentUserId = null)
    {
        if (string.IsNullOrWhiteSpace(prompt))
            throw new DomainException("Question prompt is required.");

        var question = new PlacementQuestion
        {
            TestId = testId,
            Prompt = prompt.Trim(),
            SortOrder = sortOrder
        };
        question.MarkCreated(currentUserId);
        return question;
    }

    public PlacementChoice AddChoice(string text, bool isCorrect, int sortOrder, int? currentUserId = null)
    {
        var choice = PlacementChoice.Create(Id, text, isCorrect, sortOrder, currentUserId);
        Choices.Add(choice);
        return choice;
    }

    public const int PromptMaxLength = 1000;
    public const int ChoiceMaxLength = 500;
    public const int MinChoices = 2;
    public const int MaxChoices = 6;

    /// <summary>Checks a prompt and its choices: 2 to 6 non-empty, distinct choices and exactly one correct answer.</summary>
    public static void Validate(string prompt, IReadOnlyList<(string Text, bool IsCorrect)> choices)
    {
        if (string.IsNullOrWhiteSpace(prompt))
            throw new DomainException("Question prompt is required.");
        if (prompt.Trim().Length > PromptMaxLength)
            throw new DomainException($"Question prompt can be at most {PromptMaxLength} characters.");
        if (choices.Count < MinChoices || choices.Count > MaxChoices)
            throw new DomainException($"A question needs {MinChoices} to {MaxChoices} choices.");
        if (choices.Any(c => string.IsNullOrWhiteSpace(c.Text)))
            throw new DomainException("Choice text is required.");
        if (choices.Any(c => c.Text.Trim().Length > ChoiceMaxLength))
            throw new DomainException($"A choice can be at most {ChoiceMaxLength} characters.");
        if (choices.Select(c => c.Text.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != choices.Count)
            throw new DomainException("Choices must be different from each other.");
        if (choices.Count(c => c.IsCorrect) != 1)
            throw new DomainException("Mark exactly one choice as the correct answer.");
    }

    /// <summary>
    /// New prompt and choices. Changed choices are replaced (old rows soft-deleted) rather than edited in place, so
    /// answers from earlier attempts still point at the choice the student actually saw.
    /// </summary>
    public void Edit(string prompt, IReadOnlyList<(string Text, bool IsCorrect)> choices, int? currentUserId = null)
    {
        Validate(prompt, choices);
        Prompt = prompt.Trim();
        var current = Choices.Where(c => !c.IsDeleted).OrderBy(c => c.SortOrder).ToList();
        var unchanged = current.Count == choices.Count
            && current.Zip(choices).All(p => p.First.Text == p.Second.Text.Trim() && p.First.IsCorrect == p.Second.IsCorrect);
        if (!unchanged)
        {
            foreach (var old in current)
                old.Delete(currentUserId);
            for (var i = 0; i < choices.Count; i++)
                AddChoice(choices[i].Text, choices[i].IsCorrect, i + 1, currentUserId);
        }
        MarkUpdated(currentUserId);
    }

    public void MoveTo(int sortOrder, int? currentUserId = null)
    {
        if (SortOrder == sortOrder) return;
        SortOrder = sortOrder;
        MarkUpdated(currentUserId);
    }
}

public class PlacementChoice : BaseEntity
{
    private PlacementChoice() { }

    public int QuestionId { get; private set; }
    public PlacementQuestion Question { get; private set; } = null!;
    public string Text { get; private set; } = string.Empty;
    public bool IsCorrect { get; private set; }
    public int SortOrder { get; private set; }

    public static PlacementChoice Create(
        int questionId,
        string text,
        bool isCorrect,
        int sortOrder,
        int? currentUserId = null)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new DomainException("Choice text is required.");

        var choice = new PlacementChoice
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

/// <summary>DOMAIN §4.3 PlacementAttempt — completed attempts are immutable (no staff override in P027).</summary>
public class PlacementAttempt : BaseEntity
{
    private PlacementAttempt() { }

    public int UserId { get; private set; }
    public User User { get; private set; } = null!;
    public int TestId { get; private set; }
    public PlacementTest Test { get; private set; } = null!;
    public DateTime StartedAt { get; private set; }
    public DateTime? CompletedAt { get; private set; }
    public int? RawScore { get; private set; }
    public int? TotalQuestions { get; private set; }
    public string? RecommendedLevel { get; private set; }

    public ICollection<PlacementAttemptAnswer> Answers { get; private set; } = new List<PlacementAttemptAnswer>();

    public bool IsCompleted => CompletedAt is not null;

    public static PlacementAttempt Start(int userId, int testId, int? currentUserId = null)
    {
        if (userId <= 0)
            throw new DomainException("User is required.");
        if (testId <= 0)
            throw new DomainException("Test is required.");

        var attempt = new PlacementAttempt
        {
            UserId = userId,
            TestId = testId,
            StartedAt = DateTime.UtcNow
        };
        attempt.MarkCreated(currentUserId ?? userId);
        return attempt;
    }

    public void Complete(int rawScore, int totalQuestions, int? currentUserId = null)
    {
        if (IsCompleted)
            throw new DomainException("Completed placement attempts are immutable.");
        if (totalQuestions <= 0)
            throw new DomainException("Test has no questions.");
        if (rawScore < 0 || rawScore > totalQuestions)
            throw new DomainException("Raw score is out of range.");

        RawScore = rawScore;
        TotalQuestions = totalQuestions;
        RecommendedLevel = PlacementScorer.Recommend(rawScore, totalQuestions);
        CompletedAt = DateTime.UtcNow;
        MarkUpdated(currentUserId ?? UserId);
    }
}

public class PlacementAttemptAnswer : BaseEntity
{
    private PlacementAttemptAnswer() { }

    public int AttemptId { get; private set; }
    public PlacementAttempt Attempt { get; private set; } = null!;
    public int QuestionId { get; private set; }
    public int ChoiceId { get; private set; }

    public static PlacementAttemptAnswer Create(int attemptId, int questionId, int choiceId, int? currentUserId = null)
    {
        if (questionId <= 0)
            throw new DomainException("Question is required.");
        if (choiceId <= 0)
            throw new DomainException("Choice is required.");

        var row = new PlacementAttemptAnswer
        {
            AttemptId = attemptId,
            QuestionId = questionId,
            ChoiceId = choiceId
        };
        row.MarkCreated(currentUserId);
        return row;
    }
}

/// <summary>Maps MCQ percent onto the CEFR code list (P016).</summary>
public static class PlacementScorer
{
    public static string Recommend(int correct, int total)
    {
        if (total <= 0)
            return CefrLevels.Codes[0];

        var pct = Math.Clamp((double)correct / total, 0, 1);
        var last = CefrLevels.Codes.Count - 1;
        var idx = (int)Math.Round(pct * last, MidpointRounding.AwayFromZero);
        idx = Math.Clamp(idx, 0, last);
        return CefrLevels.Codes[idx];
    }
}
