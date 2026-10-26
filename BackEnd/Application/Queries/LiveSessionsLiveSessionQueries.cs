using System.Collections.Concurrent;
using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.LiveSessions;

public record ListActiveLiveSessionsQuery : IRequest<ServiceResult<List<LiveSessionDto>>>;

/// <summary>Current public link of a session, for its teacher or a director.</summary>
public record GetPublicLinkQuery(int SessionId, int ActorUserId) : IRequest<ServiceResult<PublicLinkDto>>;
