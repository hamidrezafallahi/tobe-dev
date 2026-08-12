using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Infrastructure.Persistence;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options), IAppDbContext
{
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<CourseClass> CourseClasses => Set<CourseClass>();
    public DbSet<ClassEnrollment> ClassEnrollments => Set<ClassEnrollment>();
    public DbSet<ClassSchedule> ClassSchedules => Set<ClassSchedule>();
    public DbSet<LiveSession> LiveSessions => Set<LiveSession>();
    public DbSet<LiveSessionParticipant> LiveSessionParticipants => Set<LiveSessionParticipant>();
    public DbSet<LibraryItem> LibraryItems => Set<LibraryItem>();
    public DbSet<GrammarLesson> GrammarLessons => Set<GrammarLesson>();
    public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();
    public DbSet<ClassMaterial> ClassMaterials => Set<ClassMaterial>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        ApplySoftDeleteFilter<Role>(modelBuilder);
        ApplySoftDeleteFilter<User>(modelBuilder);
        ApplySoftDeleteFilter<RefreshToken>(modelBuilder);
        ApplySoftDeleteFilter<CourseClass>(modelBuilder);
        ApplySoftDeleteFilter<ClassEnrollment>(modelBuilder);
        ApplySoftDeleteFilter<ClassSchedule>(modelBuilder);
        ApplySoftDeleteFilter<LiveSession>(modelBuilder);
        ApplySoftDeleteFilter<LiveSessionParticipant>(modelBuilder);
        ApplySoftDeleteFilter<LibraryItem>(modelBuilder);
        ApplySoftDeleteFilter<GrammarLesson>(modelBuilder);
        ApplySoftDeleteFilter<ChatMessage>(modelBuilder);
        ApplySoftDeleteFilter<ClassMaterial>(modelBuilder);

        base.OnModelCreating(modelBuilder);
    }

    private static void ApplySoftDeleteFilter<TEntity>(ModelBuilder modelBuilder) where TEntity : BaseEntity
    {
        modelBuilder.Entity<TEntity>().HasQueryFilter(e => !e.IsDeleted);
    }
}
