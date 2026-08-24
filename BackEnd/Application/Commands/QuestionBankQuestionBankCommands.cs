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

public record CreateQuestionBankItemCommand(
    string Prompt,
    QuizQuestionType Type,
    string LevelCode,
    IReadOnlyList<CreateQuestionBankChoiceInput> Choices,
    int CurrentUserId)
    : IRequest<ServiceResult<QuestionBankItemDto>>;

