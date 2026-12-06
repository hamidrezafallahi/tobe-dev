using System.Text.Json;
using LanguageInstitute.Domain.Common;

namespace LanguageInstitute.Domain.Entities;

public enum SurveyQuestionKind { Text, Choice, Rating, Score }

public sealed record SurveyQuestionSnapshot(int Id, string Prompt, SurveyQuestionKind Kind, string[] Options)
{
    public int Maximum => Kind switch { SurveyQuestionKind.Choice => Options.Length, SurveyQuestionKind.Rating => 5, _ => 10 };
}

public sealed record SurveyAnswer(int QuestionId, string? Text, int? Value);

public sealed class SurveyQuestion : BaseEntity
{
    private SurveyQuestion() { }
    public string Prompt { get; private set; } = null!;
    public SurveyQuestionKind Kind { get; private set; }
    public string OptionsJson { get; private set; } = "[]";

    public static SurveyQuestion Create(string prompt, SurveyQuestionKind kind, string[]? options, int actor)
    {
        prompt = prompt?.Trim() ?? "";
        var choices = (options ?? []).Select(option => option?.Trim() ?? "").ToArray();
        if (prompt.Length is < 1 or > 1000)
            throw new DomainException("The survey question must be between 1 and 1000 characters.");
        if (!Enum.IsDefined(kind) || (kind == SurveyQuestionKind.Choice &&
            (choices.Length != 4 || choices.Any(option => option.Length is < 1 or > 300) ||
             choices.Distinct(StringComparer.OrdinalIgnoreCase).Count() != 4)))
            throw new DomainException("A multiple-choice survey question requires four distinct options.");
        var question = new SurveyQuestion
        {
            Prompt = prompt, Kind = kind,
            OptionsJson = JsonSerializer.Serialize(kind == SurveyQuestionKind.Choice ? choices : [])
        };
        question.MarkCreated(actor);
        return question;
    }

    public SurveyQuestionSnapshot Snapshot() => new(Id, Prompt, Kind, JsonSerializer.Deserialize<string[]>(OptionsJson)!);
}

public sealed class MidcourseSurvey : BaseEntity
{
    private MidcourseSurvey() { }
    public int ClassId { get; private set; }
    public bool Required { get; private set; }
    public DateTime? OpenedAtUtc { get; private set; }
    public string QuestionsJson { get; private set; } = "[]";

    public static MidcourseSurvey Create(int classId, int actor)
    {
        var survey = new MidcourseSurvey { ClassId = classId };
        survey.MarkCreated(actor);
        return survey;
    }

    public IReadOnlyList<SurveyQuestionSnapshot> Questions() =>
        JsonSerializer.Deserialize<SurveyQuestionSnapshot[]>(QuestionsJson)!;

    public void Configure(IReadOnlyList<SurveyQuestionSnapshot> questions, bool required, int actor)
    {
        if (OpenedAtUtc is not null && !Questions().Select(q => q.Id).SequenceEqual(questions.Select(q => q.Id)))
            throw new DomainException("Survey questions cannot change after the survey opens.");
        if (questions.Count == 0)
            throw new DomainException("Select at least one survey question.");
        if (OpenedAtUtc is null)
            QuestionsJson = JsonSerializer.Serialize(questions);
        Required = required;
        MarkUpdated(actor);
    }

    public void Open(DateTime now) => OpenedAtUtc ??= now;

    public SurveySubmission Submit(int studentId, IReadOnlyList<SurveyAnswer> answers)
    {
        var questions = Questions();
        if (answers.Count != questions.Count || answers.Any(a => a is null) ||
            answers.Select(a => a.QuestionId).Distinct().Count() != answers.Count)
            throw new DomainException("Answer each survey question once.");
        var byQuestion = answers.ToDictionary(answer => answer.QuestionId);
        var normalized = new List<SurveyAnswer>();
        foreach (var question in questions)
        {
            if (!byQuestion.TryGetValue(question.Id, out var answer))
                throw new DomainException("Answer each survey question once.");
            if (question.Kind == SurveyQuestionKind.Text)
            {
                var text = answer.Text?.Trim() ?? "";
                if (text.Length is < 1 or > 4000)
                    throw new DomainException("A written survey answer must be between 1 and 4000 characters.");
                normalized.Add(new(question.Id, text, null));
            }
            else
            {
                if (answer.Value is not int value || value < 1 || value > question.Maximum)
                    throw new DomainException("Select a valid survey answer.");
                normalized.Add(new(question.Id, null, value));
            }
        }
        return SurveySubmission.Create(Id, studentId, normalized);
    }
}

public sealed class SurveySubmission : BaseEntity
{
    private SurveySubmission() { }
    public int SurveyId { get; private set; }
    public int StudentId { get; private set; }
    public User Student { get; private set; } = null!;
    public string AnswersJson { get; private set; } = "[]";

    internal static SurveySubmission Create(int surveyId, int studentId, IReadOnlyList<SurveyAnswer> answers)
    {
        var submission = new SurveySubmission
        {
            SurveyId = surveyId, StudentId = studentId, AnswersJson = JsonSerializer.Serialize(answers)
        };
        submission.MarkCreated(studentId);
        return submission;
    }

    public IReadOnlyList<SurveyAnswer> Answers() => JsonSerializer.Deserialize<SurveyAnswer[]>(AnswersJson)!;
}
