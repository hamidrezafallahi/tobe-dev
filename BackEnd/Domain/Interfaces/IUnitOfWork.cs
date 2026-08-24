namespace LanguageInstitute.Domain.Interfaces;

public interface IUnitOfWork
{
    IRoleRepository Roles { get; }
    IUserRepository Users { get; }
    IRefreshTokenRepository RefreshTokens { get; }
    ICourseClassRepository CourseClasses { get; }
    IClassEnrollmentRepository ClassEnrollments { get; }
    IEnrollmentStatusChangeRepository EnrollmentStatusChanges { get; }
    IClassScheduleRepository ClassSchedules { get; }
    IClassSessionOccurrenceRepository ClassSessionOccurrences { get; }
    IAttendanceRecordRepository AttendanceRecords { get; }
    ILiveSessionRepository LiveSessions { get; }
    ILiveSessionParticipantRepository LiveSessionParticipants { get; }
    ILibraryItemRepository LibraryItems { get; }
    IGrammarLessonRepository GrammarLessons { get; }
    IChatMessageRepository ChatMessages { get; }
    IClassMaterialRepository ClassMaterials { get; }
    IClassModuleRepository ClassModules { get; }
    IClassModuleItemRepository ClassModuleItems { get; }
    IClassAssignmentRepository ClassAssignments { get; }
    IAssignmentSubmissionRepository AssignmentSubmissions { get; }
    IClassQuizRepository ClassQuizzes { get; }
    IQuizQuestionRepository QuizQuestions { get; }
    IQuizChoiceRepository QuizChoices { get; }
    IQuizAttemptRepository QuizAttempts { get; }
    IQuizAttemptAnswerRepository QuizAttemptAnswers { get; }
    IQuestionBankItemRepository QuestionBankItems { get; }
    IQuestionBankChoiceRepository QuestionBankChoices { get; }
    IAcademicTermRepository AcademicTerms { get; }
    IAcademicProgramRepository AcademicPrograms { get; }
    ICourseRepository Courses { get; }
    IPlacementTestRepository PlacementTests { get; }
    IPlacementQuestionRepository PlacementQuestions { get; }
    IPlacementChoiceRepository PlacementChoices { get; }
    IPlacementAttemptRepository PlacementAttempts { get; }
    IPlacementAttemptAnswerRepository PlacementAttemptAnswers { get; }
    IClassAnnouncementRepository ClassAnnouncements { get; }
    IInAppNotificationRepository InAppNotifications { get; }
    IEmailNotificationLogRepository EmailNotificationLogs { get; }
    IWaitlistEntryRepository WaitlistEntries { get; }
    IGradebookWeightPolicyRepository GradebookWeightPolicies { get; }
    IFeePlanRepository FeePlans { get; }
    IInvoiceRepository Invoices { get; }
    IInvoiceLineItemRepository InvoiceLineItems { get; }
    IPaymentRecordRepository PaymentRecords { get; }
    IInvoiceDiscountChangeRepository InvoiceDiscountChanges { get; }
    ICreditNoteRepository CreditNotes { get; }
    IInvoiceVoidChangeRepository InvoiceVoidChanges { get; }
    IOnlinePaymentIntentRepository OnlinePaymentIntents { get; }
    IAuditLogRepository AuditLogs { get; }
    ICertificateRepository Certificates { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}