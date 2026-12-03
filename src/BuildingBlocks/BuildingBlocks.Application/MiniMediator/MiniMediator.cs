using System.Collections.Concurrent;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;

namespace BookingHub.BuildingBlocks.Application.MiniMediator;

/// <summary>
/// T31 learning exercise: the smallest useful mediator. Production code uses the
/// source-generated Mediator library; this implementation exists to show what the
/// library does (reflection + DI) and is covered by unit tests.
/// </summary>
public interface IRequest<out TResponse>;

public interface IRequestHandler<in TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    Task<TResponse> Handle(TRequest request, CancellationToken cancellationToken);
}

public interface ISender
{
    Task<TResponse> Send<TResponse>(
        IRequest<TResponse> request,
        CancellationToken cancellationToken = default);
}

public sealed class MiniMediator(IServiceProvider serviceProvider) : ISender
{
    private static readonly ConcurrentDictionary<(Type Request, Type Response), Type> HandlerTypes = new();

    public async Task<TResponse> Send<TResponse>(
        IRequest<TResponse> request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        Type handlerType = HandlerTypes.GetOrAdd(
            (request.GetType(), typeof(TResponse)),
            static key => typeof(IRequestHandler<,>).MakeGenericType(key.Request, key.Response));

        object handler = serviceProvider.GetRequiredService(handlerType);
        MethodInfo handleMethod = handlerType.GetMethod(nameof(IRequestHandler<IRequest<TResponse>, TResponse>.Handle))!;

        object? result = handleMethod.Invoke(handler, [request, cancellationToken]);
        return await (Task<TResponse>)result!;
    }
}

public static class MiniMediatorServiceCollectionExtensions
{
    /// <summary>
    /// Scans the supplied assemblies for closed <see cref="IRequestHandler{TRequest,TResponse}"/>
    /// implementations and registers each one against its interface.
    /// </summary>
    public static IServiceCollection AddMiniMediator(
        this IServiceCollection services,
        params Assembly[] assemblies)
    {
        ArgumentNullException.ThrowIfNull(services);

        foreach (Type implementationType in assemblies
                     .SelectMany(assembly => assembly.GetTypes())
                     .Where(type => type is { IsClass: true, IsAbstract: false }))
        {
            foreach (Type handlerInterface in implementationType.GetInterfaces().Where(IsRequestHandler))
            {
                services.AddTransient(handlerInterface, implementationType);
            }
        }

        services.AddScoped<ISender, MiniMediator>();
        return services;
    }

    private static bool IsRequestHandler(Type type) =>
        type.IsGenericType &&
        type.GetGenericTypeDefinition() == typeof(IRequestHandler<,>);
}
