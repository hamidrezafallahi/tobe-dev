using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using LanguageInstitute.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Infrastructure.Persistence;

/// <summary>One final mapping for the reviewed PC06C DDL. No Course table or FK is mapped.</summary>
internal static class FinalProgramMappings
{
    internal static readonly HashSet<Type> ReplacedConfigurations =
    [
        typeof(CourseConfiguration), typeof(CoursePublicProfileConfiguration),
        typeof(CourseClassConfiguration), typeof(GrammarLessonConfiguration),
        typeof(FeePlanConfiguration), typeof(GradebookWeightPolicyConfiguration),
        typeof(InvoiceLineItemConfiguration)
    ];

    internal static void Configure(ModelBuilder model)
    {
        model.Entity<AcademicProgram>().Ignore(p => p.Courses);

        var cls = model.Entity<CourseClass>();
        BaseEntityConfig.ConfigureBase(cls);
        cls.Ignore(c => c.Course).Ignore(c => c.CourseId);
        cls.ToTable("CourseClasses", t => t.HasCheckConstraint("CK_CourseClasses_FinalPlan",
            "\"PlannedSessionCount\">0 AND \"SessionDurationMinutes\" BETWEEN 15 AND 240"));
        cls.Property(c => c.Title).HasMaxLength(200).IsRequired();
        cls.Property(c => c.Level).HasMaxLength(50).IsRequired();
        cls.Property(c => c.SyllabusSummary).HasMaxLength(2000);
        cls.Property(c => c.Capacity).HasDefaultValue(10);
        cls.Property(c => c.DeliveryMode).HasConversion<string>().HasMaxLength(20).HasDefaultValue(ClassDeliveryMode.Online).IsRequired();
        cls.Property(c => c.Format).HasConversion<string>().HasMaxLength(20).HasDefaultValue(ClassFormat.Group).IsRequired();
        cls.Property(c => c.ProgramId).IsRequired();
        cls.Property(c => c.PlannedSessionCount).IsRequired();
        cls.Property(c => c.SessionDurationMinutes).IsRequired();
        cls.HasOne(c => c.Program).WithMany(p => p.Classes).HasForeignKey(c => c.ProgramId).IsRequired().OnDelete(DeleteBehavior.Restrict);
        cls.HasOne(c => c.Teacher).WithMany().HasForeignKey(c => c.TeacherUserId).OnDelete(DeleteBehavior.SetNull);
        cls.HasOne(c => c.Term).WithMany().HasForeignKey(c => c.TermId).OnDelete(DeleteBehavior.Restrict);
        cls.HasIndex(c => c.ProgramId);
        cls.HasIndex(c => c.TermId);

        var grammar = model.Entity<GrammarLesson>();
        BaseEntityConfig.ConfigureBase(grammar);
        grammar.Ignore(g => g.RelatedCourse).Ignore(g => g.RelatedCourseId);
        grammar.Property(g => g.LanguageId).HasDefaultValue(ContentLanguage.EnglishId);
        grammar.HasOne<ContentLanguage>().WithMany().HasForeignKey(g => g.LanguageId).OnDelete(DeleteBehavior.Restrict);
        grammar.Property(g => g.Title).HasMaxLength(200).IsRequired();
        grammar.Property(g => g.Slug).HasMaxLength(220).IsRequired();
        grammar.HasIndex(g => g.Slug).IsUnique();
        grammar.Property(g => g.Summary).HasMaxLength(1000).IsRequired();
        grammar.Property(g => g.Level).HasMaxLength(50).IsRequired();
        grammar.Property(g => g.PdfPath).HasMaxLength(500);
        grammar.HasOne(g => g.RelatedProgram).WithMany().HasForeignKey(g => g.RelatedProgramId).OnDelete(DeleteBehavior.Restrict);

        var fee = model.Entity<FeePlan>();
        BaseEntityConfig.ConfigureBase(fee);
        fee.Ignore(f => f.Course).Ignore(f => f.CourseId);
        fee.ToTable("FeePlans", t => t.HasCheckConstraint("CK_FeePlans_FinalScope",
            "num_nonnulls(\"ProgramId\",\"ClassId\",\"ArchivedCourseId\")=1 AND coalesce(\"ProgramId\",1)>0 AND coalesce(\"ClassId\",1)>0 AND coalesce(\"ArchivedCourseId\",1)>0"));
        fee.Property(f => f.ArchivedCourseId);
        fee.Property(f => f.Title).HasMaxLength(FeePlan.TitleMaxLength).IsRequired();
        fee.Property(f => f.Amount).HasPrecision(18, 2).IsRequired();
        fee.Property(f => f.Currency).HasMaxLength(3).IsRequired();
        fee.HasOne(f => f.Program).WithMany().HasForeignKey(f => f.ProgramId).OnDelete(DeleteBehavior.Restrict);
        fee.HasOne(f => f.Class).WithMany().HasForeignKey(f => f.ClassId).OnDelete(DeleteBehavior.Cascade);
        fee.HasOne(f => f.Term).WithMany().HasForeignKey(f => f.TermId).OnDelete(DeleteBehavior.Restrict);
        fee.HasIndex(f => f.ClassId);
        fee.HasIndex(f => new { f.ArchivedCourseId, f.TermId });
        fee.HasIndex(f => f.ProgramId).IsUnique().HasFilter("\"ProgramId\" IS NOT NULL AND \"TermId\" IS NULL AND \"IsDeleted\" = false");
        fee.HasIndex(f => new { f.ProgramId, f.TermId }).IsUnique().HasFilter("\"ProgramId\" IS NOT NULL AND \"TermId\" IS NOT NULL AND \"IsDeleted\" = false");

        var grade = model.Entity<GradebookWeightPolicy>();
        BaseEntityConfig.ConfigureBase(grade);
        grade.Ignore(g => g.Course).Ignore(g => g.CourseId);
        grade.ToTable("GradebookWeightPolicies", t => t.HasCheckConstraint("CK_GradebookWeightPolicies_FinalScope",
            "num_nonnulls(\"ClassId\",\"ArchivedCourseId\")=1 AND coalesce(\"ClassId\",1)>0 AND coalesce(\"ArchivedCourseId\",1)>0"));
        grade.Property(g => g.ArchivedCourseId);
        grade.HasOne(g => g.Class).WithMany().HasForeignKey(g => g.ClassId).OnDelete(DeleteBehavior.Cascade);
        grade.HasIndex(g => g.ClassId).IsUnique();
        grade.HasIndex(g => g.ArchivedCourseId).IsUnique();

        var invoice = model.Entity<InvoiceLineItem>();
        new InvoiceLineItemConfiguration().Configure(invoice);
        invoice.HasOne<FeePlan>().WithMany().HasForeignKey(l => l.FeePlanId).OnDelete(DeleteBehavior.Restrict);
        invoice.HasIndex(l => l.FeePlanId);
    }
}
