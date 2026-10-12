using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Models;
using Ardalis.Specification;

namespace Ambrosia.Api.Tests.Harness;

/// <summary>
/// A repository over a list, for the one seam below HTTP that ADR-0004's
/// amendment allows: a handler with two or more branches. Specifications are
/// evaluated in memory by Ardalis's own evaluator, so the fake answers the same
/// query the handler asked rather than a re-implementation of it.
///
/// The unused half of the interface throws. A test that reaches it is a test
/// that has drifted from what the handler does, and should say so loudly.
/// </summary>
public class FakeRepository<T>(IEnumerable<T> items) : IRepositoryBase<T>
    where T : class
{
    public List<T> Items { get; } = [.. items];

    private static readonly InMemorySpecificationEvaluator Evaluator = InMemorySpecificationEvaluator.Default;

    public Task<T?> FirstOrDefaultAsync(ISpecification<T> specification, CancellationToken cancellationToken = default) =>
        Task.FromResult(Evaluator.Evaluate(Items, specification).FirstOrDefault());

    public Task<List<T>> ListAsync(ISpecification<T> specification, CancellationToken cancellationToken = default) =>
        Task.FromResult(Evaluator.Evaluate(Items, specification).ToList());

    public Task<T> AddAsync(T entity, CancellationToken cancellationToken = default)
    {
        Items.Add(entity);
        return Task.FromResult(entity);
    }

    public Task<int> UpdateAsync(T entity, CancellationToken cancellationToken = default) => Task.FromResult(1);

    public Task<int> DeleteAsync(T entity, CancellationToken cancellationToken = default)
    {
        Items.Remove(entity);
        return Task.FromResult(1);
    }

    public Task<List<T>> ListAsync(CancellationToken cancellationToken = default) => Task.FromResult(Items);

    public Task<IEnumerable<T>> AddRangeAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException(NotUsed);

    public Task<int> UpdateRangeAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException(NotUsed);

    public Task<int> DeleteRangeAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException(NotUsed);

    public Task<int> DeleteRangeAsync(ISpecification<T> specification, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException(NotUsed);

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        throw new NotSupportedException(NotUsed);

    public Task<T?> GetByIdAsync<TId>(TId id, CancellationToken cancellationToken = default)
        where TId : notnull => throw new NotSupportedException(NotUsed);

    public Task<TResult?> FirstOrDefaultAsync<TResult>(
        ISpecification<T, TResult> specification, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException(Projections);

    public Task<T?> SingleOrDefaultAsync(
        ISingleResultSpecification<T> specification, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException(NotUsed);

    public Task<TResult?> SingleOrDefaultAsync<TResult>(
        ISingleResultSpecification<T, TResult> specification, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException(Projections);

    public Task<List<TResult>> ListAsync<TResult>(
        ISpecification<T, TResult> specification, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException(Projections);

    public Task<int> CountAsync(ISpecification<T> specification, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException(NotUsed);

    public Task<int> CountAsync(CancellationToken cancellationToken = default) =>
        throw new NotSupportedException(NotUsed);

    public Task<bool> AnyAsync(ISpecification<T> specification, CancellationToken cancellationToken = default) =>
        Task.FromResult(Evaluator.Evaluate(Items, specification).Any());

    public Task<bool> AnyAsync(CancellationToken cancellationToken = default) =>
        throw new NotSupportedException(NotUsed);

    public IAsyncEnumerable<T> AsAsyncEnumerable(ISpecification<T> specification) =>
        throw new NotSupportedException(NotUsed);

    private const string NotUsed = "No handler uses this; the fake is not a second implementation of the repository.";

    private const string Projections = "Projection specifications are forbidden. ADR-0007.";
}

public sealed class FakeReviewRepository(IEnumerable<Review> reviews)
    : FakeRepository<Review>(reviews), IReviewRepository;

public sealed class FakeProjectRepository(IEnumerable<Project> projects)
    : FakeRepository<Project>(projects), IProjectRepository;

public sealed class FakeBacklogRepository(IEnumerable<BacklogEntry> entries)
    : FakeRepository<BacklogEntry>(entries), IBacklogRepository;
