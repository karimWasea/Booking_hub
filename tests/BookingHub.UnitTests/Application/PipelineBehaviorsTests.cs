using BookingHub.Application.Abstractions.Persistence;
using BookingHub.Application.Common.Behaviors;
using BookingHub.Application.Common.Caching;
using BookingHub.Domain.Primitives;
using FluentValidation;
using Mediator;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace BookingHub.UnitTests.Application;

public sealed class PipelineBehaviorsTests
{
    // -------------------------------------------------------------------------
    // T35: ValidationBehavior
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ValidationBehavior_ValidRequest_InvokesHandlerAndReturnsResponse()
    {
        ServiceCollection services = new();
        services.AddSingleton<IValidator<SampleValidatedCommand>, SampleValidatedCommandValidator>();
        await using ServiceProvider provider = services.BuildServiceProvider();

        ValidationBehavior<SampleValidatedCommand, Result<string>> behavior = new(provider);
        bool handlerCalled = false;

        Result<string> response = await behavior.Handle(
            new SampleValidatedCommand("Valid Name", "guest@example.com"),
            (_, _) =>
            {
                handlerCalled = true;
                return ValueTask.FromResult(Result<string>.Success("ok"));
            },
            CancellationToken.None);

        handlerCalled.ShouldBeTrue();
        response.IsSuccess.ShouldBeTrue();
        response.Value.ShouldBe("ok");
    }

    [Fact]
    public async Task ValidationBehavior_InvalidRequest_ReturnsValidationError_AndNeverInvokesHandler()
    {
        ServiceCollection services = new();
        services.AddSingleton<IValidator<SampleValidatedCommand>, SampleValidatedCommandValidator>();
        await using ServiceProvider provider = services.BuildServiceProvider();

        ValidationBehavior<SampleValidatedCommand, Result<string>> behavior = new(provider);
        bool handlerCalled = false;

        Result<string> response = await behavior.Handle(
            new SampleValidatedCommand(string.Empty, "not-an-email"),
            (_, _) =>
            {
                handlerCalled = true;
                return ValueTask.FromResult(Result<string>.Success("should-not-run"));
            },
            CancellationToken.None);

        handlerCalled.ShouldBeFalse();
        response.IsFailure.ShouldBeTrue();
        response.Error.ShouldNotBeNull();
        response.Error.Type.ShouldBe(ErrorType.Validation);
        response.Error.Code.ShouldBe("Validation.Failed");
        response.Error.ValidationErrors.ShouldNotBeNull();
        response.Error.ValidationErrors.ShouldContainKey(nameof(SampleValidatedCommand.GuestName));
        response.Error.ValidationErrors.ShouldContainKey(nameof(SampleValidatedCommand.GuestEmail));
    }

    [Fact]
    public async Task ValidationBehavior_InvalidNonGenericResultRequest_ReturnsValidationFailure_AndNeverInvokesHandler()
    {
        ServiceCollection services = new();
        services.AddSingleton<IValidator<SampleVoidCommand>, SampleVoidCommandValidator>();
        await using ServiceProvider provider = services.BuildServiceProvider();

        ValidationBehavior<SampleVoidCommand, Result> behavior = new(provider);
        bool handlerCalled = false;

        Result response = await behavior.Handle(
            new SampleVoidCommand(Guid.Empty),
            (_, _) =>
            {
                handlerCalled = true;
                return ValueTask.FromResult(Result.Success());
            },
            CancellationToken.None);

        handlerCalled.ShouldBeFalse();
        response.IsFailure.ShouldBeTrue();
        response.Error!.Type.ShouldBe(ErrorType.Validation);
        response.Error.ValidationErrors!.ShouldContainKey(nameof(SampleVoidCommand.TargetId));
    }

    [Fact]
    public async Task ValidationBehavior_NoValidatorRegistered_PassesThroughToHandler()
    {
        await using ServiceProvider provider = new ServiceCollection().BuildServiceProvider();
        ValidationBehavior<SampleUnvalidatedQuery, Result<string>> behavior = new(provider);
        bool handlerCalled = false;

        Result<string> response = await behavior.Handle(
            new SampleUnvalidatedQuery("value"),
            (_, _) =>
            {
                handlerCalled = true;
                return ValueTask.FromResult(Result<string>.Success("passed-through"));
            },
            CancellationToken.None);

        handlerCalled.ShouldBeTrue();
        response.IsSuccess.ShouldBeTrue();
        response.Value.ShouldBe("passed-through");
    }

    // -------------------------------------------------------------------------
    // T36: LoggingBehavior
    // -------------------------------------------------------------------------

    [Fact]
    public async Task LoggingBehavior_LogsInformationOnSuccess_WithoutSlowWarningWhenFast()
    {
        RecordingLogger<LoggingBehavior<SampleValidatedCommand, Result<string>>> logger = new();
        ManualTimeProvider timeProvider = new();
        LoggingBehavior<SampleValidatedCommand, Result<string>> behavior = new(logger, timeProvider);

        Result<string> response = await behavior.Handle(
            new SampleValidatedCommand("Karim SecretName", "secret.guest@example.com"),
            (_, _) =>
            {
                timeProvider.Advance(TimeSpan.FromMilliseconds(120));
                return ValueTask.FromResult(Result<string>.Success("done"));
            },
            CancellationToken.None);

        response.IsSuccess.ShouldBeTrue();
        logger.Entries.Count.ShouldBe(1);
        logger.Entries[0].Level.ShouldBe(LogLevel.Information);
        logger.Entries[0].Message.ShouldContain(nameof(SampleValidatedCommand));
        logger.Entries[0].Message.ShouldContain("succeeded");
        AssertNoSensitivePayloadLogged(logger, "Karim SecretName", "secret.guest@example.com");
    }

    [Fact]
    public async Task LoggingBehavior_LogsWarningWithErrorCode_OnResultFailure()
    {
        RecordingLogger<LoggingBehavior<SampleValidatedCommand, Result<string>>> logger = new();
        ManualTimeProvider timeProvider = new();
        LoggingBehavior<SampleValidatedCommand, Result<string>> behavior = new(logger, timeProvider);

        Error error = Error.NotFound("Booking.NotFound", "Booking not found", "Missing booking.");

        Result<string> response = await behavior.Handle(
            new SampleValidatedCommand("Karim SecretName", "secret.guest@example.com"),
            (_, _) =>
            {
                timeProvider.Advance(TimeSpan.FromMilliseconds(45));
                return ValueTask.FromResult(Result<string>.Failure(error));
            },
            CancellationToken.None);

        response.IsFailure.ShouldBeTrue();
        logger.Entries.Count.ShouldBe(1);
        logger.Entries[0].Level.ShouldBe(LogLevel.Warning);
        logger.Entries[0].Message.ShouldContain(nameof(SampleValidatedCommand));
        logger.Entries[0].Message.ShouldContain("Booking.NotFound");
        AssertNoSensitivePayloadLogged(logger, "Karim SecretName", "secret.guest@example.com");
    }

    [Fact]
    public async Task LoggingBehavior_LogsSlowRequestWarning_WhenElapsedExceeds500Milliseconds()
    {
        RecordingLogger<LoggingBehavior<SampleValidatedCommand, Result<string>>> logger = new();
        ManualTimeProvider timeProvider = new();
        LoggingBehavior<SampleValidatedCommand, Result<string>> behavior = new(logger, timeProvider);

        Result<string> response = await behavior.Handle(
            new SampleValidatedCommand("Karim SecretName", "secret.guest@example.com"),
            (_, _) =>
            {
                timeProvider.Advance(TimeSpan.FromMilliseconds(650));
                return ValueTask.FromResult(Result<string>.Success("slow-ok"));
            },
            CancellationToken.None);

        response.IsSuccess.ShouldBeTrue();
        logger.Entries.Count.ShouldBe(2);
        logger.Entries[0].Level.ShouldBe(LogLevel.Information);
        logger.Entries[1].Level.ShouldBe(LogLevel.Warning);
        logger.Entries[1].Message.ShouldContain("Slow request");
        logger.Entries[1].Message.ShouldContain(nameof(SampleValidatedCommand));
        logger.Entries[1].Message.ShouldContain("500");
        AssertNoSensitivePayloadLogged(logger, "Karim SecretName", "secret.guest@example.com");
    }

    [Fact]
    public async Task LoggingBehavior_LogsErrorAndRethrows_WhenHandlerThrows()
    {
        RecordingLogger<LoggingBehavior<SampleValidatedCommand, Result<string>>> logger = new();
        ManualTimeProvider timeProvider = new();
        LoggingBehavior<SampleValidatedCommand, Result<string>> behavior = new(logger, timeProvider);
        InvalidOperationException boom = new("database unavailable");

        InvalidOperationException thrown = await Should.ThrowAsync<InvalidOperationException>(async () =>
            await behavior.Handle(
                new SampleValidatedCommand("Karim SecretName", "secret.guest@example.com"),
                (_, _) =>
                {
                    timeProvider.Advance(TimeSpan.FromMilliseconds(80));
                    throw boom;
                },
                CancellationToken.None));

        thrown.ShouldBeSameAs(boom);
        logger.Entries.Count.ShouldBe(1);
        logger.Entries[0].Level.ShouldBe(LogLevel.Error);
        logger.Entries[0].Exception.ShouldBeSameAs(boom);
        logger.Entries[0].Message.ShouldContain(nameof(SampleValidatedCommand));
        AssertNoSensitivePayloadLogged(logger, "Karim SecretName", "secret.guest@example.com");
    }

    // -------------------------------------------------------------------------
    // T37: TransactionBehavior
    // -------------------------------------------------------------------------

    [Fact]
    public async Task TransactionBehavior_CommandSucceeds_BeginsAndCommitsTransaction()
    {
        TrackingUnitOfWork unitOfWork = new();
        TransactionBehavior<SampleValidatedCommand, Result<string>> behavior = new(unitOfWork);

        Result<string> response = await behavior.Handle(
            new SampleValidatedCommand("Karim", "karim@example.com"),
            (_, _) => ValueTask.FromResult(Result<string>.Success("saved")),
            CancellationToken.None);

        response.IsSuccess.ShouldBeTrue();
        unitOfWork.BeginCount.ShouldBe(1);
        unitOfWork.CommitCount.ShouldBe(1);
        unitOfWork.RollbackCount.ShouldBe(0);
        unitOfWork.DisposeCount.ShouldBe(1);
    }

    [Fact]
    public async Task TransactionBehavior_CommandReturnsFailure_RollsBackAndDoesNotCommit()
    {
        TrackingUnitOfWork unitOfWork = new();
        TransactionBehavior<SampleVoidCommand, Result> behavior = new(unitOfWork);
        Error conflict = Error.Conflict("Hotel.HasBookings", "Hotel has bookings", "Cannot delete.");

        Result response = await behavior.Handle(
            new SampleVoidCommand(Guid.NewGuid()),
            (_, _) => ValueTask.FromResult(Result.Failure(conflict)),
            CancellationToken.None);

        response.IsFailure.ShouldBeTrue();
        unitOfWork.BeginCount.ShouldBe(1);
        unitOfWork.CommitCount.ShouldBe(0);
        unitOfWork.RollbackCount.ShouldBe(1);
        unitOfWork.DisposeCount.ShouldBe(1);
    }

    [Fact]
    public async Task TransactionBehavior_CommandThrowsException_RollsBackAndRethrows()
    {
        TrackingUnitOfWork unitOfWork = new();
        TransactionBehavior<SampleValidatedCommand, Result<string>> behavior = new(unitOfWork);
        InvalidOperationException failure = new("unexpected persistence error");

        InvalidOperationException thrown = await Should.ThrowAsync<InvalidOperationException>(async () =>
            await behavior.Handle(
                new SampleValidatedCommand("Karim", "karim@example.com"),
                (_, _) => throw failure,
                CancellationToken.None));

        thrown.ShouldBeSameAs(failure);
        unitOfWork.BeginCount.ShouldBe(1);
        unitOfWork.CommitCount.ShouldBe(0);
        unitOfWork.RollbackCount.ShouldBe(1);
        unitOfWork.DisposeCount.ShouldBe(1);
    }

    [Fact]
    public async Task TransactionBehavior_Query_NeverOpensTransaction()
    {
        TrackingUnitOfWork unitOfWork = new();
        TransactionBehavior<SampleUnvalidatedQuery, Result<string>> behavior = new(unitOfWork);

        Result<string> response = await behavior.Handle(
            new SampleUnvalidatedQuery("read"),
            (_, _) => ValueTask.FromResult(Result<string>.Success("query-result")),
            CancellationToken.None);

        response.IsSuccess.ShouldBeTrue();
        response.Value.ShouldBe("query-result");
        unitOfWork.BeginCount.ShouldBe(0);
        unitOfWork.CommitCount.ShouldBe(0);
        unitOfWork.RollbackCount.ShouldBe(0);
    }

    // -------------------------------------------------------------------------
    // T40: CachingBehavior
    // -------------------------------------------------------------------------

    [Fact]
    public async Task CachingBehavior_CacheableQuerySucceeds_CachesPayloadAndSkipsHandlerOnSecondCall()
    {
        await using ServiceProvider provider = CreateHybridCacheProvider();
        HybridCache cache = provider.GetRequiredService<HybridCache>();
        CachingBehavior<SampleCacheableQuery, Result<CachedDto>> behavior = new(cache);

        SampleCacheableQuery query = new($"hotel:{Guid.NewGuid():D}");
        int handlerInvocations = 0;

        MessageHandlerDelegate<SampleCacheableQuery, Result<CachedDto>> next = (_, _) =>
        {
            handlerInvocations++;
            return ValueTask.FromResult(Result<CachedDto>.Success(new CachedDto($"Hit #{handlerInvocations}")));
        };

        Result<CachedDto> first = await behavior.Handle(query, next, CancellationToken.None);
        Result<CachedDto> second = await behavior.Handle(query, next, CancellationToken.None);

        first.IsSuccess.ShouldBeTrue();
        second.IsSuccess.ShouldBeTrue();
        first.Value!.Name.ShouldBe("Hit #1");
        second.Value!.Name.ShouldBe("Hit #1");
        handlerInvocations.ShouldBe(1);
    }

    [Fact]
    public async Task CachingBehavior_CacheableQueryFails_NeverCachesFailureResult()
    {
        await using ServiceProvider provider = CreateHybridCacheProvider();
        HybridCache cache = provider.GetRequiredService<HybridCache>();
        CachingBehavior<SampleCacheableQuery, Result<CachedDto>> behavior = new(cache);

        SampleCacheableQuery query = new($"hotel:missing:{Guid.NewGuid():D}");
        int handlerInvocations = 0;

        MessageHandlerDelegate<SampleCacheableQuery, Result<CachedDto>> next = (_, _) =>
        {
            handlerInvocations++;
            if (handlerInvocations == 1)
            {
                return ValueTask.FromResult(Result<CachedDto>.Failure(
                    Error.NotFound("Hotel.NotFound", "Hotel not found", "Missing.")));
            }

            return ValueTask.FromResult(Result<CachedDto>.Success(new CachedDto("Now Exists")));
        };

        Result<CachedDto> first = await behavior.Handle(query, next, CancellationToken.None);
        Result<CachedDto> second = await behavior.Handle(query, next, CancellationToken.None);

        first.IsFailure.ShouldBeTrue();
        first.Error!.Code.ShouldBe("Hotel.NotFound");
        second.IsSuccess.ShouldBeTrue();
        second.Value!.Name.ShouldBe("Now Exists");
        handlerInvocations.ShouldBe(2);
    }

    [Fact]
    public async Task CachingBehavior_NonCacheableQuery_BypassesCacheAndCallsHandlerEveryTime()
    {
        await using ServiceProvider provider = CreateHybridCacheProvider();
        HybridCache cache = provider.GetRequiredService<HybridCache>();
        CachingBehavior<SampleUnvalidatedQuery, Result<string>> behavior = new(cache);

        SampleUnvalidatedQuery query = new("live-search");
        int handlerInvocations = 0;

        MessageHandlerDelegate<SampleUnvalidatedQuery, Result<string>> next = (_, _) =>
        {
            handlerInvocations++;
            return ValueTask.FromResult(Result<string>.Success($"call-{handlerInvocations}"));
        };

        Result<string> first = await behavior.Handle(query, next, CancellationToken.None);
        Result<string> second = await behavior.Handle(query, next, CancellationToken.None);

        first.Value.ShouldBe("call-1");
        second.Value.ShouldBe("call-2");
        handlerInvocations.ShouldBe(2);
    }

    // -------------------------------------------------------------------------
    // Helpers & test doubles
    // -------------------------------------------------------------------------

    private static ServiceProvider CreateHybridCacheProvider()
    {
        ServiceCollection services = new();
        services.AddHybridCache();
        return services.BuildServiceProvider();
    }

    private static void AssertNoSensitivePayloadLogged<T>(
        RecordingLogger<T> logger,
        params string[] forbiddenValues)
    {
        foreach (LogEntry entry in logger.Entries)
        {
            foreach (string forbidden in forbiddenValues)
            {
                entry.Message.ShouldNotContain(forbidden);
                entry.StructuredValues.ShouldNotContain(v =>
                    v != null && v.Contains(forbidden, StringComparison.OrdinalIgnoreCase));
            }
        }
    }

    public sealed record SampleValidatedCommand(string GuestName, string GuestEmail) : ICommand<Result<string>>;

    private sealed class SampleValidatedCommandValidator : AbstractValidator<SampleValidatedCommand>
    {
        public SampleValidatedCommandValidator()
        {
            RuleFor(x => x.GuestName).NotEmpty();
            RuleFor(x => x.GuestEmail).NotEmpty().EmailAddress();
        }
    }

    public sealed record SampleVoidCommand(Guid TargetId) : ICommand<Result>;

    private sealed class SampleVoidCommandValidator : AbstractValidator<SampleVoidCommand>
    {
        public SampleVoidCommandValidator()
        {
            RuleFor(x => x.TargetId).NotEmpty();
        }
    }

    public sealed record SampleUnvalidatedQuery(string Filter) : IQuery<Result<string>>;

    public sealed record CachedDto(string Name);

    public sealed record SampleCacheableQuery(string CacheKey) : IQuery<Result<CachedDto>>, ICacheableQuery
    {
        public TimeSpan? Expiration => TimeSpan.FromMinutes(5);
    }

    private sealed class ManualTimeProvider : TimeProvider
    {
        private long _ticks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => _ticks;

        public void Advance(TimeSpan delta) => _ticks += delta.Ticks;
    }

    private sealed record LogEntry(
        LogLevel Level,
        string Message,
        Exception? Exception,
        IReadOnlyList<string?> StructuredValues);

    private sealed class RecordingLogger<T> : ILogger<T>
    {
        public List<LogEntry> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            List<string?> values = [];
            if (state is IEnumerable<KeyValuePair<string, object?>> properties)
            {
                foreach (KeyValuePair<string, object?> pair in properties)
                {
                    values.Add(pair.Value?.ToString());
                }
            }

            Entries.Add(new LogEntry(logLevel, formatter(state, exception), exception, values));
        }
    }

    private sealed class TrackingUnitOfWork : IUnitOfWork
    {
        public int BeginCount { get; private set; }
        public int CommitCount { get; private set; }
        public int RollbackCount { get; private set; }
        public int DisposeCount { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(1);

        public Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default)
        {
            BeginCount++;
            return Task.FromResult<IUnitOfWorkTransaction>(new TrackingTransaction(this));
        }

        private sealed class TrackingTransaction(TrackingUnitOfWork owner) : IUnitOfWorkTransaction
        {
            public Task CommitAsync(CancellationToken cancellationToken = default)
            {
                owner.CommitCount++;
                return Task.CompletedTask;
            }

            public Task RollbackAsync(CancellationToken cancellationToken = default)
            {
                owner.RollbackCount++;
                return Task.CompletedTask;
            }

            public ValueTask DisposeAsync()
            {
                owner.DisposeCount++;
                return ValueTask.CompletedTask;
            }
        }
    }
}
