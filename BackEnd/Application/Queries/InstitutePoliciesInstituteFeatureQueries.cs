using System.Globalization;
using Common;
using LanguageInstitute.Application.Common.Settings;
using LanguageInstitute.Application.Dtos;
using MediatR;
using Microsoft.Extensions.Options;

namespace LanguageInstitute.Application.Features.InstitutePolicies;

public record GetInstituteFeaturesQuery : IRequest<ServiceResult<InstituteFeaturesDto>>;

