using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Data;
using Ambrosia.Api.Models;
using Ardalis.Specification.EntityFrameworkCore;

namespace Ambrosia.Api.Repositories;

public sealed class BacklogRepository(AmbrosiaDbContext db)
    : RepositoryBase<BacklogEntry>(db), IBacklogRepository;
