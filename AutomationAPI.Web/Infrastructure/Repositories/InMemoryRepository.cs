using System.Collections.Concurrent;
using System.Linq.Expressions;
using AutomationAPI.Shared.Application.Interfaces;

namespace AutomationAPI.Infrastructure.Repositories;

/// <summary>
/// In-memory implementation of the repository pattern
/// </summary>
/// <typeparam name="T">Entity type</typeparam>
public class InMemoryRepository<T> : IRepository<T> where T : class
{
    private readonly ConcurrentDictionary<object, T> _data = new();
    private readonly Func<T, object> _keySelector;

    public InMemoryRepository(Func<T, object> keySelector)
    {
        _keySelector = keySelector;
    }

    public Task<T?> GetByIdAsync(object id)
    {
        _data.TryGetValue(id, out var entity);
        return Task.FromResult(entity);
    }

    public Task<IEnumerable<T>> GetAllAsync()
    {
        return Task.FromResult(_data.Values.AsEnumerable());
    }

    public Task<IEnumerable<T>> FindAsync(Expression<Func<T, bool>> predicate)
    {
        var compiledPredicate = predicate.Compile();
        var results = _data.Values.Where(compiledPredicate);
        return Task.FromResult(results);
    }

    public Task<T> AddAsync(T entity)
    {
        var key = _keySelector(entity);
        _data[key] = entity;
        return Task.FromResult(entity);
    }

    public Task UpdateAsync(T entity)
    {
        var key = _keySelector(entity);
        _data[key] = entity;
        return Task.CompletedTask;
    }

    public Task DeleteAsync(object id)
    {
        _data.TryRemove(id, out _);
        return Task.CompletedTask;
    }

    public Task<bool> ExistsAsync(object id)
    {
        return Task.FromResult(_data.ContainsKey(id));
    }
}
