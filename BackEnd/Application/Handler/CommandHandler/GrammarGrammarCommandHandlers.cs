using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using LanguageInstitute.Application.Common.Settings;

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

        if (request.LanguageId is int languageId &&
            !await db.ContentLanguages.AnyAsync(l => l.Id == languageId, cancellationToken))
            return ServiceResult<GrammarLessonDto>.Failed("Language not found.");

        var publish = request.IsPublished && access.CanPublish;
        var lesson = GrammarLesson.Create(
            request.Title, request.Slug, request.Summary, request.Level,
            request.ContentHtml, request.ContentMd, request.PdfPath, publish, request.CurrentUserId, request.LanguageId);

        if (await db.GrammarLessons.AnyAsync(l => l.Slug == lesson.Slug, cancellationToken))
            return ServiceResult<GrammarLessonDto>.Failed("Slug already exists.");

        // Validate and assign the association before the first insert.
        var linkError = await GrammarExtras.ApplyLinkAsync(db, lesson, request.RelatedCourseId,
            request.RelatedProgramId, preserveLegacy: false, request.CurrentUserId, cancellationToken);
        if (linkError is not null)
            return ServiceResult<GrammarLessonDto>.Failed(linkError);

        // EF persists the lesson and its new practice collection as a single graph.
        var extrasError = GrammarExtras.ApplyPractice(lesson, request.Practice, request.CurrentUserId);
        if (extrasError is not null)
            return ServiceResult<GrammarLessonDto>.Failed(extrasError);
        db.GrammarLessons.Add(lesson);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<GrammarLessonDto>.Ok(await GrammarExtras.LoadMapAsync(db, lesson.Id, cancellationToken));
    }
}

public class UpdateGrammarLessonCommandHandler(IUnitOfWork db, IOptions<ProgramCutoverOptions> cutover)
    : IRequestHandler<UpdateGrammarLessonCommand, ServiceResult<GrammarLessonDto>>
{
    public async Task<ServiceResult<GrammarLessonDto>> Handle(UpdateGrammarLessonCommand request, CancellationToken cancellationToken)
    {
        var query = db.GrammarLessons.Include(l => l.PracticeQuestions).Include(l => l.RelatedProgram).AsQueryable();
        if (db.CourseClasses.HasLegacyCourseLink) query = query.Include(l => l.RelatedCourse);
        var lesson = await query.FirstOrDefaultAsync(l => l.Id == request.Id, cancellationToken);
        if (lesson is null)
            return ServiceResult<GrammarLessonDto>.Failed("Lesson not found.");

        var access = await GrammarAuth.ResolveAsync(db, request.CurrentUserId, cancellationToken);
        if (access.Error is not null)
            return ServiceResult<GrammarLessonDto>.Failed(access.Error.Error!, access.Error.StatusCode);
        if (!access.CanAuthor)
            return ServiceResult<GrammarLessonDto>.Forbidden("Only teachers or staff can author grammar lessons.");
        if (access.IsTeacher && (lesson.CreatedBy != request.CurrentUserId || lesson.IsPublished))
            return ServiceResult<GrammarLessonDto>.Forbidden("Teachers can only edit their own drafts.");

        if (request.LanguageId is int languageId &&
            !await db.ContentLanguages.AnyAsync(l => l.Id == languageId, cancellationToken))
            return ServiceResult<GrammarLessonDto>.Failed("Language not found.");

        var publish = access.CanPublish ? request.IsPublished : false;
        lesson.Update(request.Title, request.Slug, request.Summary, request.Level,
            request.ContentHtml, request.ContentMd, request.PdfPath, publish, request.CurrentUserId, request.LanguageId);

        if (await db.GrammarLessons.AnyAsync(l => l.Slug == lesson.Slug && l.Id != lesson.Id, cancellationToken))
            return ServiceResult<GrammarLessonDto>.Failed("Slug already exists.");

        var linkError = await GrammarExtras.ApplyLinkAsync(db, lesson, request.RelatedCourseId,
            request.RelatedProgramId, cutover.Value.ProgramOnlyWrites, request.CurrentUserId, cancellationToken);
        if (linkError is not null)
            return ServiceResult<GrammarLessonDto>.Failed(linkError);
        var extrasError = GrammarExtras.ApplyPractice(lesson, request.Practice, request.CurrentUserId);
        if (extrasError is not null)
            return ServiceResult<GrammarLessonDto>.Failed(extrasError);

        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<GrammarLessonDto>.Ok(await GrammarExtras.LoadMapAsync(db, lesson.Id, cancellationToken));
    }
}

internal static class GrammarExtras
{
    // Null program ID means preserve existing selection. Zero explicitly clears a direct-only
    // association. A reviewed legacy association cannot be silently removed or reassigned.
    public static async Task<string?> ApplyLinkAsync(IUnitOfWork db, GrammarLesson lesson,
        int? courseId, int? programId, bool preserveLegacy, int? actor, CancellationToken ct)
    {
        if (programId is < 0 || courseId is < 0)
            return "Related catalog ID is invalid.";
        if (programId.HasValue && courseId.HasValue)
            return "Provide either relatedProgramId or relatedCourseId.";
        preserveLegacy = preserveLegacy || !db.CourseClasses.HasLegacyCourseLink;
        if (preserveLegacy && courseId.HasValue)
            return "Course grammar links are retired. Use relatedProgramId.";

        try
        {
            if (programId is int targetId)
            {
                if (targetId == 0)
                {
                    lesson.SetRelatedProgram(null, actor);
                    return null;
                }
                var program = await db.AcademicPrograms.FirstOrDefaultAsync(p => p.Id == targetId &&
                    p.IsActive && !p.IsDeleted, ct);
                if (program is null) return "Active related program not found.";
                var language = await db.ContentLanguages.Where(l => l.Id == lesson.LanguageId)
                    .Select(l => l.Name).FirstOrDefaultAsync(ct);
                if (language is null || (program.PublicLanguage is not null &&
                    !string.Equals(program.PublicLanguage.Trim(), language.Trim(), StringComparison.OrdinalIgnoreCase)))
                    return "Related program language must match the lesson language.";
                if (lesson.RelatedCourseId is int legacyId)
                {
                    var legacy = await db.Courses.FirstOrDefaultAsync(c => c.Id == legacyId, ct);
                    if (legacy is null || legacy.ProgramId != targetId ||
                        !string.Equals(legacy.LevelCode, lesson.Level, StringComparison.OrdinalIgnoreCase))
                        return "Review the legacy course mapping before changing its program.";
                }
                lesson.SetRelatedProgram(program, actor);
                return null;
            }

            // Old clients can still manage unreviewed Course links in compatibility mode.
            // Never clear a reviewed or Program-only link because an older client omitted it.
            if (lesson.RelatedProgramId.HasValue)
            {
                if (courseId.HasValue && courseId != lesson.RelatedCourseId)
                    return "Review the existing program association before changing its legacy course.";
                return null;
            }
            // Omitted legacy input must not detach a historical link during the UI cutover.
            if (preserveLegacy || courseId is null) return null;
            if (courseId is > 0 && !await db.Courses.AnyAsync(c => c.Id == courseId, ct))
                return "Related course not found.";
            lesson.SetRelatedCourse(courseId, actor);
            return null;
        }
        catch (LanguageInstitute.Domain.Common.DomainException ex) { return ex.Message; }
    }

    public static string? ApplyPractice(GrammarLesson lesson, IReadOnlyList<GrammarPracticeInput>? practice, int? actor)
    {
        if (practice is null) return null;
        try
        {
            lesson.ReplacePractice(practice.Select(p => (p.Prompt, p.Options ?? (IReadOnlyList<string>)[],
                p.CorrectIndex, p.Explanation)).ToList(), actor);
            return null;
        }
        catch (LanguageInstitute.Domain.Common.DomainException ex) { return ex.Message; }
    }

    public static async Task<GrammarLessonDto> LoadMapAsync(IUnitOfWork db, int id, CancellationToken ct)
    {
        var query = db.GrammarLessons.AsNoTracking().Include(l => l.PracticeQuestions).Include(l => l.RelatedProgram).AsQueryable();
        if (db.CourseClasses.HasLegacyCourseLink) query = query.Include(l => l.RelatedCourse);
        var row = await query.SingleAsync(l => l.Id == id, ct);
        var language = await db.ContentLanguages.Where(l => l.Id == row.LanguageId).Select(l => l.Name).FirstOrDefaultAsync(ct);
        return GetGrammarLessonBySlugQueryHandler.Map(row, languageName: language);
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
        return ServiceResult<GrammarLessonDto>.Ok(await GrammarExtras.LoadMapAsync(db, lesson.Id, cancellationToken));
    }
}


