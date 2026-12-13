using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace LanguageInstitute.Infrastructure.Persistence.Migrations;

/// <summary>Design-time snapshot for the final Program runtime. Reuses the historical
/// baseline snapshot for unrelated tables; the explicit delta mirrors the reviewed DDL.
/// The registered final migration is an explicit reviewed cutover, never startup DDL.</summary>
[DbContext(typeof(FinalProgramDbContext))]
internal sealed class FinalProgramDbContextModelSnapshot : AppDbContextModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder)
    {
        base.BuildModel(modelBuilder);
        const string ns = "LanguageInstitute.Domain.Entities.";
        modelBuilder.Ignore(ns + "CoursePublicProfile");
        modelBuilder.Ignore(ns + "Course");
        modelBuilder.Entity(ns + "AcademicProgram").Ignore("Courses");

        var cls = modelBuilder.Entity(ns + "CourseClass");
        cls.Ignore("Course").Ignore("CourseId");
        cls.Property<int?>("ProgramId").IsRequired();
        cls.Property<int?>("PlannedSessionCount").IsRequired();
        cls.Property<int?>("SessionDurationMinutes").IsRequired();
        cls.HasOne(ns + "AcademicProgram", "Program").WithMany("Classes")
            .HasForeignKey("ProgramId").IsRequired().OnDelete(DeleteBehavior.Restrict);
        cls.ToTable("CourseClasses", t => t.HasCheckConstraint("CK_CourseClasses_FinalPlan",
            "\"PlannedSessionCount\">0 AND \"SessionDurationMinutes\" BETWEEN 15 AND 240"));

        modelBuilder.Entity(ns + "GrammarLesson").Ignore("RelatedCourse").Ignore("RelatedCourseId");

        var fee = modelBuilder.Entity(ns + "FeePlan");
        fee.Ignore("Course").Ignore("CourseId");
        fee.Property<int?>("ArchivedCourseId").HasColumnType("integer");
        fee.HasIndex("ArchivedCourseId", "TermId");
        fee.Metadata.RemoveCheckConstraint("CK_FeePlans_ProgramScope");
        fee.ToTable("FeePlans", t =>
        {
            t.HasCheckConstraint("CK_FeePlans_FinalScope",
                "num_nonnulls(\"ProgramId\",\"ClassId\",\"ArchivedCourseId\")=1 AND coalesce(\"ProgramId\",1)>0 AND coalesce(\"ClassId\",1)>0 AND coalesce(\"ArchivedCourseId\",1)>0");
        });

        var grade = modelBuilder.Entity(ns + "GradebookWeightPolicy");
        grade.Ignore("Course").Ignore("CourseId");
        grade.Property<int?>("ArchivedCourseId").HasColumnType("integer");
        grade.HasIndex("ArchivedCourseId").IsUnique();
        grade.ToTable("GradebookWeightPolicies", t => t.HasCheckConstraint("CK_GradebookWeightPolicies_FinalScope",
            "num_nonnulls(\"ClassId\",\"ArchivedCourseId\")=1 AND coalesce(\"ClassId\",1)>0 AND coalesce(\"ArchivedCourseId\",1)>0"));

        var invoice = modelBuilder.Entity(ns + "InvoiceLineItem");
        invoice.HasOne(ns + "FeePlan", null).WithMany().HasForeignKey("FeePlanId").OnDelete(DeleteBehavior.Restrict);
        invoice.HasIndex("FeePlanId");
    }
}
