using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.QuestionBank;

/// <summary>Edit / remove a bank question (author or staff). Class quizzes keep their own copies.</summary>
public record UpdateQuestionBankItemCommand(
    int Id,
    string Prompt,
    QuizQuestionType Type,
    string LevelCode,
    IReadOnlyList<CreateQuestionBankChoiceInput> Choices,
    int CurrentUserId)
    : IRequest<ServiceResult<QuestionBankItemDto>>;

public record DeleteQuestionBankItemCommand(int Id, int CurrentUserId) : IRequest<ServiceResult<object>>;

internal static class QuestionBankAuth
{
    public static async Task<string?> CanEditAsync(IUnitOfWork db, QuestionBankItem item, int userId, CancellationToken ct)
    {
        if (item.CreatedByUserId == userId)
            return null;
        var role = await db.Users.Where(u => u.Id == userId).Select(u => u.Role.Name).FirstOrDefaultAsync(ct);
        return role is not null && RoleNames.AdminRoles.Contains(role, StringComparer.OrdinalIgnoreCase)
            ? null
            : "Only the author or staff can change this question.";
    }
}

public class UpdateQuestionBankItemCommandHandler(IUnitOfWork db)
    : IRequestHandler<UpdateQuestionBankItemCommand, ServiceResult<QuestionBankItemDto>>
{
    public async Task<ServiceResult<QuestionBankItemDto>> Handle(UpdateQuestionBankItemCommand request, CancellationToken cancellationToken)
    {
        var item = await db.QuestionBankItems.Include(i => i.Choices).FirstOrDefaultAsync(i => i.Id == request.Id, cancellationToken);
        if (item is null)
            return ServiceResult<QuestionBankItemDto>.NotFound("Question not found.");
        var authError = await QuestionBankAuth.CanEditAsync(db, item, request.CurrentUserId, cancellationToken);
        if (authError is not null)
            return ServiceResult<QuestionBankItemDto>.Forbidden(authError);
        try
        {
            item.Update(request.Prompt, request.Type, request.LevelCode, request.CurrentUserId);
            foreach (var c in (request.Choices ?? []).OrderBy(x => x.SortOrder))
                item.AddChoice(c.Text, c.IsCorrect, c.SortOrder, request.CurrentUserId);
            item.EnsureValidChoices();
        }
        catch (DomainException ex)
        {
            return ServiceResult<QuestionBankItemDto>.Failed(ex.Message);
        }
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<QuestionBankItemDto>.Ok(QuestionBankMap.ToDto(item));
    }
}

public class DeleteQuestionBankItemCommandHandler(IUnitOfWork db)
    : IRequestHandler<DeleteQuestionBankItemCommand, ServiceResult<object>>
{
    public async Task<ServiceResult<object>> Handle(DeleteQuestionBankItemCommand request, CancellationToken cancellationToken)
    {
        var item = await db.QuestionBankItems.Include(i => i.Choices).FirstOrDefaultAsync(i => i.Id == request.Id, cancellationToken);
        if (item is null)
            return ServiceResult<object>.NotFound("Question not found.");
        var authError = await QuestionBankAuth.CanEditAsync(db, item, request.CurrentUserId, cancellationToken);
        if (authError is not null)
            return ServiceResult<object>.Forbidden(authError);
        foreach (var c in item.Choices.Where(c => !c.IsDeleted))
            c.Delete(request.CurrentUserId);
        item.Delete(request.CurrentUserId);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<object>.Ok(new { id = item.Id });
    }
}
