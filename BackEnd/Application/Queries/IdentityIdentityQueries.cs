using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace LanguageInstitute.Application.Features.Identity;

public record GetMeQuery(int UserId) : IRequest<ServiceResult<UserDto>>;

