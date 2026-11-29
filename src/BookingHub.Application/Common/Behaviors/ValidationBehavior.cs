using BookingHub.Application.Common.Results;
using BookingHub.Domain.Primitives;
using FluentValidation;
using FluentValidation.Results;
using Mediator;
using Microsoft.Extensions.DependencyInjection;

namespace BookingHub.Application.Common.Behaviors;

/// <summary>
/// Runs the FluentValidation validator for a request before the handler. A failed
/// validation produces a failed <see cref="Result"/> and the handler is never invoked.
/// </summary>
public sealed class ValidationBehavior<TRequest, TResponse>(IServiceProvider serviceProvider)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IMessage
{
    public async ValueTask<TResponse> Handle(
        TRequest message,
        MessageHandlerDelegate<TRequest, TResponse> next,
        CancellationToken cancellationToken)
    {
        if (serviceProvider.GetService(typeof(IValidator<TRequest>)) is not IValidator<TRequest> validator)
        {
            return await next(message, cancellationToken);
        }

        ValidationResult validationResult = await validator.ValidateAsync(
            new ValidationContext<TRequest>(message),
            cancellationToken);

        if (validationResult.IsValid)
        {
            return await next(message, cancellationToken);
        }

        Dictionary<string, string[]> errors = validationResult.Errors
            .GroupBy(failure => string.IsNullOrWhiteSpace(failure.PropertyName)
                ? "Request"
                : failure.PropertyName)
            .ToDictionary(
                group => group.Key,
                group => group.Select(failure => failure.ErrorMessage).ToArray());

        Error error = new(
            "Validation.Failed",
            "Validation failed",
            "One or more validation errors occurred.",
            ErrorType.Validation,
            errors);

        return ResultFactory.Failure<TResponse>(error);
    }
}
