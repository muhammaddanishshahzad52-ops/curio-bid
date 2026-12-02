using System.Linq.Expressions;

namespace CurioBid.Repositories
{
    public interface IRepository<T> where T : class
    {
        IQueryable<T> Query();             // tracked: use when you will modify the results
        IQueryable<T> QueryNoTracking();   // read-only: faster for lists

        Task<T?> GetByIdAsync(object id);
        Task<List<T>> ListAsync(Expression<Func<T, bool>>? filter = null);
        Task<bool> AnyAsync(Expression<Func<T, bool>> filter);
        Task<int> CountAsync(Expression<Func<T, bool>>? filter = null);

        void Add(T entity);
        void Remove(T entity);
        void RemoveRange(IEnumerable<T> entities);

        Task<int> SaveAsync();
    }
}