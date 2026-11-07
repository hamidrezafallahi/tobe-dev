using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Application.Features.Notifications;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Announcements;

public record CreateClassAnnouncementCommand(int ClassId, string Body, int CurrentUserId, string? Title = null)
    : IRequest<ServiceResult<ClassAnnouncementDto>>;

