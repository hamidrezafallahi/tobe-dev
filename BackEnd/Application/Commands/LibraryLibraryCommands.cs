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

public record UploadLibraryItemCommand(
    string Title,
    string? Description,
    MediaType MediaType,
    string FilePath,
    string MimeType,
    int UploadedByUserId) : IRequest<ServiceResult<LibraryItemDto>>;

public record DeleteLibraryItemCommand(int Id, int? CurrentUserId) : IRequest<ServiceResult<object>>;

