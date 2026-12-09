using LanguageInstitute.Domain.Common;

namespace LanguageInstitute.Domain.Entities;

/// <summary>One step of the teacher's lesson plan (warm-up → input → practice → groups → wrap-up).</summary>
public class LiveSessionAgendaItem : BaseEntity
{
    public const int TitleMaxLength = 120;

    private LiveSessionAgendaItem() { }

    public int LiveSessionId { get; private set; }
    public LiveSession LiveSession { get; private set; } = null!;
    public int SortOrder { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public int Minutes { get; private set; }

    public static LiveSessionAgendaItem Create(int liveSessionId, int sortOrder, string title, int minutes, int? currentUserId = null)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("Agenda step title is required.");
        var trimmed = title.Trim();
        if (trimmed.Length > TitleMaxLength)
            throw new DomainException($"Agenda step title must be at most {TitleMaxLength} characters.");
        if (minutes is < 1 or > 240)
            throw new DomainException("Agenda step length must be between 1 and 240 minutes.");

        var item = new LiveSessionAgendaItem
        {
            LiveSessionId = liveSessionId,
            SortOrder = sortOrder,
            Title = trimmed,
            Minutes = minutes
        };
        item.MarkCreated(currentUserId);
        return item;
    }
}

/// <summary>A word the teacher pinned during a live session (shown as a card in chat and in the Words panel).</summary>
public class SessionVocabularyItem : BaseEntity
{
    public const int WordMaxLength = 80;
    public const int IpaMaxLength = 80;
    public const int PartOfSpeechMaxLength = 30;
    public const int MeaningMaxLength = 300;
    public const int ExampleMaxLength = 300;

    private SessionVocabularyItem() { }

    public int LiveSessionId { get; private set; }
    public LiveSession LiveSession { get; private set; } = null!;
    public int ClassId { get; private set; }
    public string Word { get; private set; } = string.Empty;
    public int LanguageId { get; private set; } = ContentLanguage.EnglishId;
    public string? Ipa { get; private set; }
    public string? PartOfSpeech { get; private set; }
    public string? Meaning { get; private set; }
    public string? Example { get; private set; }
    public int PinnedByUserId { get; private set; }

    public static SessionVocabularyItem Create(
        int liveSessionId,
        int classId,
        string word,
        string? ipa,
        string? partOfSpeech,
        string? meaning,
        string? example,
        int pinnedByUserId,
        int languageId = ContentLanguage.EnglishId)
    {
        var item = new SessionVocabularyItem
        {
            LiveSessionId = liveSessionId,
            ClassId = classId,
            LanguageId = languageId,
            Word = WordText.Required(word, WordMaxLength, "Word"),
            Ipa = WordText.Optional(ipa, IpaMaxLength, "IPA"),
            PartOfSpeech = WordText.Optional(partOfSpeech, PartOfSpeechMaxLength, "Part of speech"),
            Meaning = WordText.Optional(meaning, MeaningMaxLength, "Meaning"),
            Example = WordText.Optional(example, ExampleMaxLength, "Example"),
            PinnedByUserId = pinnedByUserId
        };
        item.MarkCreated(pinnedByUserId);
        return item;
    }
}

/// <summary>A grammar lesson the teacher pinned during a live session (shown as a card in chat and in the Grammar panel).</summary>
public class SessionGrammarItem : BaseEntity
{
    private SessionGrammarItem() { }

    public int LiveSessionId { get; private set; }
    public LiveSession LiveSession { get; private set; } = null!;
    public int ClassId { get; private set; }
    public int GrammarLessonId { get; private set; }
    public GrammarLesson GrammarLesson { get; private set; } = null!;
    public int PinnedByUserId { get; private set; }

    public static SessionGrammarItem Create(int liveSessionId, int classId, int grammarLessonId, int pinnedByUserId)
    {
        if (grammarLessonId <= 0)
            throw new DomainException("Grammar lesson is required.");
        var item = new SessionGrammarItem
        {
            LiveSessionId = liveSessionId,
            ClassId = classId,
            GrammarLessonId = grammarLessonId,
            PinnedByUserId = pinnedByUserId
        };
        item.MarkCreated(pinnedByUserId);
        return item;
    }
}

/// <summary>A grammar lesson in a student's "My grammar" list: pinned in a class they attended, or saved by them.</summary>
public class StudentGrammarLesson : BaseEntity
{
    private StudentGrammarLesson() { }

    public int UserId { get; private set; }
    public User User { get; private set; } = null!;
    public int GrammarLessonId { get; private set; }
    public GrammarLesson GrammarLesson { get; private set; } = null!;
    public int? SourceSessionId { get; private set; }

    public static StudentGrammarLesson Create(int userId, int grammarLessonId, int? sourceSessionId = null)
    {
        if (userId <= 0)
            throw new DomainException("User is required.");
        if (grammarLessonId <= 0)
            throw new DomainException("Grammar lesson is required.");
        var item = new StudentGrammarLesson
        {
            UserId = userId,
            GrammarLessonId = grammarLessonId,
            SourceSessionId = sourceSessionId
        };
        item.MarkCreated(userId);
        return item;
    }
}

/// <summary>
/// A word in a student's personal word bank, reviewed as a flashcard with a five-box Leitner schedule
/// (box 1 = tomorrow … box 5 = in a month). "Again" sends the card back to box 1.
/// </summary>
public class StudentWord : BaseEntity
{
    public const int MaxBox = 5;
    private static readonly int[] BoxDays = [0, 1, 3, 7, 14, 30];

    private StudentWord() { }

    public int UserId { get; private set; }
    public User User { get; private set; } = null!;
    public string Word { get; private set; } = string.Empty;
    public int LanguageId { get; private set; } = ContentLanguage.EnglishId;
    /// <summary>Lower-cased word used for de-duplication.</summary>
    public string NormalizedWord { get; private set; } = string.Empty;
    public string? Ipa { get; private set; }
    public string? Meaning { get; private set; }
    public string? Example { get; private set; }
    public int? SourceSessionId { get; private set; }
    public int? SourceVocabularyItemId { get; private set; }
    public int Box { get; private set; } = 1;
    public DateTime DueAt { get; private set; }
    public int ReviewCount { get; private set; }
    public DateTime? LastReviewedAt { get; private set; }

    public static StudentWord Create(
        int userId,
        string word,
        string? ipa,
        string? meaning,
        string? example,
        int? sourceSessionId = null,
        int? sourceVocabularyItemId = null,
        int languageId = ContentLanguage.EnglishId)
    {
        if (userId <= 0)
            throw new DomainException("User is required.");
        var text = WordText.Required(word, SessionVocabularyItem.WordMaxLength, "Word");
        var item = new StudentWord
        {
            UserId = userId,
            Word = text,
            NormalizedWord = Normalize(text),
            LanguageId = languageId,
            Ipa = WordText.Optional(ipa, SessionVocabularyItem.IpaMaxLength, "IPA"),
            Meaning = WordText.Optional(meaning, SessionVocabularyItem.MeaningMaxLength, "Meaning"),
            Example = WordText.Optional(example, SessionVocabularyItem.ExampleMaxLength, "Example"),
            SourceSessionId = sourceSessionId,
            SourceVocabularyItemId = sourceVocabularyItemId,
            Box = 1,
            DueAt = DateTime.UtcNow
        };
        item.MarkCreated(userId);
        return item;
    }

    public static string Normalize(string word) => word.Trim().ToLowerInvariant();

    /// <summary>Fill in details the existing card is missing (re-saving a pinned word never loses progress).</summary>
    public void MergeDetails(string? ipa, string? meaning, string? example)
    {
        Ipa ??= WordText.Optional(ipa, SessionVocabularyItem.IpaMaxLength, "IPA");
        Meaning ??= WordText.Optional(meaning, SessionVocabularyItem.MeaningMaxLength, "Meaning");
        Example ??= WordText.Optional(example, SessionVocabularyItem.ExampleMaxLength, "Example");
        MarkUpdated(UserId);
    }

    public void Edit(string? meaning, string? example, string? ipa)
    {
        Meaning = WordText.Optional(meaning, SessionVocabularyItem.MeaningMaxLength, "Meaning");
        Example = WordText.Optional(example, SessionVocabularyItem.ExampleMaxLength, "Example");
        Ipa = WordText.Optional(ipa, SessionVocabularyItem.IpaMaxLength, "IPA");
        MarkUpdated(UserId);
    }

    /// <summary>Apply one flashcard review: again → box 1 (due now), hard → same box, easy → next box.</summary>
    public void Review(WordReviewResult result, DateTime? nowUtc = null)
    {
        var now = nowUtc ?? DateTime.UtcNow;
        Box = result switch
        {
            WordReviewResult.Again => 1,
            WordReviewResult.Hard => Math.Max(1, Box),
            WordReviewResult.Easy => Math.Min(MaxBox, Box + 1),
            _ => throw new DomainException("Unknown review result.")
        };
        DueAt = result == WordReviewResult.Again ? now.AddMinutes(10) : now.AddDays(BoxDays[Box]);
        ReviewCount++;
        LastReviewedAt = now;
        MarkUpdated(UserId);
    }

    public bool IsDue(DateTime nowUtc) => DueAt <= nowUtc;
}

public enum WordReviewResult
{
    Again = 0,
    Hard = 1,
    Easy = 2
}

/// <summary>One-tap rating a participant leaves on the after-class summary.</summary>
public class SessionFeedback : BaseEntity
{
    public const int TagsMaxLength = 300;
    public const int CommentMaxLength = 1000;

    private SessionFeedback() { }

    public int LiveSessionId { get; private set; }
    public LiveSession LiveSession { get; private set; } = null!;
    public int UserId { get; private set; }
    public User User { get; private set; } = null!;
    public int Rating { get; private set; }
    /// <summary>Comma-separated quick tags (e.g. "av-good,groups-useful").</summary>
    public string? Tags { get; private set; }
    public string? Comment { get; private set; }

    public static SessionFeedback Create(int liveSessionId, int userId, int rating, IEnumerable<string>? tags, string? comment)
    {
        var feedback = new SessionFeedback { LiveSessionId = liveSessionId, UserId = userId };
        feedback.Apply(rating, tags, comment);
        feedback.MarkCreated(userId);
        return feedback;
    }

    public void Update(int rating, IEnumerable<string>? tags, string? comment)
    {
        Apply(rating, tags, comment);
        MarkUpdated(UserId);
    }

    public IReadOnlyList<string> TagList =>
        string.IsNullOrWhiteSpace(Tags) ? [] : Tags.Split(',', StringSplitOptions.RemoveEmptyEntries);

    private void Apply(int rating, IEnumerable<string>? tags, string? comment)
    {
        if (rating is < 1 or > 5)
            throw new DomainException("Rating must be between 1 and 5.");
        var cleaned = (tags ?? [])
            .Select(t => t.Trim().ToLowerInvariant())
            .Where(t => t.Length is > 0 and <= 40 && t.All(c => char.IsLetterOrDigit(c) || c == '-'))
            .Distinct()
            .Take(8)
            .ToList();
        var joined = string.Join(',', cleaned);
        if (joined.Length > TagsMaxLength)
            throw new DomainException("Too many tags.");
        Rating = rating;
        Tags = joined.Length == 0 ? null : joined;
        Comment = WordText.Optional(comment, CommentMaxLength, "Comment");
    }
}

/// <summary>A student ticked a learning-path item as done.</summary>
public class ModuleItemCompletion : BaseEntity
{
    private ModuleItemCompletion() { }

    public int ModuleItemId { get; private set; }
    public ClassModuleItem ModuleItem { get; private set; } = null!;
    public int UserId { get; private set; }
    public User User { get; private set; } = null!;
    public DateTime CompletedAt { get; private set; }

    public static ModuleItemCompletion Create(int moduleItemId, int userId)
    {
        if (moduleItemId <= 0 || userId <= 0)
            throw new DomainException("Module item and user are required.");
        var completion = new ModuleItemCompletion
        {
            ModuleItemId = moduleItemId,
            UserId = userId,
            CompletedAt = DateTime.UtcNow
        };
        completion.MarkCreated(userId);
        return completion;
    }
}

/// <summary>Inline multiple-choice check at the end of a public grammar lesson (instant feedback, no login).</summary>
public class GrammarPracticeQuestion : BaseEntity
{
    public const int PromptMaxLength = 400;
    public const int OptionMaxLength = 120;
    public const int ExplanationMaxLength = 600;
    public const int MinOptions = 2;
    public const int MaxOptions = 5;

    private GrammarPracticeQuestion() { }

    public int GrammarLessonId { get; private set; }
    public GrammarLesson GrammarLesson { get; private set; } = null!;
    public int SortOrder { get; private set; }
    public string Prompt { get; private set; } = string.Empty;
    /// <summary>Options separated by a newline.</summary>
    public string Options { get; private set; } = string.Empty;
    public int CorrectIndex { get; private set; }
    public string? Explanation { get; private set; }

    public IReadOnlyList<string> OptionList => Options.Split('\n');

    public static GrammarPracticeQuestion Create(
        int grammarLessonId,
        int sortOrder,
        string prompt,
        IReadOnlyList<string> options,
        int correctIndex,
        string? explanation,
        int? currentUserId = null)
    {
        var cleaned = (options ?? [])
            .Select(o => (o ?? string.Empty).Replace('\n', ' ').Trim())
            .Where(o => o.Length > 0)
            .ToList();
        if (cleaned.Count is < MinOptions or > MaxOptions)
            throw new DomainException($"A practice question needs {MinOptions}–{MaxOptions} options.");
        if (cleaned.Any(o => o.Length > OptionMaxLength))
            throw new DomainException($"Options must be at most {OptionMaxLength} characters.");
        if (correctIndex < 0 || correctIndex >= cleaned.Count)
            throw new DomainException("Choose the correct option.");

        var question = new GrammarPracticeQuestion
        {
            GrammarLessonId = grammarLessonId,
            SortOrder = sortOrder,
            Prompt = WordText.Required(prompt, PromptMaxLength, "Question"),
            Options = string.Join('\n', cleaned),
            CorrectIndex = correctIndex,
            Explanation = WordText.Optional(explanation, ExplanationMaxLength, "Explanation")
        };
        question.MarkCreated(currentUserId);
        return question;
    }
}

internal static class WordText
{
    public static string Required(string? value, int max, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new DomainException($"{field} is required.");
        var trimmed = value.Trim();
        if (trimmed.Length > max)
            throw new DomainException($"{field} must be at most {max} characters.");
        return trimmed;
    }

    public static string? Optional(string? value, int max, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        var trimmed = value.Trim();
        if (trimmed.Length > max)
            throw new DomainException($"{field} must be at most {max} characters.");
        return trimmed;
    }
}
