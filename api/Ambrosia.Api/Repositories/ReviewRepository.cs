using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Data;
using Ambrosia.Api.Models;
using Ardalis.Specification.EntityFrameworkCore;

namespace Ambrosia.Api.Repositories;

/// <summary>
/// The EF Core side of the boundary. Ardalis's base saves inside each write, so
/// a command performs exactly one — ADR-0007 spells out why that is a rule and
/// not a detail.
/// </summary>
public sealed class ReviewRepository(AmbrosiaDbContext db)
    : RepositoryBase<Review>(db), IReviewRepository;
