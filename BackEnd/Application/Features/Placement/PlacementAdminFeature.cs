using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Placement;

// Staff manage the placement tests: title, publish switch, questions with their choices and order.
// Questions and choices are soft-deleted, so finished attempts keep pointing at what the student saw.

public record PlacementAdminTestDto(
    int Id,
    string Title,
    bool IsPublished,
    int QuestionCount,
    int AttemptCount,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

public record PlacementAdminChoiceDto(int Id, string Text, bool IsCorrect, int SortOrder);

public record PlacementAdminQuestionDto(int Id, string Prompt, int SortOrder, List<PlacementAdminChoiceDto> Choices);

public record PlacementAdminTestDetailDto(
    int Id,
    string Title,
    bool IsPublished,
    int AttemptCount,
    List<PlacementAdminQuestionDto> Questions);

public record PlacementChoiceInput(string Text, bool IsCorrect);

public record PlacementQuestionInput(string Prompt, List<PlacementChoiceInput>? Choices);

public record GetPlacementTestsForAdminQuery : IRequest<ServiceResult<List<PlacementAdminTestDto>>>;

public record GetPlacementTestForAdminQuery(int TestId) : IRequest<ServiceResult<PlacementAdminTestDetailDto>>;

public record CreatePlacementTestCommand(string Title, int CurrentUserId) : IRequest<ServiceResult<PlacementAdminTestDetailDto>>;

public record UpdatePlacementTestCommand(int TestId, string Title, bool IsPublished, int CurrentUserId)
    : IRequest<ServiceResult<PlacementAdminTestDetailDto>>;

public record DeletePlacementTestCommand(int TestId, int CurrentUserId) : IRequest<ServiceResult<object>>;

public record AddPlacementQuestionCommand(int TestId, PlacementQuestionInput Question, int CurrentUserId)
    : IRequest<ServiceResult<PlacementAdminTestDetailDto>>;

public record UpdatePlacementQuestionCommand(int QuestionId, PlacementQuestionInput Question, int CurrentUserId)
    : IRequest<ServiceResult<PlacementAdminTestDetailDto>>;

public record DeletePlacementQuestionCommand(int QuestionId, int CurrentUserId)
    : IRequest<ServiceResult<PlacementAdminTestDetailDto>>;

public record ReorderPlacementQuestionsCommand(int TestId, List<int> QuestionIds, int CurrentUserId)
    : IRequest<ServiceResult<PlacementAdminTestDetailDto>>;

internal static class PlacementAdmin
{
    private static DateTime Utc(DateTime v) => DateTime.SpecifyKind(v, DateTimeKind.Utc);

    public static Task<PlacementTest?> LoadAsync(IUnitOfWork db, int testId, CancellationToken ct) =>
        db.PlacementTests
            .Include(t => t.Questions).ThenInclude(q => q.Choices)
            .FirstOrDefaultAsync(t => t.Id == testId, ct);

    public static List<PlacementQuestion> Active(PlacementTest test) =>
        test.Questions.Where(q => !q.IsDeleted).OrderBy(q => q.SortOrder).ThenBy(q => q.Id).ToList();

    public static IReadOnlyList<(string Text, bool IsCorrect)> Choices(PlacementQuestionInput input) =>
        (input.Choices ?? []).Select(c => (c.Text ?? string.Empty, c.IsCorrect)).ToList();

    public static async Task<PlacementAdminTestDetailDto> DetailAsync(IUnitOfWork db, PlacementTest test, CancellationToken ct)
    {
        var attempts = await db.PlacementAttempts.CountAsync(a => a.TestId == test.Id, ct);
        var questions = Active(test).Select(q => new PlacementAdminQuestionDto(
            q.Id, q.Prompt, q.SortOrder,
            q.Choices.Where(c => !c.IsDeleted).OrderBy(c => c.SortOrder).ThenBy(c => c.Id)
                .Select(c => new PlacementAdminChoiceDto(c.Id, c.Text, c.IsCorrect, c.SortOrder)).ToList())).ToList();
        return new PlacementAdminTestDetailDto(test.Id, test.Title, test.IsPublished, attempts, questions);
    }

    /// <summary>Numbers the active questions 1..n in their current order.</summary>
    public static void Renumber(PlacementTest test, int userId)
    {
        var i = 1;
        foreach (var q in Active(test))
            q.MoveTo(i++, userId);
    }

    public static ServiceResult<PlacementAdminTestDetailDto> Fail(DomainException ex) =>
        ServiceResult<PlacementAdminTestDetailDto>.Failed(ex.Message);

    public static PlacementAdminTestDto Row(PlacementTest t, int questions, int attempts) =>
        new(t.Id, t.Title, t.IsPublished, questions, attempts, Utc(t.CreatedAt), t.UpdatedAt is null ? null : Utc(t.UpdatedAt.Value));
}

public class GetPlacementTestsForAdminQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetPlacementTestsForAdminQuery, ServiceResult<List<PlacementAdminTestDto>>>
{
    public async Task<ServiceResult<List<PlacementAdminTestDto>>> Handle(GetPlacementTestsForAdminQuery request, CancellationToken ct)
    {
        var rows = await db.PlacementTests
            .OrderByDescending(t => t.IsPublished).ThenByDescending(t => t.Id)
            .Select(t => new
            {
                Test = t,
                Questions = t.Questions.Count(q => !q.IsDeleted),
                Attempts = db.PlacementAttempts.Count(a => a.TestId == t.Id),
            })
            .ToListAsync(ct);
        return ServiceResult<List<PlacementAdminTestDto>>.Ok(
            rows.Select(r => PlacementAdmin.Row(r.Test, r.Questions, r.Attempts)).ToList());
    }
}

public class GetPlacementTestForAdminQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetPlacementTestForAdminQuery, ServiceResult<PlacementAdminTestDetailDto>>
{
    public async Task<ServiceResult<PlacementAdminTestDetailDto>> Handle(GetPlacementTestForAdminQuery request, CancellationToken ct)
    {
        var test = await PlacementAdmin.LoadAsync(db, request.TestId, ct);
        return test is null
            ? ServiceResult<PlacementAdminTestDetailDto>.NotFound("Placement test not found.")
            : ServiceResult<PlacementAdminTestDetailDto>.Ok(await PlacementAdmin.DetailAsync(db, test, ct));
    }
}

public class CreatePlacementTestCommandHandler(IUnitOfWork db)
    : IRequestHandler<CreatePlacementTestCommand, ServiceResult<PlacementAdminTestDetailDto>>
{
    public async Task<ServiceResult<PlacementAdminTestDetailDto>> Handle(CreatePlacementTestCommand request, CancellationToken ct)
    {
        PlacementTest test;
        try
        {
            test = PlacementTest.Create(request.Title, isPublished: false, request.CurrentUserId);
            test.Update(request.Title, false, 0, request.CurrentUserId);
        }
        catch (DomainException ex) { return PlacementAdmin.Fail(ex); }

        db.PlacementTests.Add(test);
        await db.SaveChangesAsync(ct);
        return ServiceResult<PlacementAdminTestDetailDto>.Ok(await PlacementAdmin.DetailAsync(db, test, ct));
    }
}

public class UpdatePlacementTestCommandHandler(IUnitOfWork db)
    : IRequestHandler<UpdatePlacementTestCommand, ServiceResult<PlacementAdminTestDetailDto>>
{
    public async Task<ServiceResult<PlacementAdminTestDetailDto>> Handle(UpdatePlacementTestCommand request, CancellationToken ct)
    {
        var test = await PlacementAdmin.LoadAsync(db, request.TestId, ct);
        if (test is null)
            return ServiceResult<PlacementAdminTestDetailDto>.NotFound("Placement test not found.");
        try
        {
            test.Update(request.Title, request.IsPublished, PlacementAdmin.Active(test).Count, request.CurrentUserId);
        }
        catch (DomainException ex) { return PlacementAdmin.Fail(ex); }

        await db.SaveChangesAsync(ct);
        return ServiceResult<PlacementAdminTestDetailDto>.Ok(await PlacementAdmin.DetailAsync(db, test, ct));
    }
}

public class DeletePlacementTestCommandHandler(IUnitOfWork db)
    : IRequestHandler<DeletePlacementTestCommand, ServiceResult<object>>
{
    public async Task<ServiceResult<object>> Handle(DeletePlacementTestCommand request, CancellationToken ct)
    {
        var test = await db.PlacementTests.FirstOrDefaultAsync(t => t.Id == request.TestId, ct);
        if (test is null)
            return ServiceResult<object>.NotFound("Placement test not found.");
        // Soft delete: finished attempts (and their results on student profiles) keep their test.
        test.Delete(request.CurrentUserId);
        await db.SaveChangesAsync(ct);
        return ServiceResult<object>.Ok(new { deleted = true });
    }
}

public class AddPlacementQuestionCommandHandler(IUnitOfWork db)
    : IRequestHandler<AddPlacementQuestionCommand, ServiceResult<PlacementAdminTestDetailDto>>
{
    public async Task<ServiceResult<PlacementAdminTestDetailDto>> Handle(AddPlacementQuestionCommand request, CancellationToken ct)
    {
        var test = await PlacementAdmin.LoadAsync(db, request.TestId, ct);
        if (test is null)
            return ServiceResult<PlacementAdminTestDetailDto>.NotFound("Placement test not found.");

        var active = PlacementAdmin.Active(test);
        if (active.Count >= PlacementTest.MaxQuestions)
            return ServiceResult<PlacementAdminTestDetailDto>.Failed($"A placement test can have at most {PlacementTest.MaxQuestions} questions.");

        var choices = PlacementAdmin.Choices(request.Question);
        try
        {
            PlacementQuestion.Validate(request.Question.Prompt ?? string.Empty, choices);
            var question = test.AddQuestion(request.Question.Prompt!, (active.LastOrDefault()?.SortOrder ?? 0) + 1, request.CurrentUserId);
            for (var i = 0; i < choices.Count; i++)
                question.AddChoice(choices[i].Text, choices[i].IsCorrect, i + 1, request.CurrentUserId);
        }
        catch (DomainException ex) { return PlacementAdmin.Fail(ex); }

        await db.SaveChangesAsync(ct);
        return ServiceResult<PlacementAdminTestDetailDto>.Ok(await PlacementAdmin.DetailAsync(db, test, ct));
    }
}

public class UpdatePlacementQuestionCommandHandler(IUnitOfWork db)
    : IRequestHandler<UpdatePlacementQuestionCommand, ServiceResult<PlacementAdminTestDetailDto>>
{
    public async Task<ServiceResult<PlacementAdminTestDetailDto>> Handle(UpdatePlacementQuestionCommand request, CancellationToken ct)
    {
        var testId = await db.PlacementQuestions.Where(q => q.Id == request.QuestionId).Select(q => (int?)q.TestId)
            .FirstOrDefaultAsync(ct);
        var test = testId is null ? null : await PlacementAdmin.LoadAsync(db, testId.Value, ct);
        var question = test?.Questions.FirstOrDefault(q => q.Id == request.QuestionId && !q.IsDeleted);
        if (test is null || question is null)
            return ServiceResult<PlacementAdminTestDetailDto>.NotFound("Question not found.");
        try
        {
            question.Edit(request.Question.Prompt ?? string.Empty, PlacementAdmin.Choices(request.Question), request.CurrentUserId);
        }
        catch (DomainException ex) { return PlacementAdmin.Fail(ex); }

        await db.SaveChangesAsync(ct);
        return ServiceResult<PlacementAdminTestDetailDto>.Ok(await PlacementAdmin.DetailAsync(db, test, ct));
    }
}

public class DeletePlacementQuestionCommandHandler(IUnitOfWork db)
    : IRequestHandler<DeletePlacementQuestionCommand, ServiceResult<PlacementAdminTestDetailDto>>
{
    public async Task<ServiceResult<PlacementAdminTestDetailDto>> Handle(DeletePlacementQuestionCommand request, CancellationToken ct)
    {
        var testId = await db.PlacementQuestions.Where(q => q.Id == request.QuestionId).Select(q => (int?)q.TestId)
            .FirstOrDefaultAsync(ct);
        var test = testId is null ? null : await PlacementAdmin.LoadAsync(db, testId.Value, ct);
        var question = test?.Questions.FirstOrDefault(q => q.Id == request.QuestionId && !q.IsDeleted);
        if (test is null || question is null)
            return ServiceResult<PlacementAdminTestDetailDto>.NotFound("Question not found.");
        if (test.IsPublished && PlacementAdmin.Active(test).Count == 1)
            return ServiceResult<PlacementAdminTestDetailDto>.Failed("A published test needs at least one question; unpublish it first.");

        question.Delete(request.CurrentUserId);
        PlacementAdmin.Renumber(test, request.CurrentUserId);
        await db.SaveChangesAsync(ct);
        return ServiceResult<PlacementAdminTestDetailDto>.Ok(await PlacementAdmin.DetailAsync(db, test, ct));
    }
}

public class ReorderPlacementQuestionsCommandHandler(IUnitOfWork db)
    : IRequestHandler<ReorderPlacementQuestionsCommand, ServiceResult<PlacementAdminTestDetailDto>>
{
    public async Task<ServiceResult<PlacementAdminTestDetailDto>> Handle(ReorderPlacementQuestionsCommand request, CancellationToken ct)
    {
        var test = await PlacementAdmin.LoadAsync(db, request.TestId, ct);
        if (test is null)
            return ServiceResult<PlacementAdminTestDetailDto>.NotFound("Placement test not found.");

        var active = PlacementAdmin.Active(test);
        var ids = request.QuestionIds ?? [];
        if (ids.Count != active.Count || ids.Distinct().Count() != ids.Count || active.Any(q => !ids.Contains(q.Id)))
            return ServiceResult<PlacementAdminTestDetailDto>.Failed("Send every question of the test exactly once.");

        for (var i = 0; i < ids.Count; i++)
            active.First(q => q.Id == ids[i]).MoveTo(i + 1, request.CurrentUserId);
        await db.SaveChangesAsync(ct);
        return ServiceResult<PlacementAdminTestDetailDto>.Ok(await PlacementAdmin.DetailAsync(db, test, ct));
    }
}
