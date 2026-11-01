using Common;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Vocabulary;

internal static class VocabularyMap
{
    public const string Duplicate = "این واژه قبلاً در فهرست هست.";
    public const string NotFound = "واژه پیدا نشد.";

    public static VocabularyWordDto ToDto(VocabularyWord w) => new(w.Id, w.Word, w.Meaning, w.Ipa, w.Example, w.Level);
}

public class CreateVocabularyWordCommandHandler(IUnitOfWork db)
    : IRequestHandler<CreateVocabularyWordCommand, ServiceResult<VocabularyWordDto>>
{
    public async Task<ServiceResult<VocabularyWordDto>> Handle(CreateVocabularyWordCommand request, CancellationToken cancellationToken)
    {
        VocabularyWord word;
        try
        {
            word = VocabularyWord.Create(request.Word, request.Meaning, request.Ipa, request.Example, request.Level, request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<VocabularyWordDto>.Failed(ex.Message);
        }

        if (await db.VocabularyWords.AnyAsync(w => w.NormalizedWord == word.NormalizedWord, cancellationToken))
            return ServiceResult<VocabularyWordDto>.Conflict(VocabularyMap.Duplicate);

        db.VocabularyWords.Add(word);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<VocabularyWordDto>.Ok(VocabularyMap.ToDto(word));
    }
}

public class UpdateVocabularyWordCommandHandler(IUnitOfWork db)
    : IRequestHandler<UpdateVocabularyWordCommand, ServiceResult<VocabularyWordDto>>
{
    public async Task<ServiceResult<VocabularyWordDto>> Handle(UpdateVocabularyWordCommand request, CancellationToken cancellationToken)
    {
        var word = await db.VocabularyWords.FirstOrDefaultAsync(w => w.Id == request.Id, cancellationToken);
        if (word is null)
            return ServiceResult<VocabularyWordDto>.NotFound(VocabularyMap.NotFound);

        try
        {
            word.Update(request.Word, request.Meaning, request.Ipa, request.Example, request.Level, request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<VocabularyWordDto>.Failed(ex.Message);
        }

        if (await db.VocabularyWords.AnyAsync(w => w.NormalizedWord == word.NormalizedWord && w.Id != word.Id, cancellationToken))
            return ServiceResult<VocabularyWordDto>.Conflict(VocabularyMap.Duplicate);

        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<VocabularyWordDto>.Ok(VocabularyMap.ToDto(word));
    }
}

public class DeleteVocabularyWordCommandHandler(IUnitOfWork db)
    : IRequestHandler<DeleteVocabularyWordCommand, ServiceResult<object>>
{
    public async Task<ServiceResult<object>> Handle(DeleteVocabularyWordCommand request, CancellationToken cancellationToken)
    {
        var word = await db.VocabularyWords.FirstOrDefaultAsync(w => w.Id == request.Id, cancellationToken);
        if (word is null)
            return ServiceResult<object>.NotFound(VocabularyMap.NotFound);

        word.Delete(request.CurrentUserId);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<object>.Ok(new { deleted = true });
    }
}
