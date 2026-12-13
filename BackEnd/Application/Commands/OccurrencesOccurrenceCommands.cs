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

public record GenerateClassOccurrencesCommand(
    int ClassId,
    int WeeksAhead,
    int? CurrentUserId,
    DateOnly? FromDateUtc = null) : IRequest<ServiceResult<GenerateOccurrencesResultDto>>;

public record GenerateMyOccurrencesCommand(int UserId, int WeeksAhead, int? CurrentUserId, DateOnly? FromDateUtc = null)
    : IRequest<ServiceResult<GenerateMyOccurrencesResultDto>>;

