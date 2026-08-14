using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.QuestionBank;

public record GetQuestionBankQuery(string? LevelCode)
    : IRequest<ServiceResult<List<QuestionBankItemDto>>>;

public class GetQuestionBankQueryHandler(IAppDbContext db)
    : IRequestHandler<GetQuestionBankQuery, ServiceResult<List<QuestionBankItemDto>>>
{
    public async Task<ServiceResult<List<QuestionBankItemDto>>> Handle(
        GetQuestionBankQuery request,
        CancellationToken cancellationToken)
    {
        string? level = null;
        if (!string.IsNullOrWhiteSpace(request.LevelCode))
        {
            try
            {
                level = CefrLevels.Normalize(request.LevelCode);
            }
            catch (DomainException ex)
            {
                return ServiceResult<List<QuestionBankItemDto>>.Failed(ex.Message);
            }
        }

        var query = db.QuestionBankItems.Include(i => i.Choices).AsQueryable();
        if (level is not null)
            query = query.Where(i => i.LevelCode == level);

        var items = await query
            .OrderBy(i => i.LevelCode)
            .ThenBy(i => i.Id)
            .ToListAsync(cancellationToken);

        return ServiceResult<List<QuestionBankItemDto>>.Ok(items.Select(QuestionBankMap.ToDto).ToList());
    }
}

public record CreateQuestionBankChoiceInput(string Text, bool IsCorrect, int SortOrder);

public record CreateQuestionBankItemCommand(
    string Prompt,
    QuizQuestionType Type,
    string LevelCode,
    IReadOnlyList<CreateQuestionBankChoiceInput> Choices,
    int CurrentUserId)
    : IRequest<ServiceResult<QuestionBankItemDto>>;

public class CreateQuestionBankItemCommandValidator : AbstractValidator<CreateQuestionBankItemCommand>
{
    public CreateQuestionBankItemCommandValidator()
    {
        RuleFor(x => x.CurrentUserId).GreaterThan(0);
        RuleFor(x => x.Prompt).NotEmpty().MaximumLength(QuestionBankItem.PromptMaxLength);
        RuleFor(x => x.LevelCode).NotEmpty();
        RuleFor(x => x.Choices).NotNull().NotEmpty();
    }
}

public class CreateQuestionBankItemCommandHandler(IAppDbContext db)
    : IRequestHandler<CreateQuestionBankItemCommand, ServiceResult<QuestionBankItemDto>>
{
    public async Task<ServiceResult<QuestionBankItemDto>> Handle(
        CreateQuestionBankItemCommand request,
        CancellationToken cancellationToken)
    {
        QuestionBankItem item;
        try
        {
            item = QuestionBankItem.Create(
                request.Prompt,
                request.Type,
                request.LevelCode,
                request.CurrentUserId,
                request.CurrentUserId);
            foreach (var c in (request.Choices ?? []).OrderBy(x => x.SortOrder))
                item.AddChoice(c.Text, c.IsCorrect, c.SortOrder, request.CurrentUserId);
            item.EnsureValidChoices();
        }
        catch (DomainException ex)
        {
            return ServiceResult<QuestionBankItemDto>.Failed(ex.Message);
        }

        db.QuestionBankItems.Add(item);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<QuestionBankItemDto>.Ok(QuestionBankMap.ToDto(item));
    }
}

internal static class QuestionBankMap
{
    public static QuestionBankItemDto ToDto(QuestionBankItem item) => new(
        item.Id,
        item.Prompt,
        item.Type,
        item.LevelCode,
        item.CreatedByUserId,
        item.Choices
            .Where(c => !c.IsDeleted)
            .OrderBy(c => c.SortOrder)
            .Select(c => new QuestionBankChoiceDto(c.Id, c.Text, c.SortOrder, c.IsCorrect))
            .ToList());
}
