using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Grammar;

public class CreateGrammarLessonCommandValidator : AbstractValidator<CreateGrammarLessonCommand>
{
    public CreateGrammarLessonCommandValidator()
    {
        RuleFor(x => x.Title).NotEmpty();
        RuleFor(x => x.Summary).NotEmpty();
        RuleFor(x => x.Level).NotEmpty();
    }
}

public class CreateGrammarLessonCommandHandler(IUnitOfWork db)
    : IRequestHandler<CreateGrammarLessonCommand, ServiceResult<GrammarLessonDto>>
{
    public async Task<ServiceResult<GrammarLessonDto>> Handle(CreateGrammarLessonCommand request, CancellationToken cancellationToken)
    {
        var access = await GrammarAuth.ResolveAsync(db, request.CurrentUserId, cancellationToken);
        if (access.Error is not null)
            return ServiceResult<GrammarLessonDto>.Failed(access.Error.Error!, access.Error.StatusCode);
        if (!access.CanAuthor)
            return ServiceResult<GrammarLessonDto>.Forbidden("Only teachers or staff can author grammar lessons.");

        var publish = request.IsPublished && access.CanPublish;
        var lesson = GrammarLesson.Create(
            request.Title, request.Slug, request.Summary, request.Level,
            request.ContentHtml, request.ContentMd, request.PdfPath, publish, request.CurrentUserId);

        if (await db.GrammarLessons.AnyAsync(l => l.Slug == lesson.Slug, cancellationToken))
            return ServiceResult<GrammarLessonDto>.Failed("Slug already exists.");

        db.GrammarLessons.Add(lesson);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<GrammarLessonDto>.Ok(GetGrammarLessonBySlugQueryHandler.Map(lesson));
    }
}

public class UpdateGrammarLessonCommandHandler(IUnitOfWork db)
    : IRequestHandler<UpdateGrammarLessonCommand, ServiceResult<GrammarLessonDto>>
{
    public async Task<ServiceResult<GrammarLessonDto>> Handle(UpdateGrammarLessonCommand request, CancellationToken cancellationToken)
    {
        var lesson = await db.GrammarLessons.FirstOrDefaultAsync(l => l.Id == request.Id, cancellationToken);
        if (lesson is null)
            return ServiceResult<GrammarLessonDto>.Failed("Lesson not found.");

        var access = await GrammarAuth.ResolveAsync(db, request.CurrentUserId, cancellationToken);
        if (access.Error is not null)
            return ServiceResult<GrammarLessonDto>.Failed(access.Error.Error!, access.Error.StatusCode);
        if (!access.CanAuthor)
            return ServiceResult<GrammarLessonDto>.Forbidden("Only teachers or staff can author grammar lessons.");
        if (access.IsTeacher && (lesson.CreatedBy != request.CurrentUserId || lesson.IsPublished))
            return ServiceResult<GrammarLessonDto>.Forbidden("Teachers can only edit their own drafts.");

        var publish = access.CanPublish ? request.IsPublished : false;
        lesson.Update(request.Title, request.Slug, request.Summary, request.Level,
            request.ContentHtml, request.ContentMd, request.PdfPath, publish, request.CurrentUserId);

        if (await db.GrammarLessons.AnyAsync(l => l.Slug == lesson.Slug && l.Id != lesson.Id, cancellationToken))
            return ServiceResult<GrammarLessonDto>.Failed("Slug already exists.");

        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<GrammarLessonDto>.Ok(GetGrammarLessonBySlugQueryHandler.Map(lesson));
    }
}

public class DeleteGrammarLessonCommandHandler(IUnitOfWork db)
    : IRequestHandler<DeleteGrammarLessonCommand, ServiceResult<object>>
{
    public async Task<ServiceResult<object>> Handle(DeleteGrammarLessonCommand request, CancellationToken cancellationToken)
    {
        var lesson = await db.GrammarLessons.FirstOrDefaultAsync(l => l.Id == request.Id, cancellationToken);
        if (lesson is null)
            return ServiceResult<object>.Failed("Lesson not found.");

        lesson.Delete(request.CurrentUserId);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<object>.Ok(new { deleted = true });
    }
}

public class PublishGrammarLessonCommandHandler(IUnitOfWork db)
    : IRequestHandler<PublishGrammarLessonCommand, ServiceResult<GrammarLessonDto>>
{
    public async Task<ServiceResult<GrammarLessonDto>> Handle(
        PublishGrammarLessonCommand request,
        CancellationToken cancellationToken)
    {
        var access = await GrammarAuth.ResolveAsync(db, request.CurrentUserId, cancellationToken);
        if (access.Error is not null)
            return ServiceResult<GrammarLessonDto>.Failed(access.Error.Error!, access.Error.StatusCode);
        if (!access.CanPublish)
            return ServiceResult<GrammarLessonDto>.Forbidden("Only staff can publish grammar lessons.");

        var lesson = await db.GrammarLessons.FirstOrDefaultAsync(l => l.Id == request.Id, cancellationToken);
        if (lesson is null)
            return ServiceResult<GrammarLessonDto>.NotFound("Lesson not found.");

        lesson.Publish(request.CurrentUserId);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<GrammarLessonDto>.Ok(GetGrammarLessonBySlugQueryHandler.Map(lesson));
    }
}


