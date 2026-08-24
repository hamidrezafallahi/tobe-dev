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

public class CreateQuestionBankItemCommandHandler(IUnitOfWork db)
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


