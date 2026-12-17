using MaklerDesk.Application;
using MaklerDesk.Application.Commands;
using MaklerDesk.Application.Queries;
using MaklerDesk.Data;
using MaklerDesk.Infrastructure.Persistence;
using MaklerDesk.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MaklerDesk.Infrastructure;

internal sealed class CommandBus(IServiceScopeFactory scopeFactory) : ICommandBus
{
    public async Task<TResult> SendAsync<TResult>(ICommand<TResult> command, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        await using var scope = scopeFactory.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredKeyedService<ICommandHandler<TResult>>(command.GetType());
        return await handler.HandleAsync(command, ct);
    }
}
internal sealed class QueryBus(IServiceScopeFactory scopeFactory) : IQueryBus
{
    public async Task<TResult> AskAsync<TResult>(IQuery<TResult> query, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        await using var scope = scopeFactory.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredKeyedService<IQueryHandler<TResult>>(query.GetType());
        return await handler.HandleAsync(query, ct);
    }
}

public static class CqrsRegistration
{
    public static IServiceCollection AddMaklerDeskCqrs(this IServiceCollection services, string connection)
    {
        services.AddDbContextFactory<BrokerDbContext>(options => options.UseFirebird(connection));
        services.AddScoped<IBrokerReadStore, BrokerReadStore>();
        services.AddScoped<IBrokerWriteStore, BrokerWriteStore>();
        services.AddSingleton<ArchiveStore>();
        services.AddSingleton<IArchiveReadStore>(s => s.GetRequiredService<ArchiveStore>());
        services.AddSingleton<IArchiveWriteStore>(s => s.GetRequiredService<ArchiveStore>());
        services.AddScoped<BrokerDatabaseInitializer>();
        services.AddSingleton<ICommandBus, CommandBus>();
        services.AddSingleton<IQueryBus, QueryBus>();
        RegisterRecord<Customer>(services);
        RegisterRecord<Policy>(services);
        RegisterRecord<Claim>(services);
        RegisterRecord<BrokerTask>(services);
        Command<LinkDocument, Unit, LinkDocumentHandler>(services);
        Command<UnlinkDocument, Unit, UnlinkDocumentHandler>(services);
        Command<CreateDocument, ArchiveDocument, CreateDocumentHandler>(services);
        Command<AddDocumentVersion, ArchiveDocument, AddDocumentVersionHandler>(services);
        Command<ChangeDocumentStatus, ArchiveDocument, ChangeDocumentStatusHandler>(services);
        Query<ListDocumentLinks, List<DocumentLink>, ListDocumentLinksHandler>(services);
        Query<ListDocuments, List<ArchiveDocument>, ListDocumentsHandler>(services);
        Query<GetDocument, ArchiveDocument?, GetDocumentHandler>(services);
        Query<ReadDocumentVersion, ArchiveFile?, ReadDocumentVersionHandler>(services);
        Query<PageDocuments, PageResult<ArchiveDocument>, PageDocumentsHandler>(services);
        return services;
    }

    public static async Task InitializeMaklerDeskAsync(this IServiceProvider provider, bool initializeDatabase = true)
    {
        await provider.GetRequiredService<ArchiveStore>().InitializeAsync();
        if (!initializeDatabase) return;
        await using var scope = provider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<BrokerDatabaseInitializer>().InitializeAsync();
    }

    private static void RegisterRecord<T>(IServiceCollection services) where T : class, IBrokerRecord
    {
        Command<CreateRecord<T>, RecordSaved, CreateRecordHandler<T>>(services);
        Command<UpdateRecord<T>, RecordSaved, UpdateRecordHandler<T>>(services);
        Query<ListRecords<T>, List<T>, ListRecordsHandler<T>>(services);
        Query<GetRecord<T>, T?, GetRecordHandler<T>>(services);
        Query<PageRecords<T>, PageResult<T>, PageRecordsHandler<T>>(services);
    }
    private static void Command<TCommand, TResult, THandler>(IServiceCollection services)
        where TCommand : ICommand<TResult> where THandler : class, ICommandHandler<TResult>
        => services.AddKeyedScoped<ICommandHandler<TResult>, THandler>(typeof(TCommand));
    private static void Query<TQuery, TResult, THandler>(IServiceCollection services)
        where TQuery : IQuery<TResult> where THandler : class, IQueryHandler<TResult>
        => services.AddKeyedScoped<IQueryHandler<TResult>, THandler>(typeof(TQuery));
}
