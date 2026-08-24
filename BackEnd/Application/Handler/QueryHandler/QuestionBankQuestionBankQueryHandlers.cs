using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.QuestionBank;

public class GetQuestionBankQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetQuestionBankQuery, ServiceResult<List<QuestionBankItemDto>>>
{
    public async Task<ServiceResult<List<QuestionBankItemDto>>> Handle(
        GetQuestionBankQuery request,
        CancellationToken cancellationToken)
    {
        string? level = null;
        if (!string.IsNullOrWhiteSpace(request.LevelCode))
        {
            try
            {
                level = CefrLevels.Normalize(request.LevelCode);
            }
            catch (DomainException ex)
            {
                return ServiceResult<List<QuestionBankItemDto>>.Failed(ex.Message);
            }
        }

        var query = db.QuestionBankItems.Include(i => i.Choices).AsQueryable();
        if (level is not null)
            query = query.Where(i => i.LevelCode == level);

        var items = await query
            .OrderBy(i => i.LevelCode)
            .ThenBy(i => i.Id)
            .ToListAsync(cancellationToken);

        return ServiceResult<List<QuestionBankItemDto>>.Ok(items.Select(QuestionBankMap.ToDto).ToList());
    }
}


