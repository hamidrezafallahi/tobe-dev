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

public record GetClassQuizzesQuery(int ClassId, int CurrentUserId)
    : IRequest<ServiceResult<List<ClassQuizSummaryDto>>>;

public record GetClassQuizQuery(int QuizId, int CurrentUserId)
    : IRequest<ServiceResult<ClassQuizDetailDto>>;

public record GetMyQuizAttemptQuery(int QuizId, int CurrentUserId)
    : IRequest<ServiceResult<MyQuizAttemptDto>>;

