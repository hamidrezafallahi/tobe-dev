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

public class GetClassQuizzesQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetClassQuizzesQuery, ServiceResult<List<ClassQuizSummaryDto>>>
{
    public async Task<ServiceResult<List<ClassQuizSummaryDto>>> Handle(
        GetClassQuizzesQuery request,
        CancellationToken cancellationToken)
    {
        var access = await QuizAuth.EnsureCanViewAsync(db, request.ClassId, request.CurrentUserId, cancellationToken);
        if (access.Error is not null)
            return ServiceResult<List<ClassQuizSummaryDto>>.Failed(access.Error.Error!, access.Error.StatusCode);

        var query = db.ClassQuizzes.Where(q => q.ClassId == request.ClassId);
        if (!access.CanManage)
            query = query.Where(q => q.IsPublished);

        var items = await query
            .OrderBy(q => q.Title)
            .Select(q => new ClassQuizSummaryDto(
                q.Id,
                q.ClassId,
                q.Title,
                q.MaxScore,
                q.IsPublished,
                q.Questions.Count))
            .ToListAsync(cancellationToken);

        return ServiceResult<List<ClassQuizSummaryDto>>.Ok(items);
    }
}

public class GetClassQuizQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetClassQuizQuery, ServiceResult<ClassQuizDetailDto>>
{
    public async Task<ServiceResult<ClassQuizDetailDto>> Handle(
        GetClassQuizQuery request,
        CancellationToken cancellationToken)
    {
        var quiz = await db.ClassQuizzes
            .Include(q => q.Questions)
            .ThenInclude(q => q.Choices)
            .FirstOrDefaultAsync(q => q.Id == request.QuizId, cancellationToken);
        if (quiz is null)
            return ServiceResult<ClassQuizDetailDto>.NotFound("Quiz not found.");

        var access = await QuizAuth.EnsureCanViewAsync(db, quiz.ClassId, request.CurrentUserId, cancellationToken);
        if (access.Error is not null)
            return ServiceResult<ClassQuizDetailDto>.Failed(access.Error.Error!, access.Error.StatusCode);

        if (!access.CanManage && !quiz.IsPublished)
            return ServiceResult<ClassQuizDetailDto>.Forbidden("Quiz is not published.");

        return ServiceResult<ClassQuizDetailDto>.Ok(QuizMap.ToDetail(quiz));
    }
}

public class GetMyQuizAttemptQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetMyQuizAttemptQuery, ServiceResult<MyQuizAttemptDto>>
{
    public async Task<ServiceResult<MyQuizAttemptDto>> Handle(
        GetMyQuizAttemptQuery request,
        CancellationToken cancellationToken)
    {
        var quiz = await db.ClassQuizzes.FirstOrDefaultAsync(q => q.Id == request.QuizId, cancellationToken);
        if (quiz is null)
            return ServiceResult<MyQuizAttemptDto>.NotFound("Quiz not found.");

        var access = await QuizAuth.EnsureCanViewAsync(db, quiz.ClassId, request.CurrentUserId, cancellationToken);
        if (access.Error is not null)
            return ServiceResult<MyQuizAttemptDto>.Failed(access.Error.Error!, access.Error.StatusCode);

        var attempt = await db.QuizAttempts
            .FirstOrDefaultAsync(
                a => a.QuizId == request.QuizId && a.StudentUserId == request.CurrentUserId,
                cancellationToken);

        return ServiceResult<MyQuizAttemptDto>.Ok(
            new MyQuizAttemptDto(attempt is not null, attempt is null ? null : QuizMap.ToAttempt(attempt, quiz.Title)));
    }
}


