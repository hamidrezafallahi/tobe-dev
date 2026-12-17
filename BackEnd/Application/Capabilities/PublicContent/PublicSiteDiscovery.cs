using LanguageInstitute.Application.Features.PublicSite;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Capabilities.PublicContent;

public sealed record FaqCard(int Id, string Question, string Answer, int DisplayOrder);
public sealed record AnnouncementCard(string MessageFa, string MessageEn, DateTime? StartsAt, DateTime? EndsAt);
public sealed record TeacherCard(int Id, string FullName, string? Headline, int? YearsOfExperience);
public sealed record TeacherLanguageCard(string Language, IReadOnlyList<string> Levels);
public sealed record TeacherDetail(int Id, string FullName, string? Headline, string? Bio, string? TeachingStyle,
    int? YearsOfExperience, IReadOnlyList<string> TeachingModes, IReadOnlyList<TeacherLanguageCard> Languages);
public sealed record LibraryCard(int Id, string Title, string? Description, string MediaType, string? Level);
public sealed record ListPublicFaqs(string? Query, int AfterId, int Limit) : IRequest<DiscoveryResult<DiscoveryPage<FaqCard>>>;
public sealed record GetCurrentPublicAnnouncement : IRequest<DiscoveryResult<AnnouncementCard>>;
public sealed record ListPublicTeacherProfiles(string? Language, int AfterId, int Limit) : IRequest<DiscoveryResult<DiscoveryPage<TeacherCard>>>;
public sealed record GetPublicTeacherProfile(int ProfileId) : IRequest<DiscoveryResult<TeacherDetail>>;
public sealed record ListPublicLibrary(string? Query, int AfterId, int Limit) : IRequest<DiscoveryResult<DiscoveryPage<LibraryCard>>>;

public sealed class ListPublicFaqsHandler(IUnitOfWork db) : IRequestHandler<ListPublicFaqs, DiscoveryResult<DiscoveryPage<FaqCard>>>
{
    public async Task<DiscoveryResult<DiscoveryPage<FaqCard>>> Handle(ListPublicFaqs request, CancellationToken ct)
    {
        if (!DiscoveryRules.Page(request.AfterId, request.Limit) || !DiscoveryRules.Text(request.Query, 100))
            return DiscoveryRules.Invalid<DiscoveryPage<FaqCard>>();
        var q = db.Faqs.AsNoTracking().Where(f => f.IsActive && !f.IsDeleted && f.Id > request.AfterId);
        var term = request.Query?.Trim().ToLowerInvariant();
        if (!string.IsNullOrEmpty(term))
            q = q.Where(f => f.Question.ToLower().Contains(term) || f.Answer.ToLower().Contains(term));
        var rows = await q.OrderBy(f => f.Id).Take(request.Limit + 1)
            .Select(f => new FaqCard(f.Id, f.Question, f.Answer, f.DisplayOrder)).ToListAsync(ct);
        return DiscoveryRules.PageOf(rows, request.Limit, f => f.Id);
    }
}

public sealed class GetCurrentPublicAnnouncementHandler(IUnitOfWork db) : IRequestHandler<GetCurrentPublicAnnouncement, DiscoveryResult<AnnouncementCard>>
{
    public async Task<DiscoveryResult<AnnouncementCard>> Handle(GetCurrentPublicAnnouncement request, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var row = await db.AnnouncementBars.AsNoTracking()
            .Where(b => b.IsActive && !b.IsDeleted && (b.StartsAt == null || b.StartsAt <= now) &&
                (b.EndsAt == null || b.EndsAt >= now))
            .OrderBy(b => b.DisplayOrder).ThenByDescending(b => b.Id)
            .Select(b => new AnnouncementCard(b.MessageFa, b.MessageEn, b.StartsAt, b.EndsAt)).FirstOrDefaultAsync(ct);
        return new(true, null, row);
    }
}

public sealed class ListPublicTeacherProfilesHandler(IUnitOfWork db) : IRequestHandler<ListPublicTeacherProfiles, DiscoveryResult<DiscoveryPage<TeacherCard>>>
{
    public async Task<DiscoveryResult<DiscoveryPage<TeacherCard>>> Handle(ListPublicTeacherProfiles request, CancellationToken ct)
    {
        if (!DiscoveryRules.Page(request.AfterId, request.Limit) || !DiscoveryRules.Text(request.Language, 60))
            return DiscoveryRules.Invalid<DiscoveryPage<TeacherCard>>();
        var q = db.TeacherProfiles.AsNoTracking().Where(p => p.IsPublished && !p.IsDeleted &&
            p.User.IsActive && !p.User.IsDeleted && p.User.Role.Name == "Teacher" && p.Id > request.AfterId);
        var language = request.Language?.Trim().ToLowerInvariant();
        if (!string.IsNullOrEmpty(language))
            q = q.Where(p => p.Languages.Any(l => !l.IsDeleted && l.Language.ToLower() == language));
        var rows = await q.OrderBy(p => p.Id).Take(request.Limit + 1)
            .Select(p => new TeacherCard(p.Id, (p.User.FirstName + " " + p.User.LastName), p.Headline, p.YearsOfExperience)).ToListAsync(ct);
        return DiscoveryRules.PageOf(rows, request.Limit, p => p.Id);
    }
}

public sealed class GetPublicTeacherProfileHandler(IUnitOfWork db) : IRequestHandler<GetPublicTeacherProfile, DiscoveryResult<TeacherDetail>>
{
    public async Task<DiscoveryResult<TeacherDetail>> Handle(GetPublicTeacherProfile request, CancellationToken ct)
    {
        if (request.ProfileId <= 0) return DiscoveryRules.Invalid<TeacherDetail>();
        var profile = await db.TeacherProfiles.AsNoTracking()
            .Where(p => p.Id == request.ProfileId && p.IsPublished && !p.IsDeleted && p.User.IsActive &&
                !p.User.IsDeleted && p.User.Role.Name == "Teacher")
            .Select(p => new { p.Id, FullName = (p.User.FirstName + " " + p.User.LastName), p.Headline, p.Bio, p.TeachingStyle, p.YearsOfExperience,
                p.TeachingModes, Languages = p.Languages.Where(l => !l.IsDeleted).OrderBy(l => l.SortOrder)
                    .ThenBy(l => l.Id).Take(10).Select(l => new { l.Language, l.Levels }).ToList() })
            .SingleOrDefaultAsync(ct);
        if (profile is null) return new(false, "not_found", null);
        return new(true, null, new(profile.Id, profile.FullName, profile.Headline, profile.Bio, profile.TeachingStyle,
            profile.YearsOfExperience, TeachingModeNames.ToNames(profile.TeachingModes),
            profile.Languages.Select(l => new TeacherLanguageCard(l.Language,
                l.Levels.Split(',', StringSplitOptions.RemoveEmptyEntries))).ToArray()));
    }
}

public sealed class ListPublicLibraryHandler(IUnitOfWork db) : IRequestHandler<ListPublicLibrary, DiscoveryResult<DiscoveryPage<LibraryCard>>>
{
    public async Task<DiscoveryResult<DiscoveryPage<LibraryCard>>> Handle(ListPublicLibrary request, CancellationToken ct)
    {
        if (!DiscoveryRules.Page(request.AfterId, request.Limit) || !DiscoveryRules.Text(request.Query, 100))
            return DiscoveryRules.Invalid<DiscoveryPage<LibraryCard>>();
        // The anonymous REST catalog also lists some locked class resources. MCP intentionally excludes them.
        var q = db.LibraryItems.AsNoTracking().Where(i => i.IsPublic && !i.IsDeleted && i.Id > request.AfterId);
        var term = request.Query?.Trim().ToLowerInvariant();
        if (!string.IsNullOrEmpty(term))
            q = q.Where(i => i.Title.ToLower().Contains(term) || (i.Description != null && i.Description.ToLower().Contains(term)));
        var rows = await q.OrderBy(i => i.Id).Take(request.Limit + 1)
            .Select(i => new { i.Id, i.Title, i.Description, i.MediaType, i.Level }).ToListAsync(ct);
        return DiscoveryRules.PageOf(rows.Select(i => new LibraryCard(i.Id, DiscoveryRules.Clip(i.Title, 200),
            i.Description == null ? null : DiscoveryRules.Clip(i.Description, 500), i.MediaType.ToString(), i.Level)).ToList(),
            request.Limit, i => i.Id);
    }
}
