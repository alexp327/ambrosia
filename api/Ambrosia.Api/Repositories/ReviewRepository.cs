using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Data;
using Ambrosia.Api.Models;
using Ardalis.Specification.EntityFrameworkCore;

namespace Ambrosia.Api.Repositories;

/// <summary>
/// The EF Core side of the boundary. Ardalis's base saves inside each write,
/// and the command's transaction is what makes two of them one — ADR-0007.
/// </summary>
public sealed class ReviewRepository(AmbrosiaDbContext db)
    : RepositoryBase<Review>(db), IReviewRepository;
