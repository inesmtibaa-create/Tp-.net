using System.Linq.Expressions;

namespace aspcoreFirstApp.Repositories;

// Accès aux données générique. Aucune règle métier ici.
public interface IGenericRepository<T> where T : class
{
    Task<List<T>> GetAllAsync();
    Task<T?> GetByIdAsync(object id);
    Task<List<T>> FindAsync(Expression<Func<T, bool>> predicate);
    Task AddAsync(T entity);
    void Update(T entity);
    void Remove(T entity);

    // Point d'entrée pour les requêtes LINQ composées dans les services (I.5)
    IQueryable<T> Query();

    // Q2 : le repository n'enregistre jamais tout seul.
    // Le service appelle SaveChangesAsync() une fois, à la fin de l'opération métier.
    Task<int> SaveChangesAsync();
}
