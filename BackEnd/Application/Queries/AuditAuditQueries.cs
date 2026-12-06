using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Audit;

public record SearchAuditLogsQuery(
    string? Action,
    string? EntityType,
    int? EntityId,
    int? ActorUserId,
    string? Q,
    DateTime? FromUtc,
    DateTime? ToUtc,
    int Take = 100,
    int? Page = null)
    : IRequest<ServiceResult<AuditLogSearchResultDto>>;

