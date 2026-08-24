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

public record GetCertificatesQuery(int? ClassId, int? EnrollmentId)
    : IRequest<ServiceResult<List<CertificateDto>>>;

public record GetCertificateEligibilityQuery(int ClassId)
    : IRequest<ServiceResult<List<CertificateEligibilityDto>>>;

public record GetCompletionEligibilityQuery(int ClassId)
    : IRequest<ServiceResult<List<CompletionEligibilityDto>>>;

public record VerifyCertificateQuery(string SerialNumber, string? Hash = null)
    : IRequest<ServiceResult<CertificatePublicVerifyDto>>;

public record GetCertificatePdfQuery(int CertificateId)
    : IRequest<ServiceResult<CertificatePdfFileDto>>;

public record GetCertificatePdfBySerialQuery(string SerialNumber)
    : IRequest<ServiceResult<CertificatePdfFileDto>>;

