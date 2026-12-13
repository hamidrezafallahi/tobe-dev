using LanguageInstitute.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Infrastructure.Persistence;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }
    protected AppDbContext(DbContextOptions options) : base(options) { }

    // Only the explicit cutover verifier uses the final model until the operational
    // consumers have been ported. The ordinary runtime remains on the legacy model.
    protected virtual bool FinalProgramModel => false;
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<CourseClass> CourseClasses => Set<CourseClass>();
    public DbSet<ClassEnrollment> ClassEnrollments => Set<ClassEnrollment>();
    public DbSet<EnrollmentStatusChange> EnrollmentStatusChanges => Set<EnrollmentStatusChange>();
    public DbSet<ClassSchedule> ClassSchedules => Set<ClassSchedule>();
    public DbSet<ClassSessionOccurrence> ClassSessionOccurrences => Set<ClassSessionOccurrence>();
    public DbSet<AttendanceRecord> AttendanceRecords => Set<AttendanceRecord>();
    public DbSet<LiveSession> LiveSessions => Set<LiveSession>();
    public DbSet<LiveSessionParticipant> LiveSessionParticipants => Set<LiveSessionParticipant>();
    public DbSet<LibraryItem> LibraryItems => Set<LibraryItem>();
    public DbSet<GrammarLesson> GrammarLessons => Set<GrammarLesson>();
    public DbSet<Article> Articles => Set<Article>();
    public DbSet<Tag> Tags => Set<Tag>();
    public DbSet<ArticleTag> ArticleTags => Set<ArticleTag>();
    public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();
    public DbSet<ClassMaterial> ClassMaterials => Set<ClassMaterial>();
    public DbSet<ClassModule> ClassModules => Set<ClassModule>();
    public DbSet<ClassModuleItem> ClassModuleItems => Set<ClassModuleItem>();
    public DbSet<ClassAssignment> ClassAssignments => Set<ClassAssignment>();
    public DbSet<AssignmentSubmission> AssignmentSubmissions => Set<AssignmentSubmission>();
    public DbSet<ClassQuiz> ClassQuizzes => Set<ClassQuiz>();
    public DbSet<QuizQuestion> QuizQuestions => Set<QuizQuestion>();
    public DbSet<QuizChoice> QuizChoices => Set<QuizChoice>();
    public DbSet<QuizAttempt> QuizAttempts => Set<QuizAttempt>();
    public DbSet<QuizAttemptAnswer> QuizAttemptAnswers => Set<QuizAttemptAnswer>();
    public DbSet<QuestionBankItem> QuestionBankItems => Set<QuestionBankItem>();
    public DbSet<QuestionBankChoice> QuestionBankChoices => Set<QuestionBankChoice>();
    public DbSet<AcademicTerm> AcademicTerms => Set<AcademicTerm>();
    public DbSet<AcademicProgram> AcademicPrograms => Set<AcademicProgram>();
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<PlacementTest> PlacementTests => Set<PlacementTest>();
    public DbSet<PlacementQuestion> PlacementQuestions => Set<PlacementQuestion>();
    public DbSet<PlacementChoice> PlacementChoices => Set<PlacementChoice>();
    public DbSet<PlacementAttempt> PlacementAttempts => Set<PlacementAttempt>();
    public DbSet<PlacementAttemptAnswer> PlacementAttemptAnswers => Set<PlacementAttemptAnswer>();
    public DbSet<ClassAnnouncement> ClassAnnouncements => Set<ClassAnnouncement>();
    public DbSet<NotificationBroadcast> NotificationBroadcasts => Set<NotificationBroadcast>();
    public DbSet<InAppNotification> InAppNotifications => Set<InAppNotification>();
    public DbSet<EmailNotificationLog> EmailNotificationLogs => Set<EmailNotificationLog>();
    public DbSet<WebPushSubscription> WebPushSubscriptions => Set<WebPushSubscription>();
    public DbSet<NotificationPreference> NotificationPreferences => Set<NotificationPreference>();
    public DbSet<WaitlistEntry> WaitlistEntries => Set<WaitlistEntry>();
    public DbSet<GradebookWeightPolicy> GradebookWeightPolicies => Set<GradebookWeightPolicy>();
    public DbSet<FeePlan> FeePlans => Set<FeePlan>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceLineItem> InvoiceLineItems => Set<InvoiceLineItem>();
    public DbSet<PaymentRecord> PaymentRecords => Set<PaymentRecord>();
    public DbSet<InvoiceDiscountChange> InvoiceDiscountChanges => Set<InvoiceDiscountChange>();
    public DbSet<CreditNote> CreditNotes => Set<CreditNote>();
    public DbSet<InvoiceVoidChange> InvoiceVoidChanges => Set<InvoiceVoidChange>();
    public DbSet<OnlinePaymentIntent> OnlinePaymentIntents => Set<OnlinePaymentIntent>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<Certificate> Certificates => Set<Certificate>();
    public DbSet<TeacherProfile> TeacherProfiles => Set<TeacherProfile>();
    public DbSet<TeacherProfileLanguage> TeacherProfileLanguages => Set<TeacherProfileLanguage>();
    public DbSet<CoursePublicProfile> CoursePublicProfiles => Set<CoursePublicProfile>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<PlacementRequest> PlacementRequests => Set<PlacementRequest>();
    public DbSet<LiveSessionAgendaItem> LiveSessionAgendaItems => Set<LiveSessionAgendaItem>();
    public DbSet<SessionRecording> SessionRecordings => Set<SessionRecording>();
    public DbSet<SessionVocabularyItem> SessionVocabularyItems => Set<SessionVocabularyItem>();
    public DbSet<StudentWord> StudentWords => Set<StudentWord>();
    public DbSet<SessionGrammarItem> SessionGrammarItems => Set<SessionGrammarItem>();
    public DbSet<StudentGrammarLesson> StudentGrammarLessons => Set<StudentGrammarLesson>();
    public DbSet<SessionFeedback> SessionFeedbacks => Set<SessionFeedback>();
    public DbSet<ModuleItemCompletion> ModuleItemCompletions => Set<ModuleItemCompletion>();
    public DbSet<GrammarPracticeQuestion> GrammarPracticeQuestions => Set<GrammarPracticeQuestion>();
    public DbSet<AnnouncementBar> AnnouncementBars => Set<AnnouncementBar>();
    public DbSet<ThemeSetting> ThemeSettings => Set<ThemeSetting>();
    public DbSet<CustomFont> CustomFonts => Set<CustomFont>();
    public DbSet<Faq> Faqs => Set<Faq>();
    public DbSet<ContactRequest> ContactRequests => Set<ContactRequest>();
    public DbSet<SiteFeedback> SiteFeedback => Set<SiteFeedback>();
    public DbSet<VocabularyWord> VocabularyWords => Set<VocabularyWord>();
    public DbSet<ContentLanguage> ContentLanguages => Set<ContentLanguage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        if (FinalProgramModel)
        {
            modelBuilder.Ignore<Course>();
            modelBuilder.Ignore<CoursePublicProfile>();
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly,
                type => !FinalProgramMappings.ReplacedConfigurations.Contains(type));
            FinalProgramMappings.Configure(modelBuilder);
        }
        else
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        ApplySoftDeleteFilter<Role>(modelBuilder);
        ApplySoftDeleteFilter<User>(modelBuilder);
        ApplySoftDeleteFilter<RefreshToken>(modelBuilder);
        ApplySoftDeleteFilter<CourseClass>(modelBuilder);
        ApplySoftDeleteFilter<ClassEnrollment>(modelBuilder);
        ApplySoftDeleteFilter<EnrollmentStatusChange>(modelBuilder);
        ApplySoftDeleteFilter<ClassSchedule>(modelBuilder);
        ApplySoftDeleteFilter<ClassSessionOccurrence>(modelBuilder);
        ApplySoftDeleteFilter<AttendanceRecord>(modelBuilder);
        ApplySoftDeleteFilter<LiveSession>(modelBuilder);
        ApplySoftDeleteFilter<LiveSessionParticipant>(modelBuilder);
        ApplySoftDeleteFilter<LibraryItem>(modelBuilder);
        ApplySoftDeleteFilter<GrammarLesson>(modelBuilder);
        ApplySoftDeleteFilter<Article>(modelBuilder);
        ApplySoftDeleteFilter<Tag>(modelBuilder);
        ApplySoftDeleteFilter<ChatMessage>(modelBuilder);
        ApplySoftDeleteFilter<ClassMaterial>(modelBuilder);
        ApplySoftDeleteFilter<ClassModule>(modelBuilder);
        ApplySoftDeleteFilter<ClassModuleItem>(modelBuilder);
        ApplySoftDeleteFilter<ClassAssignment>(modelBuilder);
        ApplySoftDeleteFilter<AssignmentSubmission>(modelBuilder);
        ApplySoftDeleteFilter<ClassQuiz>(modelBuilder);
        ApplySoftDeleteFilter<QuizQuestion>(modelBuilder);
        ApplySoftDeleteFilter<QuizChoice>(modelBuilder);
        ApplySoftDeleteFilter<QuizAttempt>(modelBuilder);
        ApplySoftDeleteFilter<QuizAttemptAnswer>(modelBuilder);
        ApplySoftDeleteFilter<QuestionBankItem>(modelBuilder);
        ApplySoftDeleteFilter<QuestionBankChoice>(modelBuilder);
        ApplySoftDeleteFilter<AcademicTerm>(modelBuilder);
        ApplySoftDeleteFilter<AcademicProgram>(modelBuilder);
        if (!FinalProgramModel) ApplySoftDeleteFilter<Course>(modelBuilder);
        ApplySoftDeleteFilter<PlacementTest>(modelBuilder);
        ApplySoftDeleteFilter<PlacementQuestion>(modelBuilder);
        ApplySoftDeleteFilter<PlacementChoice>(modelBuilder);
        ApplySoftDeleteFilter<PlacementAttempt>(modelBuilder);
        ApplySoftDeleteFilter<PlacementAttemptAnswer>(modelBuilder);
        ApplySoftDeleteFilter<ClassAnnouncement>(modelBuilder);
        ApplySoftDeleteFilter<NotificationBroadcast>(modelBuilder);
        ApplySoftDeleteFilter<InAppNotification>(modelBuilder);
        ApplySoftDeleteFilter<EmailNotificationLog>(modelBuilder);
        ApplySoftDeleteFilter<WebPushSubscription>(modelBuilder);
        ApplySoftDeleteFilter<NotificationPreference>(modelBuilder);
        ApplySoftDeleteFilter<WaitlistEntry>(modelBuilder);
        ApplySoftDeleteFilter<GradebookWeightPolicy>(modelBuilder);
        ApplySoftDeleteFilter<FeePlan>(modelBuilder);
        ApplySoftDeleteFilter<Invoice>(modelBuilder);
        ApplySoftDeleteFilter<InvoiceLineItem>(modelBuilder);
        ApplySoftDeleteFilter<PaymentRecord>(modelBuilder);
        ApplySoftDeleteFilter<InvoiceDiscountChange>(modelBuilder);
        ApplySoftDeleteFilter<CreditNote>(modelBuilder);
        ApplySoftDeleteFilter<InvoiceVoidChange>(modelBuilder);
        ApplySoftDeleteFilter<OnlinePaymentIntent>(modelBuilder);
        ApplySoftDeleteFilter<AuditLog>(modelBuilder);
        ApplySoftDeleteFilter<Certificate>(modelBuilder);
        ApplySoftDeleteFilter<TeacherProfile>(modelBuilder);
        ApplySoftDeleteFilter<TeacherProfileLanguage>(modelBuilder);
        if (!FinalProgramModel) ApplySoftDeleteFilter<CoursePublicProfile>(modelBuilder);
        ApplySoftDeleteFilter<Review>(modelBuilder);
        ApplySoftDeleteFilter<PlacementRequest>(modelBuilder);
        ApplySoftDeleteFilter<LiveSessionAgendaItem>(modelBuilder);
        ApplySoftDeleteFilter<SessionRecording>(modelBuilder);
        ApplySoftDeleteFilter<SessionVocabularyItem>(modelBuilder);
        ApplySoftDeleteFilter<StudentWord>(modelBuilder);
        ApplySoftDeleteFilter<SessionGrammarItem>(modelBuilder);
        ApplySoftDeleteFilter<StudentGrammarLesson>(modelBuilder);
        ApplySoftDeleteFilter<SessionFeedback>(modelBuilder);
        ApplySoftDeleteFilter<ModuleItemCompletion>(modelBuilder);
        ApplySoftDeleteFilter<GrammarPracticeQuestion>(modelBuilder);
        ApplySoftDeleteFilter<AnnouncementBar>(modelBuilder);
        ApplySoftDeleteFilter<ThemeSetting>(modelBuilder);
        ApplySoftDeleteFilter<CustomFont>(modelBuilder);
        ApplySoftDeleteFilter<Faq>(modelBuilder);
        ApplySoftDeleteFilter<ContactRequest>(modelBuilder);
        ApplySoftDeleteFilter<VocabularyWord>(modelBuilder);

        base.OnModelCreating(modelBuilder);
    }

    private static void ApplySoftDeleteFilter<TEntity>(ModelBuilder modelBuilder) where TEntity : BaseEntity
    {
        modelBuilder.Entity<TEntity>().HasQueryFilter(e => !e.IsDeleted);
    }
}
