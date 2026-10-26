using Common;
using LanguageInstitute.Application.Dtos;
using MediatR;

namespace LanguageInstitute.Application.Features.Classroom;

public record GetSessionAgendaQuery(int SessionId, int CurrentUserId) : IRequest<ServiceResult<SessionAgendaDto>>;

public record GetSessionVocabularyQuery(int SessionId, int CurrentUserId) : IRequest<ServiceResult<List<SessionVocabularyDto>>>;

public record GetSessionLobbyQuery(int SessionId, int CurrentUserId) : IRequest<ServiceResult<SessionLobbyDto>>;

public record GetSessionSummaryQuery(int SessionId, int CurrentUserId) : IRequest<ServiceResult<SessionSummaryDto>>;

public record GetSessionFeedbackReportQuery(int SessionId, int CurrentUserId) : IRequest<ServiceResult<SessionFeedbackReportDto>>;

public record GetWordBankQuery(int CurrentUserId, bool DueOnly, int Take) : IRequest<ServiceResult<WordBankDto>>;

public record GetWordBankStatsQuery(int CurrentUserId) : IRequest<ServiceResult<WordBankStatsDto>>;

public record GlobalSearchQuery(int CurrentUserId, string Query) : IRequest<ServiceResult<SearchResultDto>>;

public record GetStaffDashboardQuery(int CurrentUserId) : IRequest<ServiceResult<StaffDashboardDto>>;

public record GetTeacherDashboardQuery(int CurrentUserId) : IRequest<ServiceResult<TeacherDashboardDto>>;

/// <summary>Public week view: occurrences of classes in open terms with seats left. FromDate is a Saturday (local week start).</summary>
public record GetPublicScheduleQuery(DateOnly? FromDate) : IRequest<ServiceResult<PublicScheduleDto>>;

/// <summary>Site library: every item with public/class-only state. CurrentUserId may be null (anonymous).</summary>
public record GetLibraryCatalogQuery(int? CurrentUserId) : IRequest<ServiceResult<List<LibraryCatalogItemDto>>>;

public record GetLibraryAdminQuery(int CurrentUserId) : IRequest<ServiceResult<List<LibraryAdminItemDto>>>;

/// <summary>Files of the class this live session belongs to, for anyone allowed in the room.</summary>
public record GetSessionFilesQuery(int SessionId, int CurrentUserId) : IRequest<ServiceResult<List<SessionFileDto>>>;
