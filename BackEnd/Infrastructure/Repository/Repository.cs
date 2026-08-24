using System.Linq.Expressions;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Interfaces;
using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Infrastructure.Repository;

public class Repository<TEntity>(AppDbContext context) : IRepository<TEntity> where TEntity : class
{
    protected readonly AppDbContext Context = context;
    protected readonly DbSet<TEntity> DbSet = context.Set<TEntity>();

    public IQueryable<TEntity> Query(Expression<Func<TEntity, bool>>? predicate = null)
    {
        IQueryable<TEntity> query = DbSet;
        if (typeof(BaseEntity).IsAssignableFrom(typeof(TEntity)))
            query = query.Where(entity => !EF.Property<bool>(entity, nameof(BaseEntity.IsDeleted)));
        return predicate is null ? query : query.Where(predicate);
    }

    public Task<TEntity?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
        Query(entity => EF.Property<int>(entity, nameof(BaseEntity.Id)) == id)
            .FirstOrDefaultAsync(cancellationToken);

    public Task AddAsync(TEntity entity, CancellationToken cancellationToken = default) =>
        DbSet.AddAsync(entity, cancellationToken).AsTask();

    public void Add(TEntity entity) => DbSet.Add(entity);

    public void Update(TEntity entity) => DbSet.Update(entity);

    public void Remove(TEntity entity) => DbSet.Remove(entity);

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        Context.SaveChangesAsync(cancellationToken);

    public Type ElementType => ((IQueryable<TEntity>)DbSet).ElementType;
    public System.Linq.Expressions.Expression Expression => ((IQueryable<TEntity>)DbSet).Expression;
    public IQueryProvider Provider => ((IQueryable<TEntity>)DbSet).Provider;
    public IEnumerator<TEntity> GetEnumerator() => DbSet.AsQueryable().GetEnumerator();
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
}