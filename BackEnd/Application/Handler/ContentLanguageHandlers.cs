using Common;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.ContentLanguages;

/// <summary>A language available for vocabulary and grammar.</summary>
public sealed record ContentLanguageDto(int Id, string Name);

public sealed record GetContentLanguagesQuery : IRequest<ServiceResult<List<ContentLanguageDto>>>;
public sealed record GetContentLanguageQuery(int Id) : IRequest<ServiceResult<ContentLanguageDto>>;
public sealed record AddContentLanguageCommand(string? Name) : IRequest<ServiceResult<ContentLanguageDto>>;

public sealed class GetContentLanguagesQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetContentLanguagesQuery, ServiceResult<List<ContentLanguageDto>>>
{
    public async Task<ServiceResult<List<ContentLanguageDto>>> Handle(GetContentLanguagesQuery request, CancellationToken ct)
        => ServiceResult<List<ContentLanguageDto>>.Ok(await db.ContentLanguages
            .AsNoTracking()
            .OrderBy(x => x.Name)
            .Select(x => new ContentLanguageDto(x.Id, x.Name))
            .ToListAsync(ct));
}

public sealed class GetContentLanguageQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetContentLanguageQuery, ServiceResult<ContentLanguageDto>>
{
    public async Task<ServiceResult<ContentLanguageDto>> Handle(GetContentLanguageQuery request, CancellationToken ct)
    {
        var language = await db.ContentLanguages.AsNoTracking()
            .Where(x => x.Id == request.Id)
            .Select(x => new ContentLanguageDto(x.Id, x.Name))
            .SingleOrDefaultAsync(ct);
        return language is null
            ? ServiceResult<ContentLanguageDto>.NotFound("Language not found.")
            : ServiceResult<ContentLanguageDto>.Ok(language);
    }
}

public sealed class AddContentLanguageCommandHandler(IUnitOfWork db)
    : IRequestHandler<AddContentLanguageCommand, ServiceResult<ContentLanguageDto>>
{
    public async Task<ServiceResult<ContentLanguageDto>> Handle(AddContentLanguageCommand request, CancellationToken ct)
    {
        ContentLanguage language;
        try
        {
            language = ContentLanguage.Create(request.Name);
        }
        catch (DomainException ex)
        {
            return ServiceResult<ContentLanguageDto>.Failed(ex.Message);
        }

        var existing = await db.ContentLanguages.AsNoTracking()
            .FirstOrDefaultAsync(x => x.NormalizedName == language.NormalizedName, ct);
        if (existing is not null)
            return ServiceResult<ContentLanguageDto>.Ok(new(existing.Id, existing.Name));

        db.ContentLanguages.Add(language);
        await db.SaveChangesAsync(ct);
        var result = ServiceResult<ContentLanguageDto>.Ok(new(language.Id, language.Name));
        result.StatusCode = 201;
        return result;
    }
}
