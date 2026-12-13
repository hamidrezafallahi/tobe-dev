using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Occurrences;

public record GetClassOccurrencesQuery(int ClassId, DateTime? FromUtc, DateTime? ToUtc)
    : IRequest<ServiceResult<List<ClassSessionOccurrenceDto>>>;

public record GetMyOccurrencesQuery(int UserId, DateTime? FromUtc, DateTime? ToUtc)
    : IRequest<ServiceResult<List<ClassSessionOccurrenceDto>>>;


public record GetClassPlanningSummaryQuery(int ClassId, int ActorUserId)
    : IRequest<ServiceResult<ClassPlanningSummaryDto>>;
