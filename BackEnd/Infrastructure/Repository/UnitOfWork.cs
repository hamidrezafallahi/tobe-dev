using LanguageInstitute.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace LanguageInstitute.Infrastructure.Repository;

public sealed class UnitOfWork(IServiceProvider services) : IUnitOfWork
{
    public IRoleRepository Roles => services.GetRequiredService<IRoleRepository>();
    public IUserRepository Users => services.GetRequiredService<IUserRepository>();
    public IRefreshTokenRepository RefreshTokens => services.GetRequiredService<IRefreshTokenRepository>();
    public ICourseClassRepository CourseClasses => services.GetRequiredService<ICourseClassRepository>();
    public IClassEnrollmentRepository ClassEnrollments => services.GetRequiredService<IClassEnrollmentRepository>();
    public IEnrollmentStatusChangeRepository EnrollmentStatusChanges => services.GetRequiredService<IEnrollmentStatusChangeRepository>();
    public IClassScheduleRepository ClassSchedules => services.GetRequiredService<IClassScheduleRepository>();
    public IClassSessionOccurrenceRepository ClassSessionOccurrences => services.GetRequiredService<IClassSessionOccurrenceRepository>();
    public IAttendanceRecordRepository AttendanceRecords => services.GetRequiredService<IAttendanceRecordRepository>();
    public ILiveSessionRepository LiveSessions => services.GetRequiredService<ILiveSessionRepository>();
    public ILiveSessionParticipantRepository LiveSessionParticipants => services.GetRequiredService<ILiveSessionParticipantRepository>();
    public ILibraryItemRepository LibraryItems => services.GetRequiredService<ILibraryItemRepository>();
    public IGrammarLessonRepository GrammarLessons => services.GetRequiredService<IGrammarLessonRepository>();
    public ITeacherProfileRepository TeacherProfiles => services.GetRequiredService<ITeacherProfileRepository>();
    public ITeacherProfileLanguageRepository TeacherProfileLanguages => services.GetRequiredService<ITeacherProfileLanguageRepository>();
    public ICoursePublicProfileRepository CoursePublicProfiles => services.GetRequiredService<ICoursePublicProfileRepository>();
    public IReviewRepository Reviews => services.GetRequiredService<IReviewRepository>();
    public IPlacementRequestRepository PlacementRequests => services.GetRequiredService<IPlacementRequestRepository>();
    public ILiveSessionAgendaItemRepository LiveSessionAgendaItems => services.GetRequiredService<ILiveSessionAgendaItemRepository>();
    public ISessionRecordingRepository SessionRecordings => services.GetRequiredService<ISessionRecordingRepository>();
    public ISessionVocabularyItemRepository SessionVocabularyItems => services.GetRequiredService<ISessionVocabularyItemRepository>();
    public IStudentWordRepository StudentWords => services.GetRequiredService<IStudentWordRepository>();
    public ISessionGrammarItemRepository SessionGrammarItems => services.GetRequiredService<ISessionGrammarItemRepository>();
    public IStudentGrammarLessonRepository StudentGrammarLessons => services.GetRequiredService<IStudentGrammarLessonRepository>();
    public ISessionFeedbackRepository SessionFeedbacks => services.GetRequiredService<ISessionFeedbackRepository>();
    public IModuleItemCompletionRepository ModuleItemCompletions => services.GetRequiredService<IModuleItemCompletionRepository>();
    public IGrammarPracticeQuestionRepository GrammarPracticeQuestions => services.GetRequiredService<IGrammarPracticeQuestionRepository>();
    public IAnnouncementBarRepository AnnouncementBars => services.GetRequiredService<IAnnouncementBarRepository>();
    public IThemeSettingRepository ThemeSettings => services.GetRequiredService<IThemeSettingRepository>();
    public IFaqRepository Faqs => services.GetRequiredService<IFaqRepository>();
    public IVocabularyWordRepository VocabularyWords => services.GetRequiredService<IVocabularyWordRepository>();
    public IContactRequestRepository ContactRequests => services.GetRequiredService<IContactRequestRepository>();
    public IChatMessageRepository ChatMessages => services.GetRequiredService<IChatMessageRepository>();
    public IClassMaterialRepository ClassMaterials => services.GetRequiredService<IClassMaterialRepository>();
    public IClassModuleRepository ClassModules => services.GetRequiredService<IClassModuleRepository>();
    public IClassModuleItemRepository ClassModuleItems => services.GetRequiredService<IClassModuleItemRepository>();
    public IClassAssignmentRepository ClassAssignments => services.GetRequiredService<IClassAssignmentRepository>();
    public IAssignmentSubmissionRepository AssignmentSubmissions => services.GetRequiredService<IAssignmentSubmissionRepository>();
    public IClassQuizRepository ClassQuizzes => services.GetRequiredService<IClassQuizRepository>();
    public IQuizQuestionRepository QuizQuestions => services.GetRequiredService<IQuizQuestionRepository>();
    public IQuizChoiceRepository QuizChoices => services.GetRequiredService<IQuizChoiceRepository>();
    public IQuizAttemptRepository QuizAttempts => services.GetRequiredService<IQuizAttemptRepository>();
    public IQuizAttemptAnswerRepository QuizAttemptAnswers => services.GetRequiredService<IQuizAttemptAnswerRepository>();
    public IQuestionBankItemRepository QuestionBankItems => services.GetRequiredService<IQuestionBankItemRepository>();
    public IQuestionBankChoiceRepository QuestionBankChoices => services.GetRequiredService<IQuestionBankChoiceRepository>();
    public IAcademicTermRepository AcademicTerms => services.GetRequiredService<IAcademicTermRepository>();
    public IAcademicProgramRepository AcademicPrograms => services.GetRequiredService<IAcademicProgramRepository>();
    public ICourseRepository Courses => services.GetRequiredService<ICourseRepository>();
    public IPlacementTestRepository PlacementTests => services.GetRequiredService<IPlacementTestRepository>();
    public IPlacementQuestionRepository PlacementQuestions => services.GetRequiredService<IPlacementQuestionRepository>();
    public IPlacementChoiceRepository PlacementChoices => services.GetRequiredService<IPlacementChoiceRepository>();
    public IPlacementAttemptRepository PlacementAttempts => services.GetRequiredService<IPlacementAttemptRepository>();
    public IPlacementAttemptAnswerRepository PlacementAttemptAnswers => services.GetRequiredService<IPlacementAttemptAnswerRepository>();
    public IClassAnnouncementRepository ClassAnnouncements => services.GetRequiredService<IClassAnnouncementRepository>();
    public IInAppNotificationRepository InAppNotifications => services.GetRequiredService<IInAppNotificationRepository>();
    public IEmailNotificationLogRepository EmailNotificationLogs => services.GetRequiredService<IEmailNotificationLogRepository>();
    public IWaitlistEntryRepository WaitlistEntries => services.GetRequiredService<IWaitlistEntryRepository>();
    public IGradebookWeightPolicyRepository GradebookWeightPolicies => services.GetRequiredService<IGradebookWeightPolicyRepository>();
    public IFeePlanRepository FeePlans => services.GetRequiredService<IFeePlanRepository>();
    public IInvoiceRepository Invoices => services.GetRequiredService<IInvoiceRepository>();
    public IInvoiceLineItemRepository InvoiceLineItems => services.GetRequiredService<IInvoiceLineItemRepository>();
    public IPaymentRecordRepository PaymentRecords => services.GetRequiredService<IPaymentRecordRepository>();
    public IInvoiceDiscountChangeRepository InvoiceDiscountChanges => services.GetRequiredService<IInvoiceDiscountChangeRepository>();
    public ICreditNoteRepository CreditNotes => services.GetRequiredService<ICreditNoteRepository>();
    public IInvoiceVoidChangeRepository InvoiceVoidChanges => services.GetRequiredService<IInvoiceVoidChangeRepository>();
    public IOnlinePaymentIntentRepository OnlinePaymentIntents => services.GetRequiredService<IOnlinePaymentIntentRepository>();
    public IAuditLogRepository AuditLogs => services.GetRequiredService<IAuditLogRepository>();
    public ICertificateRepository Certificates => services.GetRequiredService<ICertificateRepository>();

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        services.GetRequiredService<Persistence.AppDbContext>().SaveChangesAsync(cancellationToken);
}