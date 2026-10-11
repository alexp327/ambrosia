using Ambrosia.Api.Models;
using Ardalis.Specification;

namespace Ambrosia.Api.Abstractions;

/// <summary>
/// Reads and writes of Backlog Entries, no wider than Ardalis's base set for the
/// reason <see cref="IReviewRepository"/> gives. ADR-0007.
/// </summary>
public interface IBacklogRepository : IRepositoryBase<BacklogEntry>;
