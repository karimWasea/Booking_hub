using BookingHub.Application.MiniMediator;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace BookingHub.UnitTests.Application;

public sealed class MiniMediatorTests
{
    [Fact]
    public async Task AddMiniMediator_ScansAssembly_AndDispatchesRequestToMatchingHandler()
    {
        ServiceCollection services = new();
        services.AddMiniMediator(typeof(MiniMediatorTests).Assembly);

        await using ServiceProvider provider = services.BuildServiceProvider();
        using IServiceScope scope = provider.CreateScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        string pingResponse = await sender.Send(new PingMiniRequest("BookingHub"));
        int doubledResponse = await sender.Send(new DoubleNumberMiniRequest(21));

        pingResponse.ShouldBe("pong:BookingHub");
        doubledResponse.ShouldBe(42);
    }

    [Fact]
    public async Task Send_PropagatesCancellationTokenToHandler()
    {
        ServiceCollection services = new();
        services.AddMiniMediator(typeof(MiniMediatorTests).Assembly);

        await using ServiceProvider provider = services.BuildServiceProvider();
        using IServiceScope scope = provider.CreateScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        using CancellationTokenSource cts = new();
        CancellationToken observedToken = await sender.Send(new EchoTokenMiniRequest(), cts.Token);

        observedToken.ShouldBe(cts.Token);
    }

    [Fact]
    public async Task Send_ThrowsArgumentNullException_WhenRequestIsNull()
    {
        ServiceCollection services = new();
        services.AddMiniMediator(typeof(MiniMediatorTests).Assembly);

        await using ServiceProvider provider = services.BuildServiceProvider();
        using IServiceScope scope = provider.CreateScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        await Should.ThrowAsync<ArgumentNullException>(() =>
            sender.Send<string>(null!, CancellationToken.None));
    }

    [Fact]
    public void AddMiniMediator_ThrowsArgumentNullException_WhenServicesIsNull()
    {
        IServiceCollection services = null!;

        Should.Throw<ArgumentNullException>(() =>
            services.AddMiniMediator(typeof(MiniMediatorTests).Assembly));
    }

    [Fact]
    public async Task Send_ThrowsInvalidOperationException_WhenNoHandlerIsRegistered()
    {
        ServiceCollection services = new();
        services.AddMiniMediator(typeof(MiniMediatorTests).Assembly);

        await using ServiceProvider provider = services.BuildServiceProvider();
        using IServiceScope scope = provider.CreateScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        await Should.ThrowAsync<InvalidOperationException>(() =>
            sender.Send(new UnregisteredMiniRequest(), CancellationToken.None));
    }

    [Fact]
    public void AddMiniMediator_IgnoresAbstractHandlers()
    {
        ServiceCollection services = new();
        services.AddMiniMediator(typeof(MiniMediatorTests).Assembly);

        services.ShouldNotContain(descriptor =>
            descriptor.ImplementationType == typeof(AbstractMiniRequestHandler));
    }

    public sealed record PingMiniRequest(string Payload) : IRequest<string>;

    public sealed class PingMiniRequestHandler : IRequestHandler<PingMiniRequest, string>
    {
        public Task<string> Handle(PingMiniRequest request, CancellationToken cancellationToken) =>
            Task.FromResult($"pong:{request.Payload}");
    }

    public sealed record DoubleNumberMiniRequest(int Value) : IRequest<int>;

    public sealed class DoubleNumberMiniRequestHandler : IRequestHandler<DoubleNumberMiniRequest, int>
    {
        public Task<int> Handle(DoubleNumberMiniRequest request, CancellationToken cancellationToken) =>
            Task.FromResult(request.Value * 2);
    }

    public sealed record EchoTokenMiniRequest : IRequest<CancellationToken>;

    public sealed class EchoTokenMiniRequestHandler : IRequestHandler<EchoTokenMiniRequest, CancellationToken>
    {
        public Task<CancellationToken> Handle(EchoTokenMiniRequest request, CancellationToken cancellationToken) =>
            Task.FromResult(cancellationToken);
    }

    public sealed record UnregisteredMiniRequest : IRequest<string>;

    public abstract class AbstractMiniRequestHandler : IRequestHandler<UnregisteredMiniRequest, string>
    {
        public abstract Task<string> Handle(UnregisteredMiniRequest request, CancellationToken cancellationToken);
    }
}
