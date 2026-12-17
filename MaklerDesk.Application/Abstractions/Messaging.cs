namespace MaklerDesk.Application;

// Different marker types and buses prevent queries being sent to the command pipeline.
public interface ICommand<TResult> { }
public interface IQuery<TResult> { }

public interface ICommandBus
{
    Task<TResult> SendAsync<TResult>(ICommand<TResult> command, CancellationToken cancellationToken = default);
}

public interface IQueryBus
{
    Task<TResult> AskAsync<TResult>(IQuery<TResult> query, CancellationToken cancellationToken = default);
}

// Keyed DI resolves the concrete request type. The typed base classes provide
// the bridge without reflection or dynamic invocation.
public interface ICommandHandler<TResult>
{
    Task<TResult> HandleAsync(ICommand<TResult> command, CancellationToken cancellationToken);
}
public interface IQueryHandler<TResult>
{
    Task<TResult> HandleAsync(IQuery<TResult> query, CancellationToken cancellationToken);
}
public abstract class CommandHandler<TCommand, TResult> : ICommandHandler<TResult>
    where TCommand : ICommand<TResult>
{
    public abstract Task<TResult> HandleAsync(TCommand command, CancellationToken cancellationToken);
    Task<TResult> ICommandHandler<TResult>.HandleAsync(ICommand<TResult> command, CancellationToken cancellationToken)
        => HandleAsync((TCommand)command, cancellationToken);
}
public abstract class QueryHandler<TQuery, TResult> : IQueryHandler<TResult>
    where TQuery : IQuery<TResult>
{
    public abstract Task<TResult> HandleAsync(TQuery query, CancellationToken cancellationToken);
    Task<TResult> IQueryHandler<TResult>.HandleAsync(IQuery<TResult> query, CancellationToken cancellationToken)
        => HandleAsync((TQuery)query, cancellationToken);
}
public readonly record struct Unit
{
    public static Unit Value => default;
}
