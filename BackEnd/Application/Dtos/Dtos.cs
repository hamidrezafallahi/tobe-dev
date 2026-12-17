using LanguageInstitute.Domain.Enums;

namespace LanguageInstitute.Application.Dtos;

public record AuthTokensDto(
    string AccessToken,
    string RefreshToken,
    DateTime AccessTokenExpiresAt,
    bool MustChangePassword);

public record UserDto(
    int Id,
    string Email,
    string FullName,
    string? Phone,
    string Role,
    bool IsActive,
    bool MustChangePassword,
    string FirstName,
    string LastName);

public record IceServerDto(string Urls, string? Username, string? Credential);

public record IceServersDto(IReadOnlyList<IceServerDto> IceServers);

/// <summary>P078 — packet-loss proxy sample from a classroom peer link.</summary>
public record SessionQualitySampleDto(
    DateTime AtUtc,
    int SessionId,
    int ReporterUserId,
    string PeerConnectionId,
    int PeerUserId,
    double PacketLossPercent,
    long PacketsLost,
    long PacketsReceived,
    double? RttMs);

public record SessionQualitySamplesDto(IReadOnlyList<SessionQualitySampleDto> Samples);

public record AuditLogDto(
    int Id,
    int? ActorUserId,
    string? ActorName,
    string Action,
    string EntityType,
    int EntityId,
    string? BeforeJson,
    string? AfterJson,
    DateTime At);

public record SessionRecordingClassDto(int Id, string Title, int Count);
public record SessionRecordingPageDto(IReadOnlyList<SessionRecordingListItemDto> Records, int TotalCount, int PageNumber, int PageSize, IReadOnlyList<SessionRecordingClassDto> Classes);

public record AuditLogSearchResultDto(IReadOnlyList<AuditLogDto> Items, int? TotalCount = null, int? PageNumber = null, int? PageSize = null);

public record RoleDto(int Id, string Name);

public record CourseClassDto(
    int Id,
    string Title,
    string Level,
    int Capacity,
    int? TeacherUserId,
    string? TeacherName,
    bool IsActive,
    int EnrollmentCount,
    int TermId,
    string? TermName,
    string? TermCode,
    int? CourseId = null,
    string? CourseName = null,
    int WaitlistCount = 0,
    int PendingPaymentCount = 0,
    DateTime? NextSessionAtUtc = null,
    string DeliveryMode = "Online",
    string Format = "Group",
    int? ProgramId = null,
    int? PlannedSessionCount = null,
    int? SessionDurationMinutes = null,
    string? SyllabusSummary = null,
    string? ProgramName = null);

public record MyClassDto(
    int Id,
    string Title,
    string Level,
    int Capacity,
    int? TeacherUserId,
    string? TeacherName,
    bool IsActive,
    int EnrollmentCount,
    bool IsLive,
    int? SessionId,
    int TermId,
    string? TermName,
    string DeliveryMode = "Online",
    string Format = "Group");

public record ClassEnrollmentDto(
    int Id,
    int ClassId,
    int StudentUserId,
    string StudentName,
    string StudentEmail,
    string Status,
    DateTime EnrolledAt,
    DateTime? ActivatedAt,
    DateTime? DroppedAt,
    string? Notes);

public record EnrollmentTransferResultDto(
    ClassEnrollmentDto FromEnrollment,
    ClassEnrollmentDto ToEnrollment);

public record EnrollmentStatusChangeDto(
    int Id,
    int EnrollmentId,
    string? FromStatus,
    string ToStatus,
    string? Note,
    DateTime ChangedAt,
    int? ChangedBy);

public record ClassScheduleDto(
    int Id,
    int ClassId,
    DayOfWeek DayOfWeek,
    TimeOnly StartTime,
    TimeOnly EndTime,
    string? RoomOrOnlineNote,
    string? RecurringDescription);

public record ClassSessionOccurrenceDto(
    int Id,
    int ClassId,
    string? ClassTitle,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc,
    int SequenceNo,
    int? SourceScheduleId,
    string Status,
    int? LiveSessionId,
    string? TitleOverride,
    bool IsMakeup,
    // True only while this occurrence's room is open — LiveSessionId stays set after the class ends.
    bool IsLive = false,
    string DeliveryMode = "Online",
    // In-person only: the room noted on the weekly slot this session came from.
    string? Place = null);

public record ClassPlanningSummaryDto(
    int ClassId, bool IsActive, string? TermStatus, DateOnly? TermStartDate, DateOnly? TermEndDate,
    int? PlannedSessionCount, int? SessionDurationMinutes, int NonCancelledSessionCount,
    int CancelledSessionCount, int? RemainingSessionCount);

public record GenerateOccurrencesResultDto(
    int ClassId,
    int WeeksAhead,
    DateOnly FromDateUtc,
    DateOnly ToDateExclusiveUtc,
    int CreatedCount,
    int ExistingSkippedCount,
    List<ClassSessionOccurrenceDto> Occurrences,
    int? PlannedSessionCount = null,
    int? RemainingSessionCount = null,
    int NonCancelledSessionCount = 0);

public record GenerateMyOccurrencesResultDto(
    int WeeksAhead,
    int ClassesProcessed,
    int ClassesSkippedNoSchedule,
    int CreatedCount,
    int ExistingSkippedCount,
    List<string> SkippedClassTitles,
    List<OccurrenceGenerationFailureDto>? Failures = null);

public record OccurrenceGenerationFailureDto(int ClassId, string ClassTitle, int StatusCode, string? Error);

public record AttendanceRecordDto(
    int Id,
    int OccurrenceId,
    int ClassId,
    int StudentUserId,
    string StudentName,
    string StudentEmail,
    string Status,
    string Source,
    int? MarkedByUserId,
    DateTime MarkedAt,
    string? Note);

public record OccurrenceAttendanceRosterDto(
    int OccurrenceId,
    int ClassId,
    string? ClassTitle,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc,
    List<AttendanceRosterRowDto> Rows);

public record AttendanceRosterRowDto(
    int StudentUserId,
    string StudentName,
    string StudentEmail,
    int? AttendanceId,
    string? Status,
    string? Source,
    int? MarkedByUserId,
    DateTime? MarkedAt,
    string? Note);

public record AttendanceSuggestionRowDto(
    int StudentUserId,
    string StudentName,
    string StudentEmail,
    string SuggestedStatus,
    int PresentSeconds,
    int ThresholdSeconds,
    bool EverJoined,
    bool WillApply,
    string? SkipReason,
    string? ExistingStatus,
    string? ExistingSource);

public record AttendanceSuggestionsDto(
    int OccurrenceId,
    int ClassId,
    int? LiveSessionId,
    DateTime? LiveStartedAt,
    DateTime? LiveEndedAt,
    int SessionDurationSeconds,
    List<AttendanceSuggestionRowDto> Rows);

public record ConfirmAttendanceSuggestionsResultDto(
    int OccurrenceId,
    int AppliedCount,
    int SkippedManualCount,
    int SkippedOtherCount,
    List<AttendanceRecordDto> Applied);

public record ClassAttendanceReportRowDto(
    int OccurrenceId,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc,
    int SequenceNo,
    int StudentUserId,
    string StudentName,
    string StudentEmail,
    string? Status,
    string? Source,
    DateTime? MarkedAt,
    string? Note);

public record ClassAttendanceReportDto(
    int ClassId,
    string ClassTitle,
    DateTime? FromUtc,
    DateTime? ToUtc,
    int OccurrenceCount,
    int StudentCount,
    List<ClassAttendanceReportRowDto> Rows);

public record LiveSessionDto(
    int Id,
    int ClassId,
    string ClassTitle,
    int TeacherUserId,
    string TeacherName,
    string Status,
    DateTime StartedAt,
    DateTime? EndedAt,
    int MaxParticipants,
    string RoomCode,
    int ActiveParticipantCount,
    bool LockJoin = false,
    bool WaitingRoomEnabled = false,
    int? OccurrenceId = null,
    string RecordingStatus = "None",
    DateTime? RecordingStartedAt = null,
    DateTime? RecordingEndedAt = null,
    string? RecordingPath = null,
    string? RecordingFailureReason = null);

public record LiveSessionParticipantDto(
    int Id,
    int LiveSessionId,
    int UserId,
    string FullName,
    bool HasAudio,
    bool HasVideo,
    DateTime JoinedAt,
    DateTime? LeftAt,
    bool IsAdmitted = true);

/// <summary>Public class link state; Token is null while the link is off.</summary>
public record PublicLinkDto(int SessionId, string? Token);

/// <summary>Where a public link leads once the visitor has a pass.</summary>
public record PublicLinkJoinDto(int SessionId);

/// <summary>A guest's way into the class: the session plus tokens for an account that can reach only the classroom.</summary>
public record GuestJoinDto(int SessionId, string AccessToken, string RefreshToken, DateTime AccessTokenExpiresAt);

public record LibraryItemDto(
    int Id,
    string Title,
    string? Description,
    MediaType MediaType,
    string FilePath,
    string MimeType,
    int UploadedByUserId,
    string UploadedByName,
    DateTime CreatedAt);

/// <param name="PlaybackPath">Copy that plays on every device, when one was made (see LibraryItem.PlaybackPath).</param>
public record LibraryItemDownloadDto(string FilePath, string MimeType, string? PlaybackPath = null, string? PlaybackMimeType = null);

public record GrammarLessonListDto(
    int Id,
    string Title,
    string Slug,
    string Summary,
    string Level,
    bool IsPublished,
    string? ContentMd,
    int ReadMinutes = 1,
    bool HasPdf = false,
    int PracticeCount = 0,
    int LanguageId = 1);

public record GrammarLessonDto(
    int Id,
    string Title,
    string Slug,
    string Summary,
    string? ContentHtml,
    string? ContentMd,
    string? PdfPath,
    string Level,
    bool IsPublished,
    int ReadMinutes = 1,
    int? RelatedCourseId = null,
    string? RelatedCourseName = null,
    string? RelatedCourseLevel = null,
    IReadOnlyList<GrammarPracticeDto>? Practice = null,
    GrammarNeighborDto? Previous = null,
    GrammarNeighborDto? Next = null,
    int LanguageId = 1,
    int? RelatedProgramId = null,
    string? RelatedProgramName = null,
    bool RelatedProgramIsPublic = false);

public record ChatMessageDto(
    int Id,
    int LiveSessionId,
    int UserId,
    string UserName,
    string Body,
    DateTime SentAt,
    bool IsHidden = false);

public record ClassMaterialDto(int Id, int ClassId, int LibraryItemId, string LibraryItemTitle);

public record ClassModuleDto(
    int Id,
    int ClassId,
    string Title,
    int SortOrder,
    bool IsPublished);

public record ClassModuleContentItemDto(
    int Id,
    int ModuleId,
    int ClassId,
    ModuleContentType ContentType,
    int SortOrder,
    string Title,
    string? Slug,
    string? FilePath,
    MediaType? MediaType,
    bool? IsPublished,
    string? ExternalUrl = null,
    bool IsCompleted = false);

public record ClassLearningPathModuleDto(
    int Id,
    int ClassId,
    string Title,
    int SortOrder,
    bool IsPublished,
    IReadOnlyList<ClassModuleContentItemDto> Items);

public record AssignmentSubmissionDto(
    int Id,
    int AssignmentId,
    int StudentUserId,
    string StudentName,
    SubmissionStatus Status,
    DateTime? SubmittedAt,
    bool IsLate,
    string? BodyText,
    string? FilePath,
    string? OriginalFileName,
    string? LinkUrl,
    int? Score,
    string? Feedback,
    int? GradedByUserId,
    string? GradedByName,
    DateTime? GradedAt,
    int? RubricContent,
    int? RubricOrganization,
    int? RubricLanguage);

public record MyAssignmentSubmissionDto(
    bool Exists,
    AssignmentSubmissionDto? Submission);

public record ClassAssignmentDto(
    int Id,
    int ClassId,
    int? ModuleId,
    string Title,
    string? Instructions,
    DateTime DueAtUtc,
    int MaxScore,
    bool AllowLate,
    SubmissionType SubmissionType,
    int CreatedByTeacherUserId,
    string CreatedByTeacherName,
    int? SubmittedCount = null,
    int? UngradedCount = null,
    int? StudentCount = null);

public record HomeworkInboxItemDto(
    int Id,
    int ClassId,
    string ClassTitle,
    string Title,
    DateTime DueAtUtc,
    int MaxScore,
    bool AllowLate,
    SubmissionType SubmissionType,
    SubmissionStatus? SubmissionStatus,
    int? Score);

public record HomeworkInboxDto(
    IReadOnlyList<HomeworkInboxItemDto> Open,
    IReadOnlyList<HomeworkInboxItemDto> Past);

public record AcademicTermDto(
    int Id,
    string Name,
    string Code,
    DateOnly StartDate,
    DateOnly EndDate,
    string Status);

public record ProgramDto(
    int Id,
    string Name,
    string Code,
    string? Description,
    bool IsActive,
    int CourseCount);

public record CourseDto(
    int Id,
    int ProgramId,
    string ProgramName,
    string ProgramCode,
    string Name,
    string LevelCode,
    int DefaultCapacity,
    int? DefaultSessionCount,
    int DefaultDurationMinutes,
    string? SyllabusSummary,
    bool IsActive);

public record PlacementTestSummaryDto(
    int Id,
    string Title,
    string LevelScale,
    bool IsPublished,
    int QuestionCount);

public record PlacementChoiceDto(
    int Id,
    string Text,
    int SortOrder);

public record PlacementQuestionDto(
    int Id,
    string Prompt,
    int SortOrder,
    List<PlacementChoiceDto> Choices);

public record PlacementTestDetailDto(
    int Id,
    string Title,
    string LevelScale,
    bool IsPublished,
    List<PlacementQuestionDto> Questions);

public record PlacementAttemptDto(
    int Id,
    int TestId,
    string TestTitle,
    DateTime StartedAt,
    DateTime? CompletedAt,
    int? RawScore,
    int? TotalQuestions,
    string? RecommendedLevel);

public record PlacementClassSuggestionDto(
    int ClassId,
    string Title,
    string Level,
    int Capacity,
    int EnrollmentCount,
    int SeatsRemaining,
    bool AlreadyEnrolled,
    bool TermClosed,
    string? TermName,
    string DeliveryMode = "Online",
    string Format = "Group", int? ProgramId = null, string? ProgramName = null);

public record PlacementAdmissionDto(
    int StudentUserId,
    string StudentName,
    string StudentEmail,
    PlacementAttemptDto? LatestAttempt,
    List<PlacementClassSuggestionDto> SuggestedClasses);

public record ClassAnnouncementDto(
    int Id,
    int ClassId,
    string ClassTitle,
    int AuthorUserId,
    string AuthorName,
    string Title,
    string Body,
    DateTime PublishedAt);

public record NotificationBroadcastDto(
    int Id,
    string Audience,
    int? TargetId,
    string? TargetName,
    string AuthorName,
    string Title,
    string Body,
    int RecipientCount,
    DateTime PublishedAt);

public record BroadcastAudienceCountDto(int RecipientCount);

public record InAppNotificationDto(
    int Id,
    string TemplateKey,
    string Title,
    string Body,
    string? PayloadJson,
    string RelatedEntityType,
    int RelatedEntityId,
    DateTime SentAt,
    DateTime? ReadAt,
    bool IsRead);

public record InAppNotificationSummaryDto(
    List<InAppNotificationDto> Items,
    int UnreadCount);

public record NotificationUnreadCountDto(int UnreadCount);

public record NotificationPreferenceDto(string Category, bool PushEnabled);

public record PushConfigDto(bool Enabled, string? PublicKey);

public record PushSubscriptionStateDto(bool Subscribed);

public record WaitlistEntryDto(
    int Id,
    int ClassId,
    string? ClassTitle,
    int StudentUserId,
    string? StudentName,
    string? StudentEmail,
    int Position,
    string Status,
    DateTime QueuedAt,
    DateTime? OfferedAt,
    DateTime? ExpiresAt);

public record ClassQuizSummaryDto(
    int Id,
    int ClassId,
    string Title,
    int MaxScore,
    bool IsPublished,
    int QuestionCount,
    int? AttemptCount = null,
    double? AveragePercent = null);

public record QuizChoiceDto(
    int Id,
    string Text,
    int SortOrder);

public record QuizQuestionDto(
    int Id,
    string Prompt,
    QuizQuestionType Type,
    int SortOrder,
    int? BankItemId,
    List<QuizChoiceDto> Choices);

public record ClassQuizDetailDto(
    int Id,
    int ClassId,
    string Title,
    int MaxScore,
    bool IsPublished,
    List<QuizQuestionDto> Questions);

public record QuizAttemptDto(
    int Id,
    int QuizId,
    string QuizTitle,
    DateTime StartedAt,
    DateTime? CompletedAt,
    int? Score,
    int? CorrectCount,
    int? TotalQuestions,
    int? MaxScore);

public record MyQuizAttemptDto(
    bool Exists,
    QuizAttemptDto? Attempt);

public record QuestionBankChoiceDto(
    int Id,
    string Text,
    int SortOrder,
    bool IsCorrect);

public record QuestionBankItemDto(
    int Id,
    string Prompt,
    QuizQuestionType Type,
    string LevelCode,
    int CreatedByUserId,
    List<QuestionBankChoiceDto> Choices,
    int UsageCount = 0);

public record GradebookWeightsDto(
    int AttendancePercent,
    int HomeworkPercent,
    int QuizzesPercent,
    string Source);

public record UpsertGradebookWeightsRequest(
    int? ClassId,
    int? CourseId,
    int AttendancePercent,
    int HomeworkPercent,
    int QuizzesPercent);

public record GradebookRowDto(
    int StudentUserId,
    string StudentName,
    string StudentEmail,
    int? AttendancePercent,
    int? HomeworkPercent,
    int? QuizPercent,
    int FinalPercent,
    int PresentOrExcusedCount,
    int OccurrenceCount,
    int GradedAssignmentCount,
    int AssignmentCount,
    int CompletedQuizCount,
    int QuizCount,
    string EnrollmentStatus);

public record ClassGradebookDto(
    int ClassId,
    string ClassTitle,
    GradebookWeightsDto Weights,
    List<GradebookRowDto> Rows);

public record StudentProgressDto(
    int ClassId,
    string ClassTitle,
    string Level,
    int? AttendancePercent,
    int PresentOrExcusedCount,
    int OccurrenceCount,
    int AssignmentsCompleted,
    int AssignmentCount,
    int? HomeworkPercent,
    int QuizzesCompleted,
    int QuizCount,
    int? QuizPercent,
    int FinalPercent,
    GradebookWeightsDto Weights);

public record FeePlanDto(
    int Id,
    int? CourseId,
    string? CourseName,
    int? ClassId,
    string? ClassTitle,
    int? TermId,
    string? TermName,
    string Title,
    decimal Amount,
    string Currency,
    string Scope,
    int? ProgramId = null,
    string? ProgramName = null,
    int? ArchivedCourseId = null);

public record ResolvedFeePlanDto(
    int ClassId,
    bool Exists,
    int? FeePlanId,
    decimal? Amount,
    string? Currency,
    string? Title,
    string Source);

public record UpsertFeePlanRequest(
    int? CourseId,
    int? ClassId,
    int? TermId,
    string Title,
    decimal Amount,
    string? Currency,
    int? ProgramId = null);

public record InvoiceLineItemDto(
    int Id,
    string Description,
    int Quantity,
    decimal UnitAmount,
    decimal LineTotal,
    int SortOrder,
    int? FeePlanId);

public record InvoiceDto(
    int Id,
    int StudentUserId,
    string StudentName,
    string StudentEmail,
    int? EnrollmentId,
    int? ClassId,
    string? ClassTitle,
    DateOnly IssueDate,
    DateOnly DueDate,
    string Status,
    decimal TotalAmount,
    decimal DiscountAmount,
    decimal NetAmount,
    decimal PaidAmount,
    decimal RemainingAmount,
    string Currency,
    List<InvoiceLineItemDto> LineItems,
    List<PaymentRecordDto> Payments,
    List<InvoiceDiscountChangeDto> DiscountChanges,
    List<CreditNoteDto> CreditNotes,
    List<InvoiceVoidChangeDto> VoidChanges,
    string? StudentPhone = null);

public record PaymentRecordDto(
    int Id,
    int InvoiceId,
    decimal Amount,
    DateTime PaidAt,
    string Method,
    string? ReferenceCode,
    int ReceivedByUserId,
    string ReceivedByName);

public record InvoiceDiscountChangeDto(
    int Id,
    decimal FromAmount,
    decimal ToAmount,
    string? Reason,
    DateTime ChangedAt,
    int? ChangedByUserId);

public record CreditNoteDto(
    int Id,
    decimal Amount,
    string Reason,
    DateTime IssuedAt,
    int? CreatedByUserId);

public record InvoiceVoidChangeDto(
    int Id,
    string FromStatus,
    string Reason,
    int? CreditNoteId,
    DateTime ChangedAt,
    int? ChangedByUserId);

public record IssueInvoiceRequest(int EnrollmentId, DateOnly? DueDate);

public record RecordPaymentRequest(
    decimal Amount,
    string Method,
    string? ReferenceCode,
    DateTime? PaidAt);

public record ApplyInvoiceDiscountRequest(decimal DiscountAmount, string? Reason);

public record VoidInvoiceRequest(string Reason);

public record TermRevenueReportDto(
    int TermId,
    string TermName,
    string TermCode,
    DateOnly FromDate,
    DateOnly ToDate,
    string Currency,
    decimal PaidTotal,
    int PaymentCount,
    decimal CreditNoteTotal,
    int CreditNoteCount,
    decimal NetTotal,
    List<TermRevenueMethodBreakdownDto> ByMethod,
    decimal InvoicedTotal = 0,
    int InvoiceCount = 0,
    decimal OutstandingTotal = 0,
    decimal OverdueTotal = 0,
    decimal DiscountTotal = 0,
    int DiscountCount = 0,
    List<TermRevenueCourseDto>? ByCourse = null,
    List<TermRevenueProgramDto>? ByProgram = null);

/// <summary>Term invoice totals grouped by current program ID; null is the unmapped legacy group.</summary>
public record TermRevenueProgramDto(int? ProgramId, string? ProgramName, decimal Invoiced,
    decimal Collected, decimal Outstanding, int InvoiceCount);

public record TermRevenueMethodBreakdownDto(string Method, decimal Amount, int Count);

/// <summary>Per course for the term's (non-void) invoices: invoiced, collected and still outstanding.</summary>
public record TermRevenueCourseDto(string CourseName, decimal Invoiced, decimal Collected, decimal Outstanding, int InvoiceCount);

public record OverdueSweepResultDto(int MarkedCount);

public record BillingPolicyDto(bool ActivateOnPay, bool OnlineGatewayEnabled);

/// <summary>P095 — institute policy flags. Values come from config (appsettings / env), not a runtime store.</summary>
public record InstituteFeatureItemDto(string Name, string ConfigKey, string Value);

public record InstituteFeaturesDto(
    string Source,
    bool ActivateOnPay,
    bool OnlineGatewayEnabled,
    bool EmailNotifications,
    bool RateLimitingEnabled,
    int CertificateMinAttendancePercent,
    int CertificateMinFinalPercent,
    List<InstituteFeatureItemDto> Items);

public record ReceiptPdfFileDto(byte[] Content, string FileName);

public record InvoicePdfFileDto(byte[] Content, string FileName);

public record CertificateDto(
    int Id,
    int EnrollmentId,
    string Type,
    DateTime IssuedAt,
    string SerialNumber,
    string PayloadHash,
    string PdfPath,
    int AttendancePercent,
    int RequiredAttendancePercent,
    int PresentOrExcusedCount,
    int OccurrenceCount,
    int? FinalPercent,
    int? RequiredFinalPercent,
    string StudentName,
    string ClassTitle,
    int IssuedByUserId);

public record CertificateEligibilityDto(
    int EnrollmentId,
    int StudentUserId,
    string StudentName,
    string StudentEmail,
    string EnrollmentStatus,
    int AttendancePercent,
    int PresentOrExcusedCount,
    int OccurrenceCount,
    int RequiredAttendancePercent,
    bool Eligible,
    int? CertificateId,
    string? SerialNumber);

public record CompletionEligibilityDto(
    int EnrollmentId,
    int StudentUserId,
    string StudentName,
    string StudentEmail,
    string EnrollmentStatus,
    int AttendancePercent,
    int PresentOrExcusedCount,
    int OccurrenceCount,
    int RequiredAttendancePercent,
    int FinalPercent,
    int RequiredFinalPercent,
    int? HomeworkPercent,
    int? QuizPercent,
    bool Eligible,
    bool EnrollmentCompleted,
    bool AttendanceMet,
    bool FinalGradeMet,
    int? CertificateId,
    string? SerialNumber);

public record CertificatePdfFileDto(byte[] Content, string FileName);

/// <summary>P088 — limited public verification payload (no enrollment ids / issuer ids).</summary>
public record CertificatePublicVerifyDto(
    bool Valid,
    string SerialNumber,
    string Type,
    string StudentName,
    string ClassTitle,
    DateTime IssuedAt,
    int AttendancePercent,
    int? FinalPercent,
    string PayloadFingerprint,
    bool? HashMatches);

public record StartOnlinePaymentRequest(decimal? Amount);

public record StartOnlinePaymentResultDto(
    string Authority,
    decimal Amount,
    string Currency,
    DateTime ExpiresAt,
    string SandboxPath);

public record VerifyOnlinePaymentRequest(string Authority, bool Success);

/// <summary>P096 — Director term snapshot: capacity, attendance, collections, simple churn.</summary>
public record DirectorDashboardCapacityDto(int ClassCount, int SeatCapacity, int ActiveSeats, int FillPercent);

public record DirectorDashboardAttendanceDto(
    int OccurrenceCount,
    int MarkedCount,
    int PresentOrExcusedCount,
    int Percent);

public record DirectorDashboardCollectionsDto(
    string Currency,
    decimal InvoicedNet,
    decimal PaidTotal,
    decimal Remaining,
    int OverdueCount,
    decimal OverdueRemaining);

public record DirectorDashboardChurnDto(int Active, int Dropped, int ChurnPercent);

public record DirectorDashboardClassRowDto(
    int ClassId,
    string Title,
    int Capacity,
    int ActiveSeats,
    int FillPercent,
    int AttendancePercent,
    decimal Remaining,
    int Dropped,
    bool AtRisk);

public record DirectorDashboardDto(
    int TermId,
    string TermName,
    string TermCode,
    DirectorDashboardCapacityDto Capacity,
    DirectorDashboardAttendanceDto Attendance,
    DirectorDashboardCollectionsDto Collections,
    DirectorDashboardChurnDto Churn,
    List<DirectorDashboardClassRowDto> Classes);
