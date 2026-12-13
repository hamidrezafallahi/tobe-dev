using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Users;

public record GetUsersQuery(string? Role = null) : IRequest<ServiceResult<List<UserDto>>>;

public record GetUserByIdQuery(int Id) : IRequest<ServiceResult<UserDto>>;


// Sensitive login name is deliberately excluded from the general directory DTO.
public record GetUserLoginIdentityQuery(int Id, int? CurrentUserId) : IRequest<ServiceResult<UserLoginIdentityDto>>;
public record UserLoginIdentityDto(bool? IsForeignNational, string? Username);
