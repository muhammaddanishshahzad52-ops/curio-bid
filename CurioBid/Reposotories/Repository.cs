using System.Linq.Expressions;
using CurioBid.Data;
using Microsoft.EntityFrameworkCore;

namespace CurioBid.Repositories
{
    public class Repository<T> : IRepository<T> where T : class
    {
        private readonly ApplicationDbContext _db;
        private readonly DbSet<T> _set;

        public Repository(ApplicationDbContext db)
        {
            _db = db;
            _set = db.Set<T>();
        }

        public IQueryable<T> Query() => _set.AsQueryable();
        public IQueryable<T> QueryNoTracking() => _set.AsNoTracking();

        public async Task<T?> GetByIdAsync(object id) => await _set.FindAsync(id);

        public async Task<List<T>> ListAsync(Expression<Func<T, bool>>? filter = null)
            => filter == null
                ? await _set.AsNoTracking().ToListAsync()
                : await _set.AsNoTracking().Where(filter).ToListAsync();

        public Task<bool> AnyAsync(Expression<Func<T, bool>> filter) => _set.AnyAsync(filter);

        public Task<int> CountAsync(Expression<Func<T, bool>>? filter = null)
            => filter == null ? _set.CountAsync() : _set.CountAsync(filter);

        public void Add(T entity) => _set.Add(entity);
        public void Remove(T entity) => _set.Remove(entity);
        public void RemoveRange(IEnumerable<T> entities) => _set.RemoveRange(entities);

        public Task<int> SaveAsync() => _db.SaveChangesAsync();
    }
}