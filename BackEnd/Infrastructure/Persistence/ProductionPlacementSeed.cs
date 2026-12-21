using LanguageInstitute.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LanguageInstitute.Infrastructure.Persistence;

internal static class ProductionPlacementSeed
{
    // Bootstrap a self-assessment only for installations that have never had a test.
    // In particular, do not resurrect deliberately deleted or unpublished tests.
    internal static async Task SeedAsync(AppDbContext db, ILogger logger)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        if (db.Database.IsNpgsql())
            await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(27145061)");

        if (!await db.PlacementTests.IgnoreQueryFilters().AnyAsync())
        {
            var test = PlacementTest.Create("English placement — preliminary self-assessment", isPublished: true);

            (string Prompt, int CorrectIndex, string[] Choices)[] questions =
            [
                ("My sister ___ a nurse.", 1, ["am", "is", "are", "be"]),
                ("We have two ___.", 2, ["child", "childs", "children", "childrens"]),
                ("There ___ some milk in the fridge.", 0, ["is", "are", "have", "be"]),
                ("Which question asks about the price?", 3, ["What time is it?", "How old is it?", "Where is it?", "How much is it?"]),
                ("I usually take the bus, but today I ___ to work.", 2, ["walk", "walked", "am walking", "have walked yesterday"]),
                ("We ___ a new lamp last Saturday.", 0, ["bought", "buy", "have buy", "are buying"]),
                ("This bag is ___ than that one.", 3, ["light", "lightest", "more lightest", "lighter"]),
                ("The museum closes at six. It is five thirty now. How long do we have?", 1, ["An hour", "Half an hour", "Two hours", "No time"]),
                ("I have known Sara ___ three years.", 1, ["since", "for", "during", "ago"]),
                ("If it rains tomorrow, we ___ the picnic indoors.", 2, ["had", "would have had", "will have", "have had"]),
                ("The windows ___ every Friday by the cleaner.", 0, ["are cleaned", "clean", "have cleaning", "are clean them"]),
                ("Nina missed the bus, so she arrived late. Why was Nina late?", 3, ["She was ill", "The meeting was cancelled", "She left work early", "She missed the bus"]),
                ("I wish I ___ more time to read.", 0, ["had", "have", "will have", "am having"]),
                ("She told me that she ___ the report the previous day.", 2, ["finishes", "has finish", "had finished", "will finish"]),
                ("Despite ___ tired, he completed the task.", 3, ["he was", "be", "was", "being"]),
                ("The supplier delayed delivery; nevertheless, the team reached its deadline. What does nevertheless signal?", 1, ["A cause", "A contrast", "An example", "A repetition"]),
                ("Had I known about the road closure, I ___ a different route.", 2, ["would choose", "chose", "would have chosen", "have chosen"]),
                ("Not until the meeting ended ___ why the proposal had been rejected.", 0, ["did we understand", "we understood", "we did understand", "had we understand"]),
                ("Choose the closest meaning of 'tentative' in: The committee reached a tentative agreement.", 3, ["Permanent", "Unanimous", "Legally binding", "Provisional"]),
                ("The researcher acknowledged that a small sample limited the study. Which conclusion is best supported?", 1, ["The results are certainly false", "The findings should be interpreted with caution", "The sample included everyone", "Further research is unnecessary"]),
                ("Were the policy to change, applicants ___ given additional time.", 3, ["were", "will have", "had been", "would be"]),
                ("The critic praised the novel's prose while finding its plot derivative. Which description best captures the review?", 0, ["Admiring of its style but critical of its originality", "Entirely hostile", "Unreservedly enthusiastic", "Unconcerned with the novel"]),
                ("The chair requested that the decision ___ until the evidence could be reviewed.", 1, ["is deferred", "be deferred", "was deferring", "will be deferred"]),
                ("A manager describes a plan as 'a necessary compromise rather than an ideal solution'. What does this imply?", 2, ["The plan has no disadvantages", "The manager rejects all concessions", "The plan balances constraints but falls short of a preference", "The plan was chosen without considering alternatives"])
            ];
            for (var index = 0; index < questions.Length; index++)
            {
                var item = questions[index];
                var question = test.AddQuestion(item.Prompt, index + 1);
                for (var choice = 0; choice < item.Choices.Length; choice++)
                    question.AddChoice(item.Choices[choice], choice == item.CorrectIndex, choice + 1);
            }

            db.PlacementTests.Add(test);
            await db.SaveChangesAsync();
            logger.LogInformation("Seeded initial English placement self-assessment with {QuestionCount} questions.", questions.Length);
        }

        await transaction.CommitAsync();
    }
}
