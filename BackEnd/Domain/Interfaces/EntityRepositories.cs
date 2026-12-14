using LanguageInstitute.Domain.Entities;

namespace LanguageInstitute.Domain.Interfaces;

public interface ISurveyQuestionRepository : IRepository<SurveyQuestion> { }
public interface IMidcourseSurveyRepository : IRepository<MidcourseSurvey> { }
public interface ISurveySubmissionRepository : IRepository<SurveySubmission> { }
public interface IRoleRepository : IRepository<Role> { }
public interface IUserRepository : IRepository<User> { }
public interface IRefreshTokenRepository : IRepository<RefreshToken> { }
public interface ICourseClassRepository : IRepository<CourseClass>
{
    // Persistence owns the transitional storage detail; direct Program consumers
    // must not query an operational Course column on the final model.
    bool HasLegacyCourseLink { get; }
    IQueryable<CourseClass> DirectProgramClasses();
}
public interface IClassEnrollmentRepository : IRepository<ClassEnrollment> { }
public interface IEnrollmentStatusChangeRepository : IRepository<EnrollmentStatusChange> { }
public interface IClassScheduleRepository : IRepository<ClassSchedule> { }
public interface IClassSessionOccurrenceRepository : IRepository<ClassSessionOccurrence> { }
public interface IAttendanceRecordRepository : IRepository<AttendanceRecord> { }
public interface ILiveSessionRepository : IRepository<LiveSession> { }
public interface ILiveSessionParticipantRepository : IRepository<LiveSessionParticipant> { }
public interface ILibraryItemRepository : IRepository<LibraryItem> { }
public interface IGrammarLessonRepository : IRepository<GrammarLesson> { }
public interface IArticleRepository : IRepository<Article> { }
public interface ITagRepository : IRepository<Tag> { }
public interface ITeacherProfileRepository : IRepository<TeacherProfile> { }
public interface ITeacherProfileLanguageRepository : IRepository<TeacherProfileLanguage> { }
public interface ICoursePublicProfileRepository : IRepository<CoursePublicProfile> { }
public interface IReviewRepository : IRepository<Review> { }
public interface IPlacementRequestRepository : IRepository<PlacementRequest> { }
public interface IChatMessageRepository : IRepository<ChatMessage> { }
public interface IClassMaterialRepository : IRepository<ClassMaterial> { }
public interface IClassModuleRepository : IRepository<ClassModule> { }
public interface IClassModuleItemRepository : IRepository<ClassModuleItem> { }
public interface IClassAssignmentRepository : IRepository<ClassAssignment> { }
public interface IAssignmentSubmissionRepository : IRepository<AssignmentSubmission> { }
public interface IClassQuizRepository : IRepository<ClassQuiz> { }
public interface IQuizQuestionRepository : IRepository<QuizQuestion> { }
public interface IQuizChoiceRepository : IRepository<QuizChoice> { }
public interface IQuizAttemptRepository : IRepository<QuizAttempt> { }
public interface IQuizAttemptAnswerRepository : IRepository<QuizAttemptAnswer> { }
public interface IQuestionBankItemRepository : IRepository<QuestionBankItem> { }
public interface IQuestionBankChoiceRepository : IRepository<QuestionBankChoice> { }
public interface IAcademicTermRepository : IRepository<AcademicTerm> { }
public interface IAcademicProgramRepository : IRepository<AcademicProgram> { }
public interface ICourseRepository : IRepository<Course> { }
public interface IPlacementTestRepository : IRepository<PlacementTest> { }
public interface IPlacementQuestionRepository : IRepository<PlacementQuestion> { }
public interface IPlacementChoiceRepository : IRepository<PlacementChoice> { }
public interface IPlacementAttemptRepository : IRepository<PlacementAttempt> { }
public interface IPlacementAttemptAnswerRepository : IRepository<PlacementAttemptAnswer> { }
public interface IClassAnnouncementRepository : IRepository<ClassAnnouncement> { }
public interface INotificationBroadcastRepository : IRepository<NotificationBroadcast> { }
public interface IInAppNotificationRepository : IRepository<InAppNotification> { }
public interface IEmailNotificationLogRepository : IRepository<EmailNotificationLog> { }
public interface IWebPushSubscriptionRepository : IRepository<WebPushSubscription> { }
public interface INotificationPreferenceRepository : IRepository<NotificationPreference> { }
public interface IWaitlistEntryRepository : IRepository<WaitlistEntry> { }
public interface IGradebookWeightPolicyRepository : IRepository<GradebookWeightPolicy> { }
public interface IFeePlanRepository : IRepository<FeePlan> { }
public interface IInvoiceRepository : IRepository<Invoice> { }
public interface IInvoiceLineItemRepository : IRepository<InvoiceLineItem> { }
public interface IPaymentRecordRepository : IRepository<PaymentRecord> { }
public interface IInvoiceDiscountChangeRepository : IRepository<InvoiceDiscountChange> { }
public interface ICreditNoteRepository : IRepository<CreditNote> { }
public interface IInvoiceVoidChangeRepository : IRepository<InvoiceVoidChange> { }
public interface IOnlinePaymentIntentRepository : IRepository<OnlinePaymentIntent> { }
public interface IAuditLogRepository : IRepository<AuditLog> { }
public interface ICertificateRepository : IRepository<Certificate> { }
public interface ILiveSessionAgendaItemRepository : IRepository<LiveSessionAgendaItem> { }
public interface ISessionRecordingRepository : IRepository<SessionRecording> { }
public interface ISessionVocabularyItemRepository : IRepository<SessionVocabularyItem> { }
public interface IStudentWordRepository : IRepository<StudentWord> { }
public interface ISessionGrammarItemRepository : IRepository<SessionGrammarItem> { }
public interface IStudentGrammarLessonRepository : IRepository<StudentGrammarLesson> { }
public interface ISessionFeedbackRepository : IRepository<SessionFeedback> { }
public interface IModuleItemCompletionRepository : IRepository<ModuleItemCompletion> { }
public interface IGrammarPracticeQuestionRepository : IRepository<GrammarPracticeQuestion> { }
public interface IAnnouncementBarRepository : IRepository<AnnouncementBar> { }
public interface IThemeSettingRepository : IRepository<ThemeSetting> { }
public interface ICustomFontRepository : IRepository<CustomFont> { }
public interface IFaqRepository : IRepository<Faq> { }
public interface IVocabularyWordRepository : IRepository<VocabularyWord> { }
public interface IContentLanguageRepository : IRepository<ContentLanguage> { }
public interface IContactRequestRepository : IRepository<ContactRequest> { }
public interface ISiteFeedbackRepository : IRepository<SiteFeedback> { }
