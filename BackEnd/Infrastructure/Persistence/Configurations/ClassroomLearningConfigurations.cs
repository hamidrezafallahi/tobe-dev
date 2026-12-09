using LanguageInstitute.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LanguageInstitute.Infrastructure.Persistence.Configurations;

public class LiveSessionAgendaItemConfiguration : IEntityTypeConfiguration<LiveSessionAgendaItem>
{
    public void Configure(EntityTypeBuilder<LiveSessionAgendaItem> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("LiveSessionAgendaItems");
        builder.Property(x => x.Title).HasMaxLength(LiveSessionAgendaItem.TitleMaxLength).IsRequired();
        builder.HasOne(x => x.LiveSession).WithMany(s => s.AgendaItems).HasForeignKey(x => x.LiveSessionId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.LiveSessionId, x.SortOrder });
    }
}

public class SessionRecordingConfiguration : IEntityTypeConfiguration<SessionRecording>
{
    public void Configure(EntityTypeBuilder<SessionRecording> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("SessionRecordings");
        builder.Property(x => x.MimeType).HasMaxLength(SessionRecording.MimeTypeMaxLength).IsRequired();
        builder.Property(x => x.FilePath).HasMaxLength(SessionRecording.FilePathMaxLength).IsRequired();
        builder.Property(x => x.FailureReason).HasMaxLength(SessionRecording.FailureReasonMaxLength);
        builder.HasOne(x => x.LiveSession).WithMany().HasForeignKey(x => x.LiveSessionId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.LiveSessionId, x.Status });
        builder.HasIndex(x => x.StartedAt);
    }
}

public class SessionVocabularyItemConfiguration : IEntityTypeConfiguration<SessionVocabularyItem>
{
    public void Configure(EntityTypeBuilder<SessionVocabularyItem> builder)
    {
        builder.Property(x => x.LanguageId).HasDefaultValue(ContentLanguage.EnglishId);
        builder.HasOne<ContentLanguage>().WithMany().HasForeignKey(x => x.LanguageId).OnDelete(DeleteBehavior.Restrict);
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("SessionVocabularyItems");
        builder.Property(x => x.Word).HasMaxLength(SessionVocabularyItem.WordMaxLength).IsRequired();
        builder.Property(x => x.Ipa).HasMaxLength(SessionVocabularyItem.IpaMaxLength);
        builder.Property(x => x.PartOfSpeech).HasMaxLength(SessionVocabularyItem.PartOfSpeechMaxLength);
        builder.Property(x => x.Meaning).HasMaxLength(SessionVocabularyItem.MeaningMaxLength);
        builder.Property(x => x.Example).HasMaxLength(SessionVocabularyItem.ExampleMaxLength);
        builder.HasOne(x => x.LiveSession).WithMany().HasForeignKey(x => x.LiveSessionId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => x.LiveSessionId);
        builder.HasIndex(x => x.ClassId);
    }
}

public class SessionGrammarItemConfiguration : IEntityTypeConfiguration<SessionGrammarItem>
{
    public void Configure(EntityTypeBuilder<SessionGrammarItem> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("SessionGrammarItems");
        builder.HasOne(x => x.LiveSession).WithMany().HasForeignKey(x => x.LiveSessionId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.GrammarLesson).WithMany().HasForeignKey(x => x.GrammarLessonId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => x.LiveSessionId);
        builder.HasIndex(x => x.ClassId);
    }
}

public class StudentGrammarLessonConfiguration : IEntityTypeConfiguration<StudentGrammarLesson>
{
    public void Configure(EntityTypeBuilder<StudentGrammarLesson> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("StudentGrammarLessons");
        builder.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.GrammarLesson).WithMany().HasForeignKey(x => x.GrammarLessonId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.UserId, x.GrammarLessonId }).IsUnique().HasFilter("\"IsDeleted\" = false");
    }
}

public class StudentWordConfiguration : IEntityTypeConfiguration<StudentWord>
{
    public void Configure(EntityTypeBuilder<StudentWord> builder)
    {
        builder.Property(x => x.LanguageId).HasDefaultValue(ContentLanguage.EnglishId);
        builder.HasOne<ContentLanguage>().WithMany().HasForeignKey(x => x.LanguageId).OnDelete(DeleteBehavior.Restrict);
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("StudentWords");
        builder.Property(x => x.Word).HasMaxLength(SessionVocabularyItem.WordMaxLength).IsRequired();
        builder.Property(x => x.NormalizedWord).HasMaxLength(SessionVocabularyItem.WordMaxLength).IsRequired();
        builder.Property(x => x.Ipa).HasMaxLength(SessionVocabularyItem.IpaMaxLength);
        builder.Property(x => x.Meaning).HasMaxLength(SessionVocabularyItem.MeaningMaxLength);
        builder.Property(x => x.Example).HasMaxLength(SessionVocabularyItem.ExampleMaxLength);
        builder.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.UserId, x.LanguageId, x.NormalizedWord }).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => new { x.UserId, x.DueAt });
    }
}

public class SessionFeedbackConfiguration : IEntityTypeConfiguration<SessionFeedback>
{
    public void Configure(EntityTypeBuilder<SessionFeedback> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("SessionFeedbacks");
        builder.Property(x => x.Tags).HasMaxLength(SessionFeedback.TagsMaxLength);
        builder.Property(x => x.Comment).HasMaxLength(SessionFeedback.CommentMaxLength);
        builder.Ignore(x => x.TagList);
        builder.HasOne(x => x.LiveSession).WithMany().HasForeignKey(x => x.LiveSessionId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.LiveSessionId, x.UserId }).IsUnique().HasFilter("\"IsDeleted\" = false");
    }
}

public class ModuleItemCompletionConfiguration : IEntityTypeConfiguration<ModuleItemCompletion>
{
    public void Configure(EntityTypeBuilder<ModuleItemCompletion> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("ModuleItemCompletions");
        builder.HasOne(x => x.ModuleItem).WithMany().HasForeignKey(x => x.ModuleItemId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.ModuleItemId, x.UserId }).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => x.UserId);
    }
}

public class GrammarPracticeQuestionConfiguration : IEntityTypeConfiguration<GrammarPracticeQuestion>
{
    public void Configure(EntityTypeBuilder<GrammarPracticeQuestion> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("GrammarPracticeQuestions");
        builder.Property(x => x.Prompt).HasMaxLength(GrammarPracticeQuestion.PromptMaxLength).IsRequired();
        builder.Property(x => x.Options).HasMaxLength(
            GrammarPracticeQuestion.MaxOptions * (GrammarPracticeQuestion.OptionMaxLength + 1)).IsRequired();
        builder.Property(x => x.Explanation).HasMaxLength(GrammarPracticeQuestion.ExplanationMaxLength);
        builder.Ignore(x => x.OptionList);
        builder.HasOne(x => x.GrammarLesson).WithMany(l => l.PracticeQuestions).HasForeignKey(x => x.GrammarLessonId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.GrammarLessonId, x.SortOrder });
    }
}
