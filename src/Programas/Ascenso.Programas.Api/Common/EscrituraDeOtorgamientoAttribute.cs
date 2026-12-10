using Ascenso.Programas.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Ascenso.Programas.Api.Common;

[AttributeUsage(AttributeTargets.Method)]
public sealed class EscrituraDeOtorgamientoAttribute : ActionFilterAttribute
{
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        var configuracion = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>();
        if (DependencyInjection.EscrituraDeOtorgamientoPausada(configuracion))
            context.Result = new ObjectResult(new ProblemDetails
            {
                Status = StatusCodes.Status503ServiceUnavailable,
                Title = "Otorgamiento.EscrituraPausada",
                Detail = "Las escrituras de otorgamiento están pausadas."
            }) { StatusCode = StatusCodes.Status503ServiceUnavailable };
    }
}
