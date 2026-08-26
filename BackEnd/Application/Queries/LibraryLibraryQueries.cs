using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Authorization;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Library;

public record GetLibraryItemsQuery(int CurrentUserId, int? ClassId = null)
    : IRequest<ServiceResult<List<LibraryItemDto>>>;

public record GetLibraryItemForDownloadQuery(int Id, int? CurrentUserId)
    : IRequest<ServiceResult<LibraryItemDownloadDto>>;

