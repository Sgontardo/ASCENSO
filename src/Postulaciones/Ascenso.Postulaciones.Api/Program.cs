using Ascenso.Postulaciones.Api.Http;
using Ascenso.Postulaciones.Api.Seguridad;
using Ascenso.Postulaciones.Application;
using Ascenso.Postulaciones.Application.Documentos;
using Ascenso.Postulaciones.Infrastructure;
using Ascenso.Postulaciones.Infrastructure.Adaptadores;
using Ascenso.Postulaciones.Infrastructure.Persistencia;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(
    builder.Configuration,
    usarAdaptadoresSimulados: builder.Environment.IsEnvironment("Testing") ||
        (builder.Environment.IsDevelopment() && builder.Configuration.GetValue("Postulaciones:UsarAdaptadoresSimulados", false)),
    permitirClaveDeCifradoEfimera: builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Testing"),
    usarAlmacenEnMemoria: builder.Environment.IsDevelopment() &&
        builder.Configuration.GetValue("Postulaciones:UsarAlmacenEnMemoria", false));

builder.Services.AddSeguridadKeycloak(builder.Configuration);
builder.Services.AddControllers(options =>
{
    // Los campos faltantes los señala FluentValidation para devolver el contrato de errores común (FA-1).
    options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        var ex = context.Features.Get<IExceptionHandlerFeature>()?.Error;
        if (ex is ExcepcionDeReglaDeNegocioEnPersistencia negocioEx)
        {
            var result = ResultadoHttp.MapearError(negocioEx.Error);
            await result.ExecuteResultAsync(new Microsoft.AspNetCore.Mvc.ActionContext
            {
                HttpContext = context
            });
            return;
        }

        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
    });
});

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();

    if (app.Configuration.GetValue<bool>("Postulaciones:AplicarMigracionesAlIniciar"))
    {
        await using var alcance = app.Services.CreateAsyncScope();
        await alcance.ServiceProvider.GetRequiredService<PostulacionesDbContext>().Database.MigrateAsync();
    }
}

app.UseAuthentication();
app.UseMiddleware<ContextoDeUsuarioMiddleware>();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/salud", () => Results.Ok(new { estado = "ok" })).AllowAnonymous();

if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Testing"))
{
    app.MapGet("/descargas-documentales/{token}", (string token, IAlmacenDeArchivos almacen, HttpContext contexto) =>
    {
        contexto.Response.Headers.CacheControl = "private, no-store";
        return almacen is AlmacenEnMemoria local && local.Descargar(token) is { } archivo
            ? Results.File(archivo.Contenido, archivo.Metadatos.TipoMime, archivo.Metadatos.NombreOriginal)
            : Results.NotFound();
    }).AllowAnonymous();
}

app.Run();

public partial class Program { }
