using BookingHub.Domain.Primitives;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace BookingHub.Api.Extensions;

internal static class ErrorExtensions
{
    public static ActionResult ToActionResult(this Error error, ControllerBase controller)
    {
        return error.Type switch
        {
            ErrorType.Validation => ToValidationProblem(error, controller),
            ErrorType.NotFound => ToProblem(error, StatusCodes.Status404NotFound, controller),
            ErrorType.Conflict => ToProblem(error, StatusCodes.Status409Conflict, controller),
            _ => throw new ArgumentOutOfRangeException(
                nameof(error),
                error.Type,
                "Unknown domain error type.")
        };
    }

    private static ActionResult ToProblem(Error error, int statusCode, ControllerBase controller)
    {
        ObjectResult result = controller.Problem(
            title: error.Title,
            detail: error.Message,
            statusCode: statusCode);

        if (result.Value is ProblemDetails problemDetails &&
            !string.IsNullOrWhiteSpace(error.Code))
        {
            problemDetails.Extensions["errorCode"] = error.Code;
        }

        return result;
    }

    private static ActionResult ToValidationProblem(Error error, ControllerBase controller)
    {
        var modelState = new ModelStateDictionary();

        if (error.ValidationErrors is { Count: > 0 })
        {
            foreach ((string key, string[] messages) in error.ValidationErrors)
            {
                foreach (string message in messages)
                {
                    modelState.AddModelError(key, message);
                }
            }
        }
        else
        {
            string key = string.IsNullOrWhiteSpace(error.Code) ? string.Empty : error.Code;
            modelState.AddModelError(key, error.Message);
        }

        ActionResult result = controller.ValidationProblem(modelState);
        if (result is ObjectResult { Value: ProblemDetails problemDetails } &&
            !string.IsNullOrWhiteSpace(error.Code))
        {
            problemDetails.Extensions["errorCode"] = error.Code;
        }

        return result;
    }
}
