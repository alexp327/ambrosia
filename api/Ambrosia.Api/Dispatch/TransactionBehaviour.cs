using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Data;

namespace Ambrosia.Api.Dispatch;

/// <summary>
/// Every command is one transaction. Repository writes still save as they go,
/// but inside it, so a command that writes twice commits both or neither: a
/// returned failure or a throw after the first write undoes it. Queries write
/// nothing and are left alone. ADR-0007.
/// </summary>
public sealed class TransactionBehaviour(AmbrosiaDbContext db) : IPipelineBehaviour
{
    public async Task<Result<TResponse>> HandleAsync<TResponse>(
        IRequest<TResponse> request,
        Func<Task<Result<TResponse>>> next,
        CancellationToken cancellationToken)
    {
        if (request is not ICommand<TResponse>)
        {
            return await next();
        }

        // Disposed uncommitted on a throw, which rolls it back.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var result = await next();

        if (result.IsSuccess)
        {
            await transaction.CommitAsync(cancellationToken);
        }
        else
        {
            await transaction.RollbackAsync(cancellationToken);
        }

        return result;
    }
}
