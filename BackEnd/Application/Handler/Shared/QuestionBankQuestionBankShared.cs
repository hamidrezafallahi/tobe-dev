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

public record CreateQuestionBankChoiceInput(string Text, bool IsCorrect, int SortOrder);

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

