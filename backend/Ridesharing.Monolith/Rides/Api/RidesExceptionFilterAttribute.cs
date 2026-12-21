using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Ridesharing.Monolith.Rides.Domain;

namespace Ridesharing.Monolith.Rides.Api;

// Maps business rule violations to ProblemDetails with a stable "code" (e.g. NOT_ENOUGH_SEATS) for the mobile app.
public sealed partial class RidesExceptionFilterAttribute : ExceptionFilterAttribute
{
    public override void OnException(ExceptionContext context)
    {
        if (context.Exception is not RidesDomainException exception)
        {
            return;
        }

        var statusCode = ToStatusCode(exception.Code);
        var problemDetailsFactory = context.HttpContext.RequestServices.GetRequiredService<ProblemDetailsFactory>();

        var problemDetails = problemDetailsFactory.CreateProblemDetails(
            context.HttpContext,
            statusCode,
            detail: exception.Message);

        problemDetails.Extensions["code"] = ToCode(exception.Code);

        context.Result = new ObjectResult(problemDetails) { StatusCode = statusCode };
        context.ExceptionHandled = true;
    }

    public static int ToStatusCode(RidesErrorCode code)
    {
        return code switch
        {
            RidesErrorCode.InvalidDeparture or
            RidesErrorCode.InvalidSeats or
            RidesErrorCode.InvalidPrice or
            RidesErrorCode.InvalidLocation => StatusCodes.Status400BadRequest,

            RidesErrorCode.Forbidden => StatusCodes.Status403Forbidden,

            RidesErrorCode.RideNotFound or
            RidesErrorCode.BookingNotFound => StatusCodes.Status404NotFound,

            _ => StatusCodes.Status409Conflict
        };
    }

    // RideNotFound -> RIDE_NOT_FOUND
    public static string ToCode(RidesErrorCode code)
    {
        return WordBoundary().Replace(code.ToString(), "_$1").ToUpperInvariant();
    }

    [GeneratedRegex("(?<=[a-z])([A-Z])")]
    private static partial Regex WordBoundary();
}
