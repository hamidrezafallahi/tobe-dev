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

public record SubmitPlacementAttemptCommand(
    int TestId,
    int UserId,
    IReadOnlyList<SubmitPlacementAnswerDto> Answers)
    : IRequest<ServiceResult<PlacementAttemptDto>>;

