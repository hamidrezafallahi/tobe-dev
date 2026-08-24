using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Common.Settings;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Application.Features.Gradebook;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LanguageInstitute.Application.Features.Certificates;

public record IssueAttendanceCertificateCommand(int EnrollmentId, int CurrentUserId)
    : IRequest<ServiceResult<CertificateDto>>;

public record IssueCompletionCertificateCommand(int EnrollmentId, int CurrentUserId)
    : IRequest<ServiceResult<CertificateDto>>;

