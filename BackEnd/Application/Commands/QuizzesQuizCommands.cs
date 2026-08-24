using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Quizzes;

public record CreateClassQuizCommand(
    int ClassId,
    string Title,
    int MaxScore,
    bool? IsPublished,
    IReadOnlyList<CreateQuizQuestionInput> Questions,
    int CurrentUserId,
    IReadOnlyList<int>? BankItemIds = null)
    : IRequest<ServiceResult<ClassQuizDetailDto>>;

public record AttachBankQuestionsCommand(int QuizId, IReadOnlyList<int> BankItemIds, int CurrentUserId)
    : IRequest<ServiceResult<ClassQuizDetailDto>>;

public record SubmitQuizAttemptCommand(
    int QuizId,
    int CurrentUserId,
    IReadOnlyList<SubmitQuizAnswerDto> Answers)
    : IRequest<ServiceResult<QuizAttemptDto>>;

