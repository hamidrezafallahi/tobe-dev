using LanguageInstitute.Application.Features.Grammar;
using LanguageInstitute.Application.Features.PublicSite;
using LanguageInstitute.Application.Features.Vocabulary;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Infrastructure.Persistence;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LanguageInstitute.Tests;

public sealed class SitemapMetadataTests(InstituteApiFactory factory) : IClassFixture<InstituteApiFactory>
{
    [Fact]
    public async Task Public_metadata_uses_persisted_dates_and_excludes_vocabulary_drafts()
    {
        using var http = factory.CreateClient();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var marker = "sitemap" + Guid.NewGuid().ToString("N")[..12];
        var course = Course.Create(marker, marker);
        var lesson = GrammarLesson.Create(marker, marker, "Published lesson", "A1", isPublished: true);
        var word = VocabularyWord.Create(marker + "public", "Meaning", null, null, "A1", isPublished: true);
        var draft = VocabularyWord.Create(marker + "draft", "Draft", null, null, "A1", isPublished: false);
        db.AddRange(course, lesson, word, draft);
        await db.SaveChangesAsync();
        course.Update(marker, marker, "Updated actual content", true);
        await db.SaveChangesAsync();

        var courses = await sender.Send(new GetPublicCoursesQuery(null));
        Assert.Equal(course.UpdatedAt, Assert.Single(courses.Data!, x => x.Id == course.Id).LastModified);
        var grammar = await sender.Send(new GetPublishedGrammarLessonsQuery());
        Assert.Equal(lesson.CreatedAt, Assert.Single(grammar.Data!, x => x.Id == lesson.Id).LastModified);
        var vocabulary = await sender.Send(new GetVocabularyWordsQuery(marker, null, 1, 1));
        Assert.Equal(1, vocabulary.Data!.TotalCount);
        Assert.Equal(word.Id, Assert.Single(vocabulary.Data.Records).Id);
        Assert.Equal(word.CreatedAt, vocabulary.Data.LastModified);
    }
}
