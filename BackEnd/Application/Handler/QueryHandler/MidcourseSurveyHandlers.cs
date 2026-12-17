using Common;
using LanguageInstitute.Application.Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Application.Features.Notifications;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Surveys;

public record SurveyQuestionDto(int Id, string Prompt, string Kind, IReadOnlyList<string> Options, int Maximum)
{
    public static SurveyQuestionDto From(SurveyQuestionSnapshot q) => new(q.Id, q.Prompt, q.Kind.ToString(), q.Options, q.Maximum);
}
public record SurveyFormDto(bool Required, bool Open, bool Submitted, IReadOnlyList<SurveyQuestionDto> Questions);
public record SurveyBucket(string Label, int Count);
public record SurveyResultItem(SurveyQuestionDto Question, double? Average, IReadOnlyList<SurveyBucket> Buckets);
public record SurveyStudentResult(int StudentId, string StudentName, IReadOnlyList<SurveyAnswer> Answers);
public record SurveyResultsDto(int ResponseCount, IReadOnlyList<SurveyResultItem> Results, PagedListDto<SurveyStudentResult>? Students);

public record ListSurveyQuestions(int Page, int PageSize) : IRequest<ServiceResult<PagedListDto<SurveyQuestionDto>>>;
public record AddSurveyQuestion(string Prompt, string Kind, string[]? Options, int Actor)
    : IRequest<ServiceResult<SurveyQuestionDto>>;
public record ConfigureMidcourseSurvey(int ClassId, int[]? QuestionIds, bool SelectAll, bool Required, int Actor)
    : IRequest<ServiceResult<SurveyFormDto>>;
public record GetMidcourseSurvey(int ClassId, int UserId, bool ForManagement) : IRequest<ServiceResult<SurveyFormDto>>;
public record SubmitMidcourseSurvey(int ClassId, int StudentId, SurveyAnswer[]? Answers) : IRequest<ServiceResult<SurveyFormDto>>;
public record GetMidcourseResults(int ClassId, int UserId, int Page, int PageSize) : IRequest<ServiceResult<SurveyResultsDto>>;

public sealed class MidcourseSurveyHandlers(IUnitOfWork db, UserNotifier notifier)
    : IRequestHandler<ListSurveyQuestions, ServiceResult<PagedListDto<SurveyQuestionDto>>>,
      IRequestHandler<AddSurveyQuestion, ServiceResult<SurveyQuestionDto>>,
      IRequestHandler<ConfigureMidcourseSurvey, ServiceResult<SurveyFormDto>>,
      IRequestHandler<GetMidcourseSurvey, ServiceResult<SurveyFormDto>>,
      IRequestHandler<SubmitMidcourseSurvey, ServiceResult<SurveyFormDto>>,
      IRequestHandler<GetMidcourseResults, ServiceResult<SurveyResultsDto>>
{
    public async Task<ServiceResult<PagedListDto<SurveyQuestionDto>>> Handle(ListSurveyQuestions request, CancellationToken ct)
    {
        var query = db.SurveyQuestions.AsNoTracking();
        var count = await query.CountAsync(ct);
        var (page, size) = Page(request.Page, request.PageSize, count);
        var rows = await query.OrderByDescending(q => q.CreatedAt).ThenByDescending(q => q.Id)
            .Skip((page - 1) * size).Take(size).ToListAsync(ct);
        return ServiceResult<PagedListDto<SurveyQuestionDto>>.Ok(new(
            rows.Select(q => SurveyQuestionDto.From(q.Snapshot())).ToArray(), count, page, size));
    }

    public async Task<ServiceResult<SurveyQuestionDto>> Handle(AddSurveyQuestion request, CancellationToken ct)
    {
        if (!Enum.TryParse<SurveyQuestionKind>(request.Kind, true, out var kind))
            return ServiceResult<SurveyQuestionDto>.Failed("Unknown survey question type.");
        try
        {
            var question = SurveyQuestion.Create(request.Prompt, kind, request.Options, request.Actor);
            db.SurveyQuestions.Add(question);
            await db.SaveChangesAsync(ct);
            return ServiceResult<SurveyQuestionDto>.Ok(SurveyQuestionDto.From(question.Snapshot()));
        }
        catch (DomainException ex) { return ServiceResult<SurveyQuestionDto>.Failed(ex.Message); }
    }

    public async Task<ServiceResult<SurveyFormDto>> Handle(ConfigureMidcourseSurvey request, CancellationToken ct)
    {
        if (!await db.CourseClasses.AnyAsync(c => c.Id == request.ClassId, ct))
            return ServiceResult<SurveyFormDto>.NotFound("Class not found.");
        var survey = await FindAsync(request.ClassId, ct);
        var isNew = survey is null;
        survey ??= MidcourseSurvey.Create(request.ClassId, request.Actor);
        var ids = (request.QuestionIds ?? []).Distinct().ToArray();
        IReadOnlyList<SurveyQuestionSnapshot> selected;
        if (survey.OpenedAtUtc is not null && !request.SelectAll && survey.Questions().Select(q => q.Id).ToHashSet().SetEquals(ids))
            selected = survey.Questions();
        else
        {
            var bank = db.SurveyQuestions.AsNoTracking();
            if (!request.SelectAll)
                bank = bank.Where(q => ids.Contains(q.Id));
            var rows = await bank.OrderByDescending(q => q.CreatedAt).ThenByDescending(q => q.Id).ToListAsync(ct);
            if (!request.SelectAll && rows.Count != ids.Length)
                return ServiceResult<SurveyFormDto>.Failed("A selected survey question does not exist.");
            selected = rows.Select(q => q.Snapshot()).ToArray();
        }
        try { survey.Configure(selected, request.Required, request.Actor); }
        catch (DomainException ex) { return ServiceResult<SurveyFormDto>.Conflict(ex.Message); }
        if (isNew) db.MidcourseSurveys.Add(survey);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || ex.IsUniqueViolation())
        { return ServiceResult<SurveyFormDto>.Conflict("The class survey was configured by another request."); }
        await notifier.MidcourseSurveyAsync(request.ClassId, DateTime.UtcNow);
        return ServiceResult<SurveyFormDto>.Ok(Map(survey));
    }

    public async Task<ServiceResult<SurveyFormDto>> Handle(GetMidcourseSurvey request, CancellationToken ct)
    {
        if (!request.ForManagement && !await EnrolledAsync(request.ClassId, request.UserId, ct))
            return ServiceResult<SurveyFormDto>.Forbidden("Only enrolled students can open this survey.");
        var survey = await FindAsync(request.ClassId, ct);
        if (survey is null)
            return request.ForManagement
                ? ServiceResult<SurveyFormDto>.Ok(new(false, false, false, []))
                : ServiceResult<SurveyFormDto>.NotFound("Survey not found.");
        var open = survey.OpenedAtUtc is not null;
        if (!request.ForManagement && !open &&
            !await MidcourseSurveyRelease.IsDueAsync(db, survey.ClassId, DateTime.UtcNow, ct))
            return ServiceResult<SurveyFormDto>.Conflict("The midcourse survey is not open yet.");
        var submitted = !request.ForManagement && await db.SurveySubmissions.AnyAsync(
            s => s.SurveyId == survey.Id && s.StudentId == request.UserId, ct);
        return ServiceResult<SurveyFormDto>.Ok(Map(survey, submitted, open || !request.ForManagement));
    }

    public async Task<ServiceResult<SurveyFormDto>> Handle(SubmitMidcourseSurvey request, CancellationToken ct)
    {
        if (!await EnrolledAsync(request.ClassId, request.StudentId, ct))
            return ServiceResult<SurveyFormDto>.Forbidden("Only enrolled students can answer this survey.");
        var survey = await FindAsync(request.ClassId, ct);
        if (survey is null) return ServiceResult<SurveyFormDto>.NotFound("Survey not found.");
        if (!await MidcourseSurveyRelease.OpenAsync(db, survey, DateTime.UtcNow, ct))
            return ServiceResult<SurveyFormDto>.Conflict("The midcourse survey is not open yet.");
        if (await db.SurveySubmissions.AnyAsync(s => s.SurveyId == survey.Id && s.StudentId == request.StudentId, ct))
            return ServiceResult<SurveyFormDto>.Ok(Map(survey, true));
        try
        {
            db.SurveySubmissions.Add(survey.Submit(request.StudentId, request.Answers ?? []));
            await db.SaveChangesAsync(ct);
        }
        catch (DomainException ex) { return ServiceResult<SurveyFormDto>.Failed(ex.Message); }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation()) { }
        return ServiceResult<SurveyFormDto>.Ok(Map(survey, true));
    }

    public async Task<ServiceResult<SurveyResultsDto>> Handle(GetMidcourseResults request, CancellationToken ct)
    {
        var viewer = await db.Users.Where(u => u.Id == request.UserId).Select(u => u.Role.Name).SingleOrDefaultAsync(ct);
        var isStaff = RoleNames.HasStaffAccess(viewer ?? "");
        if (!isStaff && !await db.CourseClasses.AnyAsync(c => c.Id == request.ClassId && c.TeacherUserId == request.UserId, ct))
            return ServiceResult<SurveyResultsDto>.Forbidden("Only the class teacher or staff can read survey results.");
        var survey = await FindAsync(request.ClassId, ct);
        if (survey is null) return ServiceResult<SurveyResultsDto>.NotFound("Survey not found.");
        var rows = db.SurveySubmissions.AsNoTracking().Where(s => s.SurveyId == survey.Id);
        var submissions = await rows.ToListAsync(ct);
        var numbers = submissions.SelectMany(s => s.Answers()).Where(a => a.Value.HasValue).ToLookup(a => a.QuestionId, a => a.Value!.Value);
        var results = survey.Questions().Select(q =>
        {
            if (q.Kind == SurveyQuestionKind.Text)
                return new SurveyResultItem(SurveyQuestionDto.From(q), null, []);
            var responses = numbers[q.Id].ToArray();
            var distribution = responses.GroupBy(v => v).ToDictionary(group => group.Key, group => group.Count());
            var buckets = Enumerable.Range(1, q.Maximum).Select(value => new SurveyBucket(
                q.Kind == SurveyQuestionKind.Choice ? q.Options[value - 1] : value.ToString(),
                distribution.GetValueOrDefault(value))).ToArray();
            double? average = q.Kind == SurveyQuestionKind.Choice || responses.Length == 0 ? null : Math.Round(responses.Average(), 1);
            return new SurveyResultItem(SurveyQuestionDto.From(q), average, buckets);
        }).ToArray();
        PagedListDto<SurveyStudentResult>? students = null;
        if (isStaff)
        {
            var (page, size) = Page(request.Page, request.PageSize, submissions.Count);
            var detail = await rows.Include(s => s.Student).OrderByDescending(s => s.CreatedAt).ThenByDescending(s => s.Id)
                .Skip((page - 1) * size).Take(size).ToListAsync(ct);
            students = new(detail.Select(s => new SurveyStudentResult(s.StudentId, (s.Student.FirstName + " " + s.Student.LastName), s.Answers())).ToArray(),
                submissions.Count, page, size);
        }
        return ServiceResult<SurveyResultsDto>.Ok(new(submissions.Count, results, students));
    }

    private Task<MidcourseSurvey?> FindAsync(int classId, CancellationToken ct) =>
        db.MidcourseSurveys.SingleOrDefaultAsync(s => s.ClassId == classId, ct);

    private Task<bool> EnrolledAsync(int classId, int userId, CancellationToken ct) =>
        db.ClassEnrollments.AnyAsync(e => e.ClassId == classId && e.StudentUserId == userId &&
            e.Status == EnrollmentStatus.Active, ct);

    private static SurveyFormDto Map(MidcourseSurvey survey, bool submitted = false, bool? open = null) =>
        new(survey.Required, open ?? survey.OpenedAtUtc.HasValue, submitted, survey.Questions().Select(SurveyQuestionDto.From).ToArray());

    private static (int Page, int Size) Page(int requested, int size, int count)
    {
        size = Math.Clamp(size, 1, 100);
        return (Math.Clamp(requested, 1, Math.Max(1, (int)Math.Ceiling(count / (double)size))), size);
    }
}
