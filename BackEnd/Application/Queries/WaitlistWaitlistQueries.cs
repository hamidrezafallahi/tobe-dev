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

public record GetClassWaitlistQuery(int ClassId) : IRequest<ServiceResult<List<WaitlistEntryDto>>>;

public record GetMyWaitlistQuery(int UserId) : IRequest<ServiceResult<List<WaitlistEntryDto>>>;

