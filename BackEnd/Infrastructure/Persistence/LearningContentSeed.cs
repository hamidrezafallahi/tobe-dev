using System.Text.Json;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LanguageInstitute.Infrastructure.Persistence;

/// <summary>
/// Grammar lessons and vocabulary words from the JSON files in Persistence/SeedData (embedded in this assembly,
/// so they travel with the code). On every start only the entries the database does not have yet are inserted,
/// in one batch per file: grammar is matched by slug, words by their lower-cased text. Rows that already exist,
/// including ones edited or deleted from the panel, are never touched. To add content, append to the JSON file.
/// </summary>
internal static class LearningContentSeed
{
    private const string GrammarFile = "grammar-lessons.json";
    private const string VocabularyFile = "vocabulary-words.json";

    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    private sealed record GrammarSeed(
        string Title,
        string? Slug,
        string Summary,
        string Level,
        string? ContentHtml,
        string? ContentMd,
        string? PdfPath,
        bool IsPublished,
        List<PracticeSeed>? Practice);

    private sealed record PracticeSeed(string Prompt, List<string>? Options, int CorrectIndex, string? Explanation);

    private sealed record WordSeed(string Word, string Meaning, string? Ipa, string? Example, string? Level);

    public static async Task SeedAsync(AppDbContext db, ILogger logger)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        if (db.Database.IsNpgsql())
            await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(20261217, 1001)");
        await SeedGrammarAsync(db, logger);
        await SeedVocabularyAsync(db, logger);
        await CorrectInitialGrammarPublicationAsync(db, logger);
        await tx.CommitAsync();
    }

    private static async Task CorrectInitialGrammarPublicationAsync(AppDbContext db, ILogger logger)
    {
        const string correction = "GrammarSeedPublicationV1";
        if (await db.AuditLogs.IgnoreQueryFilters().AnyAsync(a => a.Action == correction && a.EntityType == "LearningContentSeed"))
            return;
        var slugs = Read<GrammarSeed>(GrammarFile).Select(g => g.Slug).Where(s => s != null).ToArray();
        var rows = await db.GrammarLessons.Where(g => slugs.Contains(g.Slug) && !g.IsPublished && g.UpdatedAt == null).ToListAsync();
        // Only untouched seed rows are corrected; later administrator publication choices are retained.
        foreach (var lesson in rows) lesson.Publish();
        db.AuditLogs.Add(AuditLog.Create(correction, "LearningContentSeed", 1, null,
            afterJson: JsonSerializer.Serialize(new { published = rows.Count })));
        await db.SaveChangesAsync();
        logger.LogInformation("Applied initial grammar seed publication correction to {Count} untouched entries", rows.Count);
    }

    private static async Task SeedGrammarAsync(AppDbContext db, ILogger logger)
    {
        var items = Read<GrammarSeed>(GrammarFile);
        var known = new HashSet<string>(
            await db.GrammarLessons.IgnoreQueryFilters().Select(l => l.Slug).ToListAsync(),
            StringComparer.OrdinalIgnoreCase);

        var added = 0;
        foreach (var item in items)
        {
            try
            {
                var lesson = GrammarLesson.Create(
                    item.Title, item.Slug ?? string.Empty, item.Summary, item.Level,
                    item.ContentHtml, item.ContentMd, item.PdfPath, isPublished: true);
                if (!known.Add(lesson.Slug))
                    continue;
                if (item.Practice is { Count: > 0 })
                {
                    lesson.ReplacePractice(item.Practice
                        .Select(p => (p.Prompt, (IReadOnlyList<string>)(p.Options ?? []), p.CorrectIndex, p.Explanation))
                        .ToList());
                }
                db.GrammarLessons.Add(lesson);
                added++;
            }
            catch (DomainException ex)
            {
                logger.LogWarning("Grammar seed entry '{Slug}' skipped: {Error}", item.Slug ?? item.Title, ex.Message);
            }
        }

        if (added == 0)
            return;
        await db.SaveChangesAsync();
        logger.LogInformation("Seeded {Count} grammar lessons from {File}", added, GrammarFile);
    }

    private static async Task SeedVocabularyAsync(AppDbContext db, ILogger logger)
    {
        var items = Read<WordSeed>(VocabularyFile);
        var known = new HashSet<string>(
            await db.VocabularyWords.IgnoreQueryFilters().Where(w => w.LanguageId == ContentLanguage.EnglishId).Select(w => w.NormalizedWord).ToListAsync(),
            StringComparer.Ordinal);

        var added = 0;
        foreach (var item in items)
        {
            try
            {
                var word = VocabularyWord.Create(item.Word, item.Meaning, item.Ipa, item.Example, item.Level);
                if (!known.Add(word.NormalizedWord))
                    continue;
                db.VocabularyWords.Add(word);
                added++;
            }
            catch (DomainException ex)
            {
                logger.LogWarning("Vocabulary seed entry '{Word}' skipped: {Error}", item.Word, ex.Message);
            }
        }

        if (added == 0)
            return;
        await db.SaveChangesAsync();
        logger.LogInformation("Seeded {Count} vocabulary words from {File}", added, VocabularyFile);
    }

    private static List<T> Read<T>(string fileName)
    {
        var assembly = typeof(LearningContentSeed).Assembly;
        var resource = assembly.GetManifestResourceNames().Single(n => n.EndsWith("." + fileName, StringComparison.Ordinal));
        using var stream = assembly.GetManifestResourceStream(resource)!;
        return JsonSerializer.Deserialize<List<T>>(stream, Json) ?? [];
    }
}
