using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Common.Settings;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using LanguageInstitute.Application.Features.Waitlist;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LanguageInstitute.Application.Features.Classes;

public record GetClassesQuery : IRequest<ServiceResult<List<CourseClassDto>>>;

public record GetClassByIdQuery(int Id) : IRequest<ServiceResult<CourseClassDto>>;

public record GetClassEnrollmentsQuery(int ClassId, string? Status)
    : IRequest<ServiceResult<List<ClassEnrollmentDto>>>;

public record GetEnrollmentAuditQuery(int EnrollmentId)
    : IRequest<ServiceResult<List<EnrollmentStatusChangeDto>>>;

public record GetClassSchedulesQuery(int ClassId) : IRequest<ServiceResult<List<ClassScheduleDto>>>;

public record GetMyClassesQuery(int UserId) : IRequest<ServiceResult<List<MyClassDto>>>;

