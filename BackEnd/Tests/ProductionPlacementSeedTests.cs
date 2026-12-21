using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace LanguageInstitute.Tests;

public sealed class ProductionPlacementSeedTests
{
    [Fact]
    public async Task Initial_seed_creates_one_published_diagnostic_and_is_idempotent()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = CreateContext(connection);
        await db.Database.EnsureCreatedAsync();
        await ProductionPlacementSeed.SeedAsync(db, NullLogger.Instance);
        await ProductionPlacementSeed.SeedAsync(db, NullLogger.Instance);
        var test = await db.PlacementTests.AsNoTracking().Include(x => x.Questions).ThenInclude(x => x.Choices).SingleAsync();
        Assert.True(test.IsPublished);
        Assert.Equal(24, test.Questions.Count);
        Assert.Equal(Enumerable.Range(1, 24), test.Questions.OrderBy(q => q.SortOrder).Select(q => q.SortOrder));
        Assert.All(test.Questions, q =>
        {
            Assert.Equal(4, q.Choices.Count);
            Assert.Single(q.Choices.Where(c => c.IsCorrect));
            Assert.Equal(4, q.Choices.Select(c => c.Text).Distinct().Count());
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Existing_or_deleted_instructor_test_prevents_bootstrap(bool deleted)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = CreateContext(connection);
        await db.Database.EnsureCreatedAsync();
        var instructorTest = PlacementTest.Create("Instructor diagnostic");
        db.PlacementTests.Add(instructorTest);
        if (deleted) instructorTest.Delete(null);
        await db.SaveChangesAsync();

        await ProductionPlacementSeed.SeedAsync(db, NullLogger.Instance);

        var test = await db.PlacementTests.IgnoreQueryFilters().SingleAsync();
        Assert.Equal("Instructor diagnostic", test.Title);
        Assert.Equal(deleted, test.IsDeleted);
        Assert.False(test.IsPublished);
    }

    private static AppDbContext CreateContext(SqliteConnection connection) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options);
}
