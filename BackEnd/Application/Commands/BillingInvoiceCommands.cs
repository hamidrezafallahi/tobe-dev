using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Common.Settings;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LanguageInstitute.Application.Features.Billing;

public record IssueInvoiceFromEnrollmentCommand(int EnrollmentId, DateOnly? DueDate, int CurrentUserId)
    : IRequest<ServiceResult<InvoiceDto>>;

public record RecordInvoicePaymentCommand(
    int InvoiceId,
    decimal Amount,
    string Method,
    string? ReferenceCode,
    DateTime? PaidAt,
    int CurrentUserId)
    : IRequest<ServiceResult<InvoiceDto>>;

public record StartOnlinePaymentCommand(int InvoiceId, decimal? Amount, int CurrentUserId)
    : IRequest<ServiceResult<StartOnlinePaymentResultDto>>;

public record VerifyOnlinePaymentCommand(string Authority, bool Success, int CurrentUserId)
    : IRequest<ServiceResult<InvoiceDto>>;

public record SweepOverdueInvoicesCommand : IRequest<ServiceResult<OverdueSweepResultDto>>;

public record ApplyInvoiceDiscountCommand(
    int InvoiceId,
    decimal DiscountAmount,
    string? Reason,
    int CurrentUserId)
    : IRequest<ServiceResult<InvoiceDto>>;

public record VoidInvoiceCommand(int InvoiceId, string Reason, int CurrentUserId)
    : IRequest<ServiceResult<InvoiceDto>>;

