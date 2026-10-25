using LanguageInstitute.Domain.Common;

namespace LanguageInstitute.Domain.Entities;

/// <summary>
/// Public site — a frequently asked question shown on /faq and previewed on the home page.
/// <see cref="BaseEntity.IsActive"/> is "published"; drafts never reach the site.
/// </summary>
public class Faq : BaseEntity
{
    public const int QuestionMaxLength = 500;
    public const int AnswerMaxLength = 4000;

    private Faq() { }

    public string Question { get; private set; } = string.Empty;
    public string Answer { get; private set; } = string.Empty;

    /// <summary>Display order; smaller numbers come first.</summary>
    public int DisplayOrder { get; private set; }

    public static Faq Create(string question, string answer, int displayOrder, int? currentUserId)
    {
        var faq = new Faq
        {
            Question = Required(question, QuestionMaxLength, "متن پرسش"),
            Answer = Required(answer, AnswerMaxLength, "متن پاسخ"),
            DisplayOrder = displayOrder
        };
        faq.MarkCreated(currentUserId);
        return faq;
    }

    /// <summary>Only the values that were sent change.</summary>
    public void Update(string? question, string? answer, int? displayOrder, int currentUserId)
    {
        if (!string.IsNullOrWhiteSpace(question))
            Question = Required(question, QuestionMaxLength, "متن پرسش");
        if (!string.IsNullOrWhiteSpace(answer))
            Answer = Required(answer, AnswerMaxLength, "متن پاسخ");
        if (displayOrder.HasValue)
            DisplayOrder = displayOrder.Value;
        MarkUpdated(currentUserId);
    }

    public void MoveTo(int displayOrder, int currentUserId)
    {
        if (DisplayOrder == displayOrder)
            return;
        DisplayOrder = displayOrder;
        MarkUpdated(currentUserId);
    }

    private static string Required(string? value, int max, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new DomainException($"{field} الزامی است.");
        var trimmed = value.Trim();
        if (trimmed.Length > max)
            throw new DomainException($"{field} حداکثر {max} نویسه است.");
        return trimmed;
    }
}
