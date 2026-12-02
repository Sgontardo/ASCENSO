using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Ascenso.Postulaciones.Api.Http;

[AttributeUsage(AttributeTargets.Method)]
public sealed class LeerMultipartEnAccionAttribute : Attribute, IResourceFilter
{
    public void OnResourceExecuting(ResourceExecutingContext contexto)
    {
        // Evita que MVC consuma el cuerpo antes de que la acción configure los límites de carga.
        contexto.ValueProviderFactories.RemoveType<FormValueProviderFactory>();
        contexto.ValueProviderFactories.RemoveType<FormFileValueProviderFactory>();
        contexto.ValueProviderFactories.RemoveType<JQueryFormValueProviderFactory>();
    }

    public void OnResourceExecuted(ResourceExecutedContext contexto) { }
}
