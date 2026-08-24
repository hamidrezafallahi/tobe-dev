using System.Linq.Expressions;

namespace LanguageInstitute.Domain.Interfaces;

public interface IRepository<TEntity> : IQueryable<TEntity> where TEntity : class
{
    IQueryable<TEntity> Query(Expression<Func<TEntity, bool>>? predicate = null);
    Task<TEntity?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task AddAsync(TEntity entity, CancellationToken cancellationToken = default);
    void Add(TEntity entity);
    void Update(TEntity entity);
    void Remove(TEntity entity);
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}