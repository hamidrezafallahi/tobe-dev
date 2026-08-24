using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Terms;

internal static class Map
{
    public static AcademicTermDto ToDto(AcademicTerm t) => new(
        t.Id, t.Name, t.Code, t.StartDate, t.EndDate, t.Status.ToString());
}

