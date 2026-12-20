using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;

namespace aspcoreFirstApp.Repositories;

// Q1 : TContext indique explicitement dans quelle base vit l'entité T.
// Un GenericRepository<T> qui demanderait un "DbContext" ne peut pas être résolu :
// seuls ApplicationDbContext et RentalDbContext sont enregistrés, pas la classe de base.
public class GenericRepository<TContext, T> : IGenericRepository<T>
    where TContext : DbContext
    where T : class
{
    protected readonly TContext Context;
    protected readonly DbSet<T> Set;

    public GenericRepository(TContext context)
    {
        Context = context;
        Set = context.Set<T>();
    }

    public Task<List<T>> GetAllAsync() => Set.AsNoTracking().ToListAsync();

    // FindAsync accepte int (Movie) comme Guid (Genre)
    public async Task<T?> GetByIdAsync(object id) => await Set.FindAsync(id);

    public Task<List<T>> FindAsync(Expression<Func<T, bool>> predicate) =>
        Set.AsNoTracking().Where(predicate).ToListAsync();

    public async Task AddAsync(T entity) => await Set.AddAsync(entity);

    public void Update(T entity) => Set.Update(entity);

    public void Remove(T entity) => Set.Remove(entity);

    public IQueryable<T> Query() => Set.AsQueryable();

    public Task<int> SaveChangesAsync() => Context.SaveChangesAsync();
}
