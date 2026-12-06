using LanguageInstitute.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LanguageInstitute.Infrastructure.Persistence.Configurations;

public sealed class SurveyQuestionConfiguration : IEntityTypeConfiguration<SurveyQuestion>
{
    public void Configure(EntityTypeBuilder<SurveyQuestion> builder)
    {
        builder.ToTable("SurveyQuestions");
        builder.Property(x => x.Prompt).HasMaxLength(1000);
        builder.Property(x => x.OptionsJson).HasColumnType("jsonb");
        builder.HasIndex(x => new { x.CreatedAt, x.Id });
    }
}

public sealed class MidcourseSurveyConfiguration : IEntityTypeConfiguration<MidcourseSurvey>
{
    public void Configure(EntityTypeBuilder<MidcourseSurvey> builder)
    {
        builder.ToTable("MidcourseSurveys");
        builder.Property(x => x.QuestionsJson).HasColumnType("jsonb").IsConcurrencyToken();
        builder.Property(x => x.OpenedAtUtc).IsConcurrencyToken();
        builder.HasIndex(x => x.ClassId).IsUnique();
        builder.HasOne<CourseClass>().WithMany().HasForeignKey(x => x.ClassId);
    }
}

public sealed class SurveySubmissionConfiguration : IEntityTypeConfiguration<SurveySubmission>
{
    public void Configure(EntityTypeBuilder<SurveySubmission> builder)
    {
        builder.ToTable("SurveySubmissions");
        builder.Property(x => x.AnswersJson).HasColumnType("jsonb");
        builder.HasIndex(x => new { x.SurveyId, x.StudentId }).IsUnique();
        builder.HasOne<MidcourseSurvey>().WithMany().HasForeignKey(x => x.SurveyId);
        builder.HasOne(x => x.Student).WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
    }
}
