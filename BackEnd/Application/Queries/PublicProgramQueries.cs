using Common;
using LanguageInstitute.Application.Dtos;
using MediatR;

namespace LanguageInstitute.Application.Features.PublicSite;

public record GetPublicProgramsQuery(string? Language, string? Level)
    : IRequest<ServiceResult<List<PublicProgramCardDto>>>;
public record GetPublicProgramQuery(int ProgramId)
    : IRequest<ServiceResult<PublicProgramDetailDto>>;
public record GetProgramPublicProfilesAdminQuery
    : IRequest<ServiceResult<List<ProgramPublicProfileAdminDto>>>;
public record UpsertProgramPublicProfileCommand(int ProgramId, string? Language, string? ShortDescription,
    string? Description, string? Highlights, string? Audience, string? ImageUrl, bool IsPublished,
    int SortOrder, int ActorUserId) : IRequest<ServiceResult<ProgramPublicProfileAdminDto>>;

public record GetPublicPlacementClassQuery(int ClassId) : IRequest<ServiceResult<PublicPlacementClassDto>>;
