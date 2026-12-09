using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Vocabulary;

internal static class VocabularyMap
{
    public const string Duplicate = "This word is already in the list.";
    public const string NotFound = "Word not found.";
    public const string OnlyOwnDrafts = "Teachers can only edit their own draft words.";
    public const string NoAccess = "Only teachers and institute staff can access words.";

    public static VocabularyWordDto ToDto(VocabularyWord w, bool canEdit = false) =>
        new(w.Id, w.Word, w.Meaning, w.Ipa, w.Example, w.Level, w.PartOfSpeech, w.IsPublished, canEdit, w.LanguageId);
}

/// <summary>Who may manage words: staff (director, staff, developer) edit and publish all; teachers add drafts and edit their own.</summary>
internal sealed record VocabularyAccess(bool IsStaff, bool IsTeacher)
{
    public bool CanAuthor => IsStaff || IsTeacher;

    public bool CanEdit(int userId, bool isPublished, int? createdBy) =>
        IsStaff || (IsTeacher && !isPublished && createdBy == userId);

    public static async Task<VocabularyAccess> ResolveAsync(IUnitOfWork db, int userId, CancellationToken ct)
    {
        var role = await db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => u.Role.Name)
            .FirstOrDefaultAsync(ct);
        return new VocabularyAccess(
            RoleNames.HasStaffAccess(role),
            role is not null && role.Equals(RoleNames.Teacher, StringComparison.OrdinalIgnoreCase));
    }
}

public class CreateVocabularyWordCommandHandler(IUnitOfWork db)
    : IRequestHandler<CreateVocabularyWordCommand, ServiceResult<VocabularyWordDto>>
{
    public async Task<ServiceResult<VocabularyWordDto>> Handle(CreateVocabularyWordCommand request, CancellationToken cancellationToken)
    {
        var access = await VocabularyAccess.ResolveAsync(db, request.CurrentUserId, cancellationToken);
        if (!access.CanAuthor)
            return ServiceResult<VocabularyWordDto>.Forbidden(VocabularyMap.NoAccess);

        if (request.LanguageId is int languageId &&
            !await db.ContentLanguages.AnyAsync(l => l.Id == languageId, cancellationToken))
            return ServiceResult<VocabularyWordDto>.Failed("Language not found.");

        VocabularyWord word;
        try
        {
            word = VocabularyWord.Create(request.Word, request.Meaning, request.Ipa, request.Example, request.Level,
                request.CurrentUserId, request.PartOfSpeech, access.IsStaff && request.IsPublished != false,
                request.LanguageId ?? ContentLanguage.EnglishId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<VocabularyWordDto>.Failed(ex.Message);
        }

        if (await db.VocabularyWords.AnyAsync(w => w.LanguageId == word.LanguageId && w.NormalizedWord == word.NormalizedWord, cancellationToken))
            return ServiceResult<VocabularyWordDto>.Conflict(VocabularyMap.Duplicate);

        db.VocabularyWords.Add(word);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<VocabularyWordDto>.Ok(VocabularyMap.ToDto(word, canEdit: true));
    }
}

public class UpdateVocabularyWordCommandHandler(IUnitOfWork db)
    : IRequestHandler<UpdateVocabularyWordCommand, ServiceResult<VocabularyWordDto>>
{
    public async Task<ServiceResult<VocabularyWordDto>> Handle(UpdateVocabularyWordCommand request, CancellationToken cancellationToken)
    {
        var access = await VocabularyAccess.ResolveAsync(db, request.CurrentUserId, cancellationToken);
        if (!access.CanAuthor)
            return ServiceResult<VocabularyWordDto>.Forbidden(VocabularyMap.NoAccess);

        var word = await db.VocabularyWords.FirstOrDefaultAsync(w => w.Id == request.Id, cancellationToken);
        if (word is null)
            return ServiceResult<VocabularyWordDto>.NotFound(VocabularyMap.NotFound);
        if (!access.CanEdit(request.CurrentUserId, word.IsPublished, word.CreatedBy))
            return ServiceResult<VocabularyWordDto>.Forbidden(VocabularyMap.OnlyOwnDrafts);

        if (request.LanguageId is int languageId &&
            !await db.ContentLanguages.AnyAsync(l => l.Id == languageId, cancellationToken))
            return ServiceResult<VocabularyWordDto>.Failed("Language not found.");

        try
        {
            word.Update(request.Word, request.Meaning, request.Ipa, request.Example, request.Level,
                request.CurrentUserId, request.PartOfSpeech, request.LanguageId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<VocabularyWordDto>.Failed(ex.Message);
        }
        if (access.IsStaff && request.IsPublished is bool publish && publish != word.IsPublished)
            word.SetPublished(publish, request.CurrentUserId);

        if (await db.VocabularyWords.AnyAsync(w => w.LanguageId == word.LanguageId && w.NormalizedWord == word.NormalizedWord && w.Id != word.Id, cancellationToken))
            return ServiceResult<VocabularyWordDto>.Conflict(VocabularyMap.Duplicate);

        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<VocabularyWordDto>.Ok(VocabularyMap.ToDto(word, canEdit: true));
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
