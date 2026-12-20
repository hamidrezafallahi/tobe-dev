using Common;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Vocabulary;

public class GetVocabularyWordsQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetVocabularyWordsQuery, ServiceResult<VocabularyListDto>>
{
    public const int DefaultPageSize = 30;
    public const int MaxPageSize = 100;
    public const int MaxQueryLength = 80;
    /// <summary><c>level=none</c> lists the words that have no level.</summary>
    public const string NoLevel = "none";

    public async Task<ServiceResult<VocabularyListDto>> Handle(GetVocabularyWordsQuery request, CancellationToken cancellationToken)
    {
        var page = request.Page is null or < 1 ? 1 : request.Page.Value;
        var size = request.PageSize is null or < 1 ? DefaultPageSize : Math.Min(request.PageSize.Value, MaxPageSize);

        IQueryable<VocabularyWord> query = db.VocabularyWords;
        VocabularyAccess? access = null;
        if (request.CurrentUserId is int userId)
        {
            access = await VocabularyAccess.ResolveAsync(db, userId, cancellationToken);
            if (!access.CanAuthor)
                return ServiceResult<VocabularyListDto>.Forbidden(VocabularyMap.NoAccess);
            if (request.DraftsOnly)
                query = query.Where(w => !w.IsPublished);
        }
        else
        {
            query = query.Where(w => w.IsPublished);
        }

        if (request.LanguageId is int languageId)
            query = query.Where(w => w.LanguageId == languageId);

        var q = request.Q?.Trim().ToLowerInvariant();
        if (q is { Length: > MaxQueryLength })
            q = q[..MaxQueryLength];
        if (!string.IsNullOrEmpty(q))
            query = query.Where(w => w.NormalizedWord.Contains(q) || w.Meaning.Contains(q));

        var levelCounts = await query
            .GroupBy(w => w.Level)
            .Select(g => new VocabularyLevelCountDto(g.Key, g.Count()))
            .ToListAsync(cancellationToken);

        if (string.Equals(request.Level, NoLevel, StringComparison.OrdinalIgnoreCase))
            query = query.Where(w => w.Level == null);
        else if (CefrLevels.TryNormalize(request.Level, out var level))
            query = query.Where(w => w.Level == level);

        var total = await query.CountAsync(cancellationToken);
        var lastModified = await query.Select(w => (DateTime?)(w.UpdatedAt ?? w.CreatedAt)).MaxAsync(cancellationToken);

        var words = await query
            .OrderByDescending(w => w.CreatedAt)
            .ThenByDescending(w => w.Id)
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync(cancellationToken);
        var rows = words
            .Select(w => VocabularyMap.ToDto(w,
                access is not null && access.CanEdit(request.CurrentUserId!.Value, w.IsPublished, w.CreatedBy)))
            .ToList();

        return ServiceResult<VocabularyListDto>.Ok(new VocabularyListDto(
            rows, total, page, size,
            levelCounts.OrderBy(c => c.Level is null).ThenBy(c => c.Level).ToList(), lastModified));
    }
}
