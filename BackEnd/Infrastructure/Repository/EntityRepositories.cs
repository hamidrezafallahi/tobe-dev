using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Interfaces;
using LanguageInstitute.Infrastructure.Persistence;

namespace LanguageInstitute.Infrastructure.Repository;

public sealed class SurveyQuestionRepository(AppDbContext context) : Repository<SurveyQuestion>(context), ISurveyQuestionRepository { }
public sealed class MidcourseSurveyRepository(AppDbContext context) : Repository<MidcourseSurvey>(context), IMidcourseSurveyRepository { }
public sealed class SurveySubmissionRepository(AppDbContext context) : Repository<SurveySubmission>(context), ISurveySubmissionRepository { }
public sealed class RoleRepository(AppDbContext context) : Repository<Role>(context), IRoleRepository { }
public sealed class UserRepository(AppDbContext context) : Repository<User>(context), IUserRepository { }
public sealed class RefreshTokenRepository(AppDbContext context) : Repository<RefreshToken>(context), IRefreshTokenRepository { }
public sealed class CourseClassRepository(AppDbContext context) : Repository<CourseClass>(context), ICourseClassRepository
{
    public bool HasLegacyCourseLink => Context.Model.FindEntityType(typeof(CourseClass))!
        .FindProperty(nameof(CourseClass.CourseId)) is not null;
    public IQueryable<CourseClass> DirectProgramClasses()
    {
        var query = Query(c => c.ProgramId != null);
        return HasLegacyCourseLink ? query.Where(c => c.CourseId == null) : query;
    }
}
public sealed class ClassEnrollmentRepository(AppDbContext context) : Repository<ClassEnrollment>(context), IClassEnrollmentRepository { }
public sealed class EnrollmentStatusChangeRepository(AppDbContext context) : Repository<EnrollmentStatusChange>(context), IEnrollmentStatusChangeRepository { }
public sealed class ClassScheduleRepository(AppDbContext context) : Repository<ClassSchedule>(context), IClassScheduleRepository { }
public sealed class ClassSessionOccurrenceRepository(AppDbContext context) : Repository<ClassSessionOccurrence>(context), IClassSessionOccurrenceRepository { }
public sealed class AttendanceRecordRepository(AppDbContext context) : Repository<AttendanceRecord>(context), IAttendanceRecordRepository { }
public sealed class LiveSessionRepository(AppDbContext context) : Repository<LiveSession>(context), ILiveSessionRepository { }
public sealed class LiveSessionParticipantRepository(AppDbContext context) : Repository<LiveSessionParticipant>(context), ILiveSessionParticipantRepository { }
public sealed class LibraryItemRepository(AppDbContext context) : Repository<LibraryItem>(context), ILibraryItemRepository { }
public sealed class GrammarLessonRepository(AppDbContext context) : Repository<GrammarLesson>(context), IGrammarLessonRepository { }
public sealed class ArticleRepository(AppDbContext context) : Repository<Article>(context), IArticleRepository { }
public sealed class TagRepository(AppDbContext context) : Repository<Tag>(context), ITagRepository { }
public sealed class TeacherProfileRepository(AppDbContext context) : Repository<TeacherProfile>(context), ITeacherProfileRepository { }
public sealed class TeacherProfileLanguageRepository(AppDbContext context) : Repository<TeacherProfileLanguage>(context), ITeacherProfileLanguageRepository { }
public sealed class CoursePublicProfileRepository(AppDbContext context) : Repository<CoursePublicProfile>(context), ICoursePublicProfileRepository { }
public sealed class ReviewRepository(AppDbContext context) : Repository<Review>(context), IReviewRepository { }
public sealed class PlacementRequestRepository(AppDbContext context) : Repository<PlacementRequest>(context), IPlacementRequestRepository { }
public sealed class ChatMessageRepository(AppDbContext context) : Repository<ChatMessage>(context), IChatMessageRepository { }
public sealed class ClassMaterialRepository(AppDbContext context) : Repository<ClassMaterial>(context), IClassMaterialRepository { }
public sealed class ClassModuleRepository(AppDbContext context) : Repository<ClassModule>(context), IClassModuleRepository { }
public sealed class ClassModuleItemRepository(AppDbContext context) : Repository<ClassModuleItem>(context), IClassModuleItemRepository { }
public sealed class ClassAssignmentRepository(AppDbContext context) : Repository<ClassAssignment>(context), IClassAssignmentRepository { }
public sealed class AssignmentSubmissionRepository(AppDbContext context) : Repository<AssignmentSubmission>(context), IAssignmentSubmissionRepository { }
public sealed class ClassQuizRepository(AppDbContext context) : Repository<ClassQuiz>(context), IClassQuizRepository { }
public sealed class QuizQuestionRepository(AppDbContext context) : Repository<QuizQuestion>(context), IQuizQuestionRepository { }
public sealed class QuizChoiceRepository(AppDbContext context) : Repository<QuizChoice>(context), IQuizChoiceRepository { }
public sealed class QuizAttemptRepository(AppDbContext context) : Repository<QuizAttempt>(context), IQuizAttemptRepository { }
public sealed class QuizAttemptAnswerRepository(AppDbContext context) : Repository<QuizAttemptAnswer>(context), IQuizAttemptAnswerRepository { }
public sealed class QuestionBankItemRepository(AppDbContext context) : Repository<QuestionBankItem>(context), IQuestionBankItemRepository { }
public sealed class QuestionBankChoiceRepository(AppDbContext context) : Repository<QuestionBankChoice>(context), IQuestionBankChoiceRepository { }
public sealed class AcademicTermRepository(AppDbContext context) : Repository<AcademicTerm>(context), IAcademicTermRepository { }
public sealed class AcademicProgramRepository(AppDbContext context) : Repository<AcademicProgram>(context), IAcademicProgramRepository { }
public sealed class CourseRepository(AppDbContext context) : Repository<Course>(context), ICourseRepository { }
public sealed class PlacementTestRepository(AppDbContext context) : Repository<PlacementTest>(context), IPlacementTestRepository { }
public sealed class PlacementQuestionRepository(AppDbContext context) : Repository<PlacementQuestion>(context), IPlacementQuestionRepository { }
public sealed class PlacementChoiceRepository(AppDbContext context) : Repository<PlacementChoice>(context), IPlacementChoiceRepository { }
public sealed class PlacementAttemptRepository(AppDbContext context) : Repository<PlacementAttempt>(context), IPlacementAttemptRepository { }
public sealed class PlacementAttemptAnswerRepository(AppDbContext context) : Repository<PlacementAttemptAnswer>(context), IPlacementAttemptAnswerRepository { }
public sealed class ClassAnnouncementRepository(AppDbContext context) : Repository<ClassAnnouncement>(context), IClassAnnouncementRepository { }
public sealed class NotificationBroadcastRepository(AppDbContext context) : Repository<NotificationBroadcast>(context), INotificationBroadcastRepository { }
public sealed class InAppNotificationRepository(AppDbContext context) : Repository<InAppNotification>(context), IInAppNotificationRepository { }
public sealed class EmailNotificationLogRepository(AppDbContext context) : Repository<EmailNotificationLog>(context), IEmailNotificationLogRepository { }
public sealed class WebPushSubscriptionRepository(AppDbContext context) : Repository<WebPushSubscription>(context), IWebPushSubscriptionRepository { }
public sealed class NotificationPreferenceRepository(AppDbContext context) : Repository<NotificationPreference>(context), INotificationPreferenceRepository { }
public sealed class WaitlistEntryRepository(AppDbContext context) : Repository<WaitlistEntry>(context), IWaitlistEntryRepository { }
public sealed class GradebookWeightPolicyRepository(AppDbContext context) : Repository<GradebookWeightPolicy>(context), IGradebookWeightPolicyRepository { }
public sealed class FeePlanRepository(AppDbContext context) : Repository<FeePlan>(context), IFeePlanRepository { }
public sealed class InvoiceRepository(AppDbContext context) : Repository<Invoice>(context), IInvoiceRepository { }
public sealed class InvoiceLineItemRepository(AppDbContext context) : Repository<InvoiceLineItem>(context), IInvoiceLineItemRepository { }
public sealed class PaymentRecordRepository(AppDbContext context) : Repository<PaymentRecord>(context), IPaymentRecordRepository { }
public sealed class InvoiceDiscountChangeRepository(AppDbContext context) : Repository<InvoiceDiscountChange>(context), IInvoiceDiscountChangeRepository { }
public sealed class CreditNoteRepository(AppDbContext context) : Repository<CreditNote>(context), ICreditNoteRepository { }
public sealed class InvoiceVoidChangeRepository(AppDbContext context) : Repository<InvoiceVoidChange>(context), IInvoiceVoidChangeRepository { }
public sealed class OnlinePaymentIntentRepository(AppDbContext context) : Repository<OnlinePaymentIntent>(context), IOnlinePaymentIntentRepository { }
public sealed class AuditLogRepository(AppDbContext context) : Repository<AuditLog>(context), IAuditLogRepository { }
public sealed class CertificateRepository(AppDbContext context) : Repository<Certificate>(context), ICertificateRepository { }
public sealed class LiveSessionAgendaItemRepository(AppDbContext context) : Repository<LiveSessionAgendaItem>(context), ILiveSessionAgendaItemRepository { }
public sealed class SessionRecordingRepository(AppDbContext context) : Repository<SessionRecording>(context), ISessionRecordingRepository { }
public sealed class SessionVocabularyItemRepository(AppDbContext context) : Repository<SessionVocabularyItem>(context), ISessionVocabularyItemRepository { }
public sealed class StudentWordRepository(AppDbContext context) : Repository<StudentWord>(context), IStudentWordRepository { }
public sealed class SessionGrammarItemRepository(AppDbContext context) : Repository<SessionGrammarItem>(context), ISessionGrammarItemRepository { }
public sealed class StudentGrammarLessonRepository(AppDbContext context) : Repository<StudentGrammarLesson>(context), IStudentGrammarLessonRepository { }
public sealed class SessionFeedbackRepository(AppDbContext context) : Repository<SessionFeedback>(context), ISessionFeedbackRepository { }
public sealed class ModuleItemCompletionRepository(AppDbContext context) : Repository<ModuleItemCompletion>(context), IModuleItemCompletionRepository { }
public sealed class GrammarPracticeQuestionRepository(AppDbContext context) : Repository<GrammarPracticeQuestion>(context), IGrammarPracticeQuestionRepository { }
public sealed class AnnouncementBarRepository(AppDbContext context) : Repository<AnnouncementBar>(context), IAnnouncementBarRepository { }
public sealed class ThemeSettingRepository(AppDbContext context) : Repository<ThemeSetting>(context), IThemeSettingRepository { }
public sealed class CustomFontRepository(AppDbContext context) : Repository<CustomFont>(context), ICustomFontRepository { }
public sealed class FaqRepository(AppDbContext context) : Repository<Faq>(context), IFaqRepository { }
public sealed class VocabularyWordRepository(AppDbContext context) : Repository<VocabularyWord>(context), IVocabularyWordRepository { }
public sealed class ContentLanguageRepository(AppDbContext context) : Repository<ContentLanguage>(context), IContentLanguageRepository { }
public sealed class ContactRequestRepository(AppDbContext context) : Repository<ContactRequest>(context), IContactRequestRepository { }
public sealed class SiteFeedbackRepository(AppDbContext context) : Repository<SiteFeedback>(context), ISiteFeedbackRepository { }
