using BookingHub.Domain.Primitives;
using Shouldly;

namespace BookingHub.UnitTests.Domain;

public sealed class PrimitivesTests
{
    private sealed class AlphaEntity(Guid id) : Entity<Guid>(id);

    private sealed class BetaEntity(Guid id) : Entity<Guid>(id);

    private sealed record TestDomainEvent(Guid EventId, DateTimeOffset OccurredAtUtc) : IDomainEvent;

    private sealed class TestAggregate(Guid id) : AggregateRoot<Guid>(id)
    {
        public void Record(IDomainEvent domainEvent) => RaiseDomainEvent(domainEvent);
    }

    [Fact]
    public void Entity_Equals_ReturnsTrue_WhenSameTypeAndSameId()
    {
        Guid id = Guid.CreateVersion7();
        AlphaEntity first = new(id);
        AlphaEntity second = new(id);

        first.Equals(second).ShouldBeTrue();
        first.Equals((object)second).ShouldBeTrue();
        (first == second).ShouldBeTrue();
        (first != second).ShouldBeFalse();
        first.GetHashCode().ShouldBe(second.GetHashCode());
    }

    [Fact]
    public void Entity_Equals_ReturnsFalse_WhenIdsDiffer()
    {
        AlphaEntity first = new(Guid.CreateVersion7());
        AlphaEntity second = new(Guid.CreateVersion7());

        first.Equals(second).ShouldBeFalse();
        (first == second).ShouldBeFalse();
        (first != second).ShouldBeTrue();
    }

    [Fact]
    public void Entity_Equals_ReturnsFalse_WhenRuntimeTypesDifferWithSameId()
    {
        Guid id = Guid.CreateVersion7();
        AlphaEntity alpha = new(id);
        BetaEntity beta = new(id);

        alpha.Equals(beta).ShouldBeFalse();
        (alpha == beta).ShouldBeFalse();
        (alpha != beta).ShouldBeTrue();
    }

    [Fact]
    public void Entity_EqualityOperators_HandleNulls()
    {
        AlphaEntity entity = new(Guid.CreateVersion7());
        AlphaEntity? nullEntity = null;

        (nullEntity == null).ShouldBeTrue();
        (nullEntity != null).ShouldBeFalse();
        (entity == null).ShouldBeFalse();
        (null == entity).ShouldBeFalse();
        (entity != null).ShouldBeTrue();
        entity.Equals(null).ShouldBeFalse();
    }

    [Fact]
    public void AggregateRoot_CollectsAndClearsDomainEvents()
    {
        TestAggregate aggregate = new(Guid.CreateVersion7());
        TestDomainEvent first = new(Guid.CreateVersion7(), DateTimeOffset.UtcNow);
        TestDomainEvent second = new(Guid.CreateVersion7(), DateTimeOffset.UtcNow);

        aggregate.DomainEvents.ShouldBeEmpty();

        aggregate.Record(first);
        aggregate.Record(second);

        aggregate.DomainEvents.Count.ShouldBe(2);
        aggregate.DomainEvents.ShouldContain(first);
        aggregate.DomainEvents.ShouldContain(second);

        aggregate.ClearDomainEvents();

        aggregate.DomainEvents.ShouldBeEmpty();
    }

    [Fact]
    public void Error_Factories_PopulateExpectedProperties()
    {
        Error propValidation = Error.Validation("Test.Prop", "Name", "Name is invalid.");
        propValidation.Type.ShouldBe(ErrorType.Validation);
        propValidation.Code.ShouldBe("Test.Prop");
        propValidation.Title.ShouldBe("Validation failed");
        propValidation.Message.ShouldBe("Name is invalid.");
        propValidation.ValidationErrors.ShouldNotBeNull();
        propValidation.ValidationErrors["Name"].ShouldBe(["Name is invalid."]);

        Error codeValidation = Error.Validation("Test.Code", "Something failed.");
        codeValidation.Type.ShouldBe(ErrorType.Validation);
        codeValidation.Title.ShouldBe("Validation failed");
        codeValidation.ValidationErrors.ShouldNotBeNull();
        codeValidation.ValidationErrors["Test.Code"].ShouldBe(["Something failed."]);

        Error notFound = Error.NotFound("Test.Missing", "Not found", "Missing item.");
        notFound.Type.ShouldBe(ErrorType.NotFound);
        notFound.ValidationErrors.ShouldBeNull();

        Error conflict = Error.Conflict("Test.Conflict", "Conflict", "Already exists.");
        conflict.Type.ShouldBe(ErrorType.Conflict);
        conflict.ValidationErrors.ShouldBeNull();
    }

    [Fact]
    public void Result_TracksSuccessAndFailure()
    {
        Result ok = Result.Success();
        ok.IsSuccess.ShouldBeTrue();
        ok.IsFailure.ShouldBeFalse();
        ok.Error.ShouldBeNull();

        Error error = Error.Conflict("Test.Fail", "Conflict", "Cannot proceed.");
        Result fail = Result.Failure(error);
        fail.IsSuccess.ShouldBeFalse();
        fail.IsFailure.ShouldBeTrue();
        fail.Error.ShouldBe(error);

        Result<int> okValue = Result<int>.Success(42);
        okValue.IsSuccess.ShouldBeTrue();
        okValue.IsFailure.ShouldBeFalse();
        okValue.Value.ShouldBe(42);
        okValue.Error.ShouldBeNull();

        Result<int> failValue = Result<int>.Failure(error);
        failValue.IsSuccess.ShouldBeFalse();
        failValue.IsFailure.ShouldBeTrue();
        failValue.Value.ShouldBe(0);
        failValue.Error.ShouldBe(error);
    }
}
