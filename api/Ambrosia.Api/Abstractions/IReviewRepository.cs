using Ambrosia.Api.Models;
using Ardalis.Specification;

namespace Ambrosia.Api.Abstractions;

/// <summary>
/// Reads and writes of Reviews. Shared infrastructure rather than owned by the
/// Reviews slice, and deliberately no wider than Ardalis's base set: a method
/// named after a query is the failure mode specifications exist to prevent.
/// ADR-0007.
/// </summary>
public interface IReviewRepository : IRepositoryBase<Review>;
