using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Grammar;

public record GetPublishedGrammarLessonsQuery : IRequest<ServiceResult<List<GrammarLessonListDto>>>;

public class GetPublishedGrammarLessonsQueryHandler(IAppDbContext db)
    : IRequestHandler<GetPublishedGrammarLessonsQuery, ServiceResult<List<GrammarLessonListDto>>>
{
    public async Task<ServiceResult<List<GrammarLessonListDto>>> Handle(GetPublishedGrammarLessonsQuery request, CancellationToken cancellationToken)
    {
        var items = await db.GrammarLessons
            .Where(l => l.IsPublished)
            .OrderBy(l => l.Level).ThenBy(l => l.Title)
            .Select(l => new GrammarLessonListDto(l.Id, l.Title, l.Slug, l.Summary, l.Level, l.IsPublished, l.ContentMd))
            .ToListAsync(cancellationToken);

        return ServiceResult<List<GrammarLessonListDto>>.Ok(items);
    }
}

public record GetGrammarLessonBySlugQuery(string Slug) : IRequest<ServiceResult<GrammarLessonDto>>;

public class GetGrammarLessonBySlugQueryHandler(IAppDbContext db)
    : IRequestHandler<GetGrammarLessonBySlugQuery, ServiceResult<GrammarLessonDto>>
{
    public async Task<ServiceResult<GrammarLessonDto>> Handle(GetGrammarLessonBySlugQuery request, CancellationToken cancellationToken)
    {
        var lesson = await db.GrammarLessons
            .FirstOrDefaultAsync(l => l.Slug == request.Slug && l.IsPublished, cancellationToken);
        if (lesson is null)
            return ServiceResult<GrammarLessonDto>.Failed("Lesson not found.");

        return ServiceResult<GrammarLessonDto>.Ok(Map(lesson));
    }

    internal static GrammarLessonDto Map(GrammarLesson lesson) => new(
        lesson.Id, lesson.Title, lesson.Slug, lesson.Summary, lesson.ContentHtml,
        lesson.ContentMd, lesson.PdfPath, lesson.Level, lesson.IsPublished);
}

public record GetAllGrammarLessonsQuery(int CurrentUserId) : IRequest<ServiceResult<List<GrammarLessonListDto>>>;

public class GetAllGrammarLessonsQueryHandler(IAppDbContext db)
    : IRequestHandler<GetAllGrammarLessonsQuery, ServiceResult<List<GrammarLessonListDto>>>
{
    public async Task<ServiceResult<List<GrammarLessonListDto>>> Handle(GetAllGrammarLessonsQuery request, CancellationToken cancellationToken)
    {
        var access = await GrammarAuth.ResolveAsync(db, request.CurrentUserId, cancellationToken);
        if (access.Error is not null)
            return ServiceResult<List<GrammarLessonListDto>>.Failed(access.Error.Error!, access.Error.StatusCode);

        var query = db.GrammarLessons.AsQueryable();
        if (access.IsTeacher)
            query = query.Where(l => l.IsPublished || l.CreatedBy == request.CurrentUserId);

        var items = await query
            .OrderBy(l => l.IsPublished).ThenBy(l => l.Level).ThenBy(l => l.Title)
            .Select(l => new GrammarLessonListDto(l.Id, l.Title, l.Slug, l.Summary, l.Level, l.IsPublished, l.ContentMd))
            .ToListAsync(cancellationToken);

        return ServiceResult<List<GrammarLessonListDto>>.Ok(items);
    }
}

public record CreateGrammarLessonCommand(
    string Title,
    string Slug,
    string Summary,
    string Level,
    string? ContentHtml,
    string? ContentMd,
    string? PdfPath,
    bool IsPublished,
    int? CurrentUserId) : IRequest<ServiceResult<GrammarLessonDto>>;

public class CreateGrammarLessonCommandValidator : AbstractValidator<CreateGrammarLessonCommand>
{
    public CreateGrammarLessonCommandValidator()
    {
        RuleFor(x => x.Title).NotEmpty();
        RuleFor(x => x.Summary).NotEmpty();
        RuleFor(x => x.Level).NotEmpty();
    }
}

public class CreateGrammarLessonCommandHandler(IAppDbContext db)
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

public record UpdateGrammarLessonCommand(
    int Id,
    string Title,
    string Slug,
    string Summary,
    string Level,
    string? ContentHtml,
    string? ContentMd,
    string? PdfPath,
    bool IsPublished,
    int? CurrentUserId) : IRequest<ServiceResult<GrammarLessonDto>>;

public class UpdateGrammarLessonCommandHandler(IAppDbContext db)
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

public record DeleteGrammarLessonCommand(int Id, int? CurrentUserId) : IRequest<ServiceResult<object>>;

public class DeleteGrammarLessonCommandHandler(IAppDbContext db)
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

public record PublishGrammarLessonCommand(int Id, int CurrentUserId)
    : IRequest<ServiceResult<GrammarLessonDto>>;

public class PublishGrammarLessonCommandHandler(IAppDbContext db)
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

internal sealed record GrammarAccess(
    bool CanAuthor,
    bool CanPublish,
    bool IsTeacher,
    ServiceResult<GrammarLessonDto>? Error);

internal static class GrammarAuth
{
    public static async Task<GrammarAccess> ResolveAsync(
        IAppDbContext db,
        int? currentUserId,
        CancellationToken cancellationToken)
    {
        if (currentUserId is null or <= 0)
            return new GrammarAccess(false, false, false,
                ServiceResult<GrammarLessonDto>.Failed("User not found.", 401));

        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == currentUserId, cancellationToken);
        if (user is null)
            return new GrammarAccess(false, false, false,
                ServiceResult<GrammarLessonDto>.NotFound("User not found."));

        var role = user.Role.Name;
        var isStaff = RoleNames.AdminRoles.Contains(role, StringComparer.OrdinalIgnoreCase);
        var isTeacher = role.Equals(RoleNames.Teacher, StringComparison.OrdinalIgnoreCase);
        return new GrammarAccess(isStaff || isTeacher, isStaff, isTeacher, null);
    }
}
