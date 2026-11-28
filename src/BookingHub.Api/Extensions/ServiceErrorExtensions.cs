using BookingHub.Application.Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace BookingHub.Api.Extensions;

internal static class ServiceErrorExtensions
{
    public static ActionResult ToActionResult(this ServiceError error, ControllerBase controller)
    {
        return error.Type switch
        {
            ServiceErrorType.Validation => ToValidationProblem(error, controller),
            ServiceErrorType.NotFound => controller.Problem(
                title: error.Title,
                detail: error.Detail,
                statusCode: StatusCodes.Status404NotFound),
            ServiceErrorType.Conflict => controller.Problem(
                title: error.Title,
                detail: error.Detail,
                statusCode: StatusCodes.Status409Conflict),
            _ => throw new ArgumentOutOfRangeException(
                nameof(error),
                error.Type,
                "Unknown service error type.")
        };
    }

    private static ActionResult ToValidationProblem(ServiceError error, ControllerBase controller)
    {
        var modelState = new ModelStateDictionary();
        foreach ((string key, string[] messages) in error.ValidationErrors
            ?? new Dictionary<string, string[]>())
        {
            foreach (string message in messages)
            {
                modelState.AddModelError(key, message);
            }
        }

        return controller.ValidationProblem(modelState);
    }
}
