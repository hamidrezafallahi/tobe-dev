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
            .OrderByDescending(i => i.CreatedAt)
            .ThenByDescending(i => i.Id)
            .ToListAsync(cancellationToken);

        var ids = items.Select(i => i.Id).ToList();
        var usage = await db.QuizQuestions.AsNoTracking()
            .Where(q => q.BankItemId != null && ids.Contains(q.BankItemId.Value))
            .GroupBy(q => q.BankItemId!.Value)
            .Select(g => new { Id = g.Key, Quizzes = g.Select(q => q.QuizId).Distinct().Count() })
            .ToDictionaryAsync(x => x.Id, x => x.Quizzes, cancellationToken);

        return ServiceResult<List<QuestionBankItemDto>>.Ok(items
            .Select(i => QuestionBankMap.ToDto(i) with { UsageCount = usage.GetValueOrDefault(i.Id) })
            .ToList());
    }
}


