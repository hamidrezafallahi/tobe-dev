using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Placement;

public record GetPublishedPlacementTestsQuery : IRequest<ServiceResult<List<PlacementTestSummaryDto>>>;

public record GetPlacementTestQuery(int TestId) : IRequest<ServiceResult<PlacementTestDetailDto>>;

public record GetMyPlacementAttemptsQuery(int UserId)
    : IRequest<ServiceResult<List<PlacementAttemptDto>>>;

public record GetPlacementAdmissionQuery(int StudentUserId)
    : IRequest<ServiceResult<PlacementAdmissionDto>>;

