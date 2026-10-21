using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Enums;

namespace LanguageInstitute.Domain.Entities;

/// <summary>P041 — institute question bank, CEFR-tagged, copied into class quizzes.</summary>
public class QuestionBankItem : BaseEntity
{
    public const int PromptMaxLength = 1000;
    public const int LevelCodeMaxLength = 20;

    private QuestionBankItem() { }

    public string Prompt { get; private set; } = string.Empty;
    public QuizQuestionType Type { get; private set; }
    public string LevelCode { get; private set; } = string.Empty;
    public int CreatedByUserId { get; private set; }
    public User Author { get; private set; } = null!;

    public ICollection<QuestionBankChoice> Choices { get; private set; } = new List<QuestionBankChoice>();

    public static QuestionBankItem Create(
        string prompt,
        QuizQuestionType type,
        string levelCode,
        int createdByUserId,
        int? currentUserId = null)
    {
        if (string.IsNullOrWhiteSpace(prompt))
            throw new DomainException("Question prompt is required.");
        if (prompt.Trim().Length > PromptMaxLength)
            throw new DomainException("Question prompt is too long.");
        if (createdByUserId <= 0)
            throw new DomainException("Author is required.");

        var item = new QuestionBankItem
        {
            Prompt = prompt.Trim(),
            Type = type,
            LevelCode = CefrLevels.Normalize(levelCode),
            CreatedByUserId = createdByUserId
        };
        item.MarkCreated(currentUserId ?? createdByUserId);
        return item;
    }

    public QuestionBankChoice AddChoice(string text, bool isCorrect, int sortOrder, int? currentUserId = null)
    {
        var choice = QuestionBankChoice.Create(Id, text, isCorrect, sortOrder, currentUserId);
        Choices.Add(choice);
        return choice;
    }

    /// <summary>Edit the bank copy. Quizzes keep their own copies, so existing quizzes and scores do not change.</summary>
    public void Update(string prompt, QuizQuestionType type, string levelCode, int? currentUserId = null)
    {
        if (string.IsNullOrWhiteSpace(prompt))
            throw new DomainException("Question prompt is required.");
        if (prompt.Trim().Length > PromptMaxLength)
            throw new DomainException("Question prompt is too long.");
        Prompt = prompt.Trim();
        Type = type;
        LevelCode = CefrLevels.Normalize(levelCode);
        foreach (var c in Choices.Where(c => !c.IsDeleted))
            c.Delete(currentUserId);
        MarkUpdated(currentUserId);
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

public class QuestionBankChoice : BaseEntity
{
    public const int TextMaxLength = 500;

    private QuestionBankChoice() { }

    public int BankItemId { get; private set; }
    public QuestionBankItem BankItem { get; private set; } = null!;
    public string Text { get; private set; } = string.Empty;
    public bool IsCorrect { get; private set; }
    public int SortOrder { get; private set; }

    public static QuestionBankChoice Create(
        int bankItemId,
        string text,
        bool isCorrect,
        int sortOrder,
        int? currentUserId = null)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new DomainException("Choice text is required.");
        if (text.Trim().Length > TextMaxLength)
            throw new DomainException("Choice text is too long.");

        var choice = new QuestionBankChoice
        {
            BankItemId = bankItemId,
            Text = text.Trim(),
            IsCorrect = isCorrect,
            SortOrder = sortOrder
        };
        choice.MarkCreated(currentUserId);
        return choice;
    }
}
