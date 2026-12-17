using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Classroom;

public record GetSessionFeedbackInboxQuery(int Page, int PageSize)
    : IRequest<ServiceResult<PagedListDto<SessionFeedbackInboxItem>>>;

public record SessionFeedbackInboxItem(
    int Id, int SessionId, string ClassTitle, string TeacherName, DateTime SessionStartedAt,
    int Rating, IReadOnlyList<string> Tags, string? Comment, DateTime CreatedAt);

public sealed class SessionFeedbackInboxHandler(IUnitOfWork db)
    : IRequestHandler<GetSessionFeedbackInboxQuery, ServiceResult<PagedListDto<SessionFeedbackInboxItem>>>
{
    public async Task<ServiceResult<PagedListDto<SessionFeedbackInboxItem>>> Handle(GetSessionFeedbackInboxQuery request, CancellationToken ct)
    {
        var size = Math.Clamp(request.PageSize, 1, 100);
        var query = db.SessionFeedbacks.AsNoTracking();
        var count = await query.CountAsync(ct);
        var page = Math.Clamp(request.Page, 1, Math.Max(1, (int)Math.Ceiling(count / (double)size)));
        var records = await query.OrderByDescending(row => row.CreatedAt).ThenByDescending(row => row.Id)
            .Skip((page - 1) * size).Take(size)
            .Select(row => new
            {
                row.Id, row.LiveSessionId, row.LiveSession.Class.Title, FullName=(row.LiveSession.Teacher.FirstName + " " + row.LiveSession.Teacher.LastName),
                row.LiveSession.StartedAt, row.Rating, row.Tags, row.Comment, row.CreatedAt
            }).ToListAsync(ct);
        return ServiceResult<PagedListDto<SessionFeedbackInboxItem>>.Ok(new(records.Select(row => new SessionFeedbackInboxItem(row.Id, row.LiveSessionId, row.Title,
            row.FullName, row.StartedAt, row.Rating, row.Tags?.Split(',', StringSplitOptions.RemoveEmptyEntries) ?? [],
            row.Comment, row.CreatedAt)).ToList(), count, page, size));
    }
}
