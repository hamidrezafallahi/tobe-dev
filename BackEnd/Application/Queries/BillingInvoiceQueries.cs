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

public record GetBillingPolicyQuery : IRequest<ServiceResult<BillingPolicyDto>>;

public record GetMyInvoicesQuery(int CurrentUserId) : IRequest<ServiceResult<List<InvoiceDto>>>;

public record GetInvoicesQuery(
    int? ClassId,
    int? EnrollmentId,
    int? StudentUserId,
    string? Status = null,
    string? Q = null,
    bool Unpaid = false)
    : IRequest<ServiceResult<List<InvoiceDto>>>;

public record GetInvoiceByIdQuery(int Id) : IRequest<ServiceResult<InvoiceDto>>;

public record GetPaymentReceiptPdfQuery(int InvoiceId, int PaymentId, int? OwnerStudentUserId = null)
    : IRequest<ServiceResult<ReceiptPdfFileDto>>;

public record GetTermRevenueQuery(int TermId, DateOnly? From, DateOnly? To)
    : IRequest<ServiceResult<TermRevenueReportDto>>;

public record GetInvoicePdfQuery(int InvoiceId, int? OwnerStudentUserId = null) : IRequest<ServiceResult<InvoicePdfFileDto>>;

