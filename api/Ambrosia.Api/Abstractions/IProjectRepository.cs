using Ambrosia.Api.Models;
using Ardalis.Specification;

namespace Ambrosia.Api.Abstractions;

/// <summary>
/// Reads of Projects. Shared, because the Reviews slice needs a Project on day
/// one and reaching into another slice for it would be worse. ADR-0007.
/// </summary>
public interface IProjectRepository : IRepositoryBase<Project>;
