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

        var ordered = string.IsNullOrEmpty(q)
            ? query.OrderBy(w => w.NormalizedWord)
            : query
                .OrderBy(w => w.NormalizedWord == q ? 0 : w.NormalizedWord.StartsWith(q) ? 1 : 2)
                .ThenBy(w => w.NormalizedWord.Length)
                .ThenBy(w => w.NormalizedWord);

        var rows = await ordered
            .Skip((page - 1) * size)
            .Take(size)
            .Select(w => new VocabularyWordDto(w.Id, w.Word, w.Meaning, w.Ipa, w.Example, w.Level))
            .ToListAsync(cancellationToken);

        return ServiceResult<VocabularyListDto>.Ok(new VocabularyListDto(
            rows, total, page, size,
            levelCounts.OrderBy(c => c.Level is null).ThenBy(c => c.Level).ToList()));
    }
}
