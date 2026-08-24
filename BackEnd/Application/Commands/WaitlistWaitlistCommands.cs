using System.Text.Json;
using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using LanguageInstitute.Application.Features.Classes;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Waitlist;

public record JoinClassWaitlistCommand(int ClassId, int StudentUserId, int? CurrentUserId)
    : IRequest<ServiceResult<WaitlistEntryDto>>;

public record AcceptWaitlistOfferCommand(int WaitlistEntryId, int UserId)
    : IRequest<ServiceResult<ClassEnrollmentDto>>;

public record CancelWaitlistEntryCommand(int WaitlistEntryId, int? CurrentUserId, bool IsStaff)
    : IRequest<ServiceResult<WaitlistEntryDto>>;

