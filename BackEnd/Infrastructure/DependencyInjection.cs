using LanguageInstitute.Application.Common.Settings;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Infrastructure.Persistence;
using LanguageInstitute.Infrastructure.Services;
using LanguageInstitute.Infrastructure.Repository;
using LanguageInstitute.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.DataProtection;

namespace LanguageInstitute.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<ISurveyQuestionRepository, SurveyQuestionRepository>();
        services.AddScoped<IMidcourseSurveyRepository, MidcourseSurveyRepository>();
        services.AddScoped<ISurveySubmissionRepository, SurveySubmissionRepository>();
        AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

        services.AddScoped<ISeoOpsService, SeoOpsService>();
        services.AddScoped<IPublicAnalyticsService, PublicAnalyticsService>();
        services.AddHttpClient("SeoHealth", c => c.Timeout = TimeSpan.FromSeconds(10))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddMemoryCache();
        services.AddHttpClient(LanguageInstitute.Infrastructure.Services.IndexNowService.HttpClientName, client =>
        {
            client.Timeout = TimeSpan.FromSeconds(configuration.GetValue("IndexNow:TimeoutSeconds", 10));
            client.DefaultRequestHeaders.UserAgent.ParseAdd("TOBE-IndexNow/1.0");
        });
        services.AddSingleton<LanguageInstitute.Infrastructure.Services.IndexNowService>();
        services.AddScoped<LanguageInstitute.Application.Common.Interfaces.IIndexNowNotifier, LanguageInstitute.Infrastructure.Services.IndexNowNotifier>();
        services.AddScoped<IndexNowSaveChangesInterceptor>();
        services.AddDbContext<AppDbContext>((sp, options) =>
        {
            options.UseNpgsql(configuration.GetConnectionString("DefaultConnection"));
            options.AddInterceptors(
                sp.GetRequiredService<IndexNowSaveChangesInterceptor>());
            // Model drift must fail startup; do not suppress PendingModelChangesWarning.
        });

        services.AddScoped<Domain.Interfaces.IUnitOfWork, UnitOfWork>();
        services.AddScoped<IUserManagementWriteScope, UserManagementWriteScope>();
        services.AddScoped<IClassPlanningWriteScope, ClassPlanningWriteScope>();
        services.AddScoped<LanguageInstitute.Application.Capabilities.StudioArticles.IStudioArticleWriteScope, StudioArticleWriteScope>();
        services.AddScoped<UserLifecycleSql>();
        services.AddScoped<IUserLifecycleService, UserLifecycleService>();
        services.AddSingleton<LanguageInstitute.Application.Common.Identity.LoginAttemptGate>();
        services.AddScoped<IRoleRepository, RoleRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<IClassRepository, ClassRepository>();
        services.AddScoped<IClassEnrollmentRepository, ClassEnrollmentRepository>();
        services.AddScoped<IEnrollmentStatusChangeRepository, EnrollmentStatusChangeRepository>();
        services.AddScoped<IClassScheduleRepository, ClassScheduleRepository>();
        services.AddScoped<IClassSessionOccurrenceRepository, ClassSessionOccurrenceRepository>();
        services.AddScoped<IAttendanceRecordRepository, AttendanceRecordRepository>();
        services.AddScoped<ILiveSessionRepository, LiveSessionRepository>();
        services.AddScoped<ILiveSessionParticipantRepository, LiveSessionParticipantRepository>();
        services.AddScoped<ILibraryItemRepository, LibraryItemRepository>();
        services.AddScoped<IGrammarLessonRepository, GrammarLessonRepository>();
        services.AddScoped<IArticleRepository, ArticleRepository>();
        services.AddScoped<ITagRepository, TagRepository>();
        services.AddScoped<ITeacherProfileRepository, TeacherProfileRepository>();
        services.AddScoped<ITeacherProfileLanguageRepository, TeacherProfileLanguageRepository>();
        services.AddScoped<IReviewRepository, ReviewRepository>();
        services.AddScoped<IPlacementRequestRepository, PlacementRequestRepository>();
        services.AddScoped<ILiveSessionAgendaItemRepository, LiveSessionAgendaItemRepository>();
        services.AddScoped<ISessionRecordingRepository, SessionRecordingRepository>();
        services.AddScoped<ISessionVocabularyItemRepository, SessionVocabularyItemRepository>();
        services.AddScoped<IStudentWordRepository, StudentWordRepository>();
        services.AddScoped<ISessionGrammarItemRepository, SessionGrammarItemRepository>();
        services.AddScoped<IStudentGrammarLessonRepository, StudentGrammarLessonRepository>();
        services.AddScoped<ISessionFeedbackRepository, SessionFeedbackRepository>();
        services.AddScoped<IModuleItemCompletionRepository, ModuleItemCompletionRepository>();
        services.AddScoped<IGrammarPracticeQuestionRepository, GrammarPracticeQuestionRepository>();
        services.AddScoped<IAnnouncementBarRepository, AnnouncementBarRepository>();
        services.AddScoped<IThemeSettingRepository, ThemeSettingRepository>();
        services.AddScoped<ICustomFontRepository, CustomFontRepository>();
        services.AddScoped<IFaqRepository, FaqRepository>();
        services.AddScoped<IVocabularyWordRepository, VocabularyWordRepository>();
        services.AddScoped<IContentLanguageRepository, ContentLanguageRepository>();
        services.AddScoped<IContactRequestRepository, ContactRequestRepository>();
        services.AddScoped<ISiteFeedbackRepository, SiteFeedbackRepository>();
        services.AddScoped<IChatMessageRepository, ChatMessageRepository>();
        services.AddScoped<IClassMaterialRepository, ClassMaterialRepository>();
        services.AddScoped<IClassModuleRepository, ClassModuleRepository>();
        services.AddScoped<IClassModuleItemRepository, ClassModuleItemRepository>();
        services.AddScoped<IClassAssignmentRepository, ClassAssignmentRepository>();
        services.AddScoped<IAssignmentSubmissionRepository, AssignmentSubmissionRepository>();
        services.AddScoped<IClassQuizRepository, ClassQuizRepository>();
        services.AddScoped<IQuizQuestionRepository, QuizQuestionRepository>();
        services.AddScoped<IQuizChoiceRepository, QuizChoiceRepository>();
        services.AddScoped<IQuizAttemptRepository, QuizAttemptRepository>();
        services.AddScoped<IQuizAttemptAnswerRepository, QuizAttemptAnswerRepository>();
        services.AddScoped<IQuestionBankItemRepository, QuestionBankItemRepository>();
        services.AddScoped<IQuestionBankChoiceRepository, QuestionBankChoiceRepository>();
        services.AddScoped<IAcademicTermRepository, AcademicTermRepository>();
        services.AddScoped<ICourseRepository, CourseRepository>();
        services.AddScoped<IPlacementTestRepository, PlacementTestRepository>();
        services.AddScoped<IPlacementQuestionRepository, PlacementQuestionRepository>();
        services.AddScoped<IPlacementChoiceRepository, PlacementChoiceRepository>();
        services.AddScoped<IPlacementAttemptRepository, PlacementAttemptRepository>();
        services.AddScoped<IPlacementAttemptAnswerRepository, PlacementAttemptAnswerRepository>();
        services.AddScoped<IClassAnnouncementRepository, ClassAnnouncementRepository>();
        services.AddScoped<INotificationBroadcastRepository, NotificationBroadcastRepository>();
        services.AddScoped<IInAppNotificationRepository, InAppNotificationRepository>();
        services.AddScoped<IEmailNotificationLogRepository, EmailNotificationLogRepository>();
        services.AddScoped<IWebPushSubscriptionRepository, WebPushSubscriptionRepository>();
        services.AddScoped<INotificationPreferenceRepository, NotificationPreferenceRepository>();
        services.AddScoped<IWaitlistEntryRepository, WaitlistEntryRepository>();
        services.AddScoped<IGradebookWeightPolicyRepository, GradebookWeightPolicyRepository>();
        services.AddScoped<IFeePlanRepository, FeePlanRepository>();
        services.AddScoped<IInvoiceRepository, InvoiceRepository>();
        services.AddScoped<IInvoiceLineItemRepository, InvoiceLineItemRepository>();
        services.AddScoped<IPaymentRecordRepository, PaymentRecordRepository>();
        services.AddScoped<IInvoiceDiscountChangeRepository, InvoiceDiscountChangeRepository>();
        services.AddScoped<ICreditNoteRepository, CreditNoteRepository>();
        services.AddScoped<IInvoiceVoidChangeRepository, InvoiceVoidChangeRepository>();
        services.AddScoped<IOnlinePaymentIntentRepository, OnlinePaymentIntentRepository>();
        services.AddScoped<IAuditLogRepository, AuditLogRepository>();
        services.AddScoped<ICertificateRepository, CertificateRepository>();
        services.AddScoped<IAuditLogWriter, AuditLogWriter>();
        services.AddSingleton<IPaymentWebhookAuthenticator, KartikWebhookAuthenticator>();
        var dataProtection = services.AddDataProtection().SetApplicationName("TOBE");
        if (configuration["DataProtection:KeyRingPath"] is { Length: > 0 } keyRingPath)
            dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keyRingPath));
        services.AddHttpClient<IPaymentProvider, KartikPaymentProvider>(client => client.Timeout = TimeSpan.FromSeconds(7));
        services.AddScoped<IPaymentSettingsProtector, PaymentSettingsProtector>();
        services.AddScoped<IPaymentProviderSettingRepository, PaymentProviderSettingRepository>();
        services.AddScoped<IPaymentTransactionRepository, PaymentTransactionRepository>();
        services.AddScoped<IJwtService, JwtService>();
        services.AddScoped<IPasswordHasherService, PasswordHasherService>();
        services.AddScoped<ISubmissionFileStore, LocalSubmissionFileStore>();
        services.AddSingleton<IRecordingFileStore, LocalRecordingFileStore>();
        services.Configure<RecordingOptions>(configuration.GetSection(RecordingOptions.SectionName));
        services.AddSingleton<IMediaConverter, FfmpegMediaConverter>();
        services.AddScoped<ISiteMediaStore, LocalSiteMediaStore>();
        // Singleton: backup, restore and the schedule share one lock, and the scheduler runs outside any request scope.
        services.AddSingleton<IBackupService, PostgresBackupService>();
        services.AddSingleton<IReceiptPdfGenerator, QuestReceiptPdfGenerator>();
        services.AddSingleton<IInvoicePdfGenerator, QuestInvoicePdfGenerator>();
        services.AddSingleton<ICertificatePdfGenerator, QuestCertificatePdfGenerator>();

        services.Configure<BillingOptions>(configuration.GetSection(BillingOptions.SectionName));
        services.AddSingleton<IPostConfigureOptions<BillingOptions>, SandboxBillingEnvironmentPolicy>();
        services.Configure<CertificateOptions>(configuration.GetSection(CertificateOptions.SectionName));
        services.Configure<SmtpOptions>(configuration.GetSection(SmtpOptions.SectionName));
        services.Configure<RateLimitingOptions>(configuration.GetSection(RateLimitingOptions.SectionName));
        services.Configure<InstituteOptions>(configuration.GetSection(InstituteOptions.SectionName));
        services.Configure<WebPushOptions>(configuration.GetSection(WebPushOptions.SectionName));
        services.AddSingleton<NotificationQueue>();
        services.AddSingleton<INotificationQueue>(sp => sp.GetRequiredService<NotificationQueue>());
        if (configuration.GetSection(WebPushOptions.SectionName).Get<WebPushOptions>()?.IsConfigured == true)
            services.AddHttpClient<IPushSender, WebPushSender>();
        else
            services.AddScoped<IPushSender, NullPushSender>();
        services.Configure<SmsOptions>(configuration.GetSection(SmsOptions.SectionName));
        if (configuration.GetValue<bool>($"{SmsOptions.SectionName}:Enabled"))
            services.AddHttpClient<ISmsSender, KavenegarSmsSender>();
        else
            services.AddScoped<ISmsSender, NullSmsSender>();
        var smtpEnabled = configuration.GetValue<bool>($"{SmtpOptions.SectionName}:Enabled");
        if (smtpEnabled)
            services.AddScoped<IEmailSender, SmtpEmailSender>();
        else
            services.AddScoped<IEmailSender, NullEmailSender>();

        return services;
    }
}

// The current gateway implementation is synthetic. No configuration flag may enable it in production.
internal sealed class SandboxBillingEnvironmentPolicy(IHostEnvironment environment) : IPostConfigureOptions<BillingOptions>
{
    public void PostConfigure(string? name, BillingOptions options)
    {
        if (environment.IsProduction()) options.OnlineGatewayEnabled = false;
    }
}
