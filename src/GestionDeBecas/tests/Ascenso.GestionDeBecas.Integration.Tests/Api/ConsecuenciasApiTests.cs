using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Domain.Seguimiento;
using Ascenso.GestionDeBecas.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using C = Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas.ConsecuenciaDePermanencia;
using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.CicloDeVida;
using Ascenso.GestionDeBecas.Integration.Tests.Infraestructura;
using Ascenso.GestionDeBecas.Domain.Comun;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
namespace Ascenso.GestionDeBecas.Integration.Tests.Api;

public partial class GestionDeBecasApiTests
{
    sealed class PermisosCaso(string caso) : IAccesoConsecuencias, IAutorizacionDeRevocacion, IConfiguracionDelPrograma
    {
        public Task<Result> VerificarVisibilidadAsync(Guid actor, Guid programa, Guid persona, CancellationToken ct) =>
            VerificarAsync(actor, programa, persona, ct);
        public Task<Result> VerificarAsync(Guid actor, Guid programa, Guid persona, CancellationToken ct) =>
            Task.FromResult(caso == "ajeno" ? (Result)Error.AccesoDenegado : Result.Exito());
        public Task<Result<bool>> Conflicto(Guid actor, Guid persona, CancellationToken ct) =>
            Task.FromResult(Result.Exito(caso == "conflicto"));
        public Task<Result<ConfiguracionAcademica>> Obtener(Guid programa, Guid universidad, CancellationToken ct) =>
            Task.FromResult(Result.Exito(new ConfiguracionAcademica(0, 20,
                [new("Nota", 1, true, Consecuencia: C.Suspension), new("Otra", 1, true, Consecuencia: C.Revocacion)],
                Guid.NewGuid(), ConsecuenciaPorReporteNoEntregado: C.LlamadoDeAtencion)));
    }

    static void PermitirCaso(IServiceCollection servicios, string caso)
    {
        var permisos = new PermisosCaso(caso);
        servicios.AddSingleton<IAccesoConsecuencias>(permisos);
        servicios.AddSingleton<IConflictoDeInteresPort>(permisos);
        servicios.AddSingleton<IAutorizacionDeRevocacion>(permisos);
        servicios.AddSingleton<IConfiguracionDelPrograma>(permisos);
    }

    [Fact]
    public async Task Hu55_solo_audita_denegaciones_de_decisiones_explicitas()
    {
        var sensibles = new List<bool>();
        await using var fabrica = await CrearHostAsync();
        await using var host = fabrica.WithWebHostBuilder(b => b.ConfigureServices(s =>
            s.AddHttpClient<IAccesoConsecuencias, Infrastructure.Autorizacion.ConflictosDeInteresHttp>(
                c => c.BaseAddress = new Uri("http://administracion/"))
                .ConfigurePrimaryHttpMessageHandler(() => new ReceptorDePrueba(async req =>
                {
                    var datos = await req.Content!.ReadFromJsonAsync<System.Text.Json.JsonElement>();
                    sensibles.Add(datos.GetProperty("sensible").GetBoolean());
                    return new() { Content = JsonContent.Create(new { permitido = false }) };
                }))));
        using var cliente = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var id = await ConsecuenciasTests.Preparar(scope.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>());
        cliente.DefaultRequestHeaders.Authorization = new("Bearer", EmitirJwt("Coordinador", sujeto: Guid.NewGuid(), otp: true));
        const string ruta = "/api/seguimiento/becas";
        Assert.Empty((await cliente.GetFromJsonAsync<object[]>(ruta + "/incumplimientos"))!);
        var r = await cliente.PostAsJsonAsync($"{ruta}/consecuencias/{id}/descartar", new { justificacion = "Revisado" });
        Assert.Equal(403, (int)r.StatusCode);
        Assert.Equal(new[] { false, true }, sensibles);
    }

    [Theory]
    [InlineData("sinJWT", 401, "Pendiente")]
    [InlineData("sin2FA", 403, "Pendiente")]
    [InlineData("ajeno", 403, "Pendiente")]
    [InlineData("conflicto", 403, "Pendiente")]
    [InlineData("vacia", 400, "Pendiente")]
    [InlineData("confirmar", 200, "Confirmada")]
    [InlineData("Suspendida", 409, "Pendiente")]
    [InlineData("Otorgada", 409, "Pendiente")]
    [InlineData("Renovada", 200, "Confirmada")]
    [InlineData("ajustar", 200, "Ajustada")]
    [InlineData("llamado", 200, "Ajustada")]
    [InlineData("descartar", 200, "Descartada")]
    [InlineData("Revocada", 200, "NoAplicable")]
    [InlineData("Concluida", 200, "NoAplicable")]
    [InlineData("simultanea", 200, "Confirmada")]
    [InlineData("rollback", 500, "Pendiente")]
    public async Task ConsecuenciasApi_AlRegistrarDecisionHu55_AplicaConsecuencia(string caso, int esperado, string estado)
    {
        await using var fabrica = await CrearHostAsync();
        await using var host = fabrica.WithWebHostBuilder(b => b.ConfigureServices(s => PermitirCaso(s, caso)));
        using var cliente = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
        var inicial = caso is "Concluida" or "Revocada" or "Renovada" or "Suspendida" or "Otorgada" ? caso : "Activa";
        var id = await ConsecuenciasTests.Preparar(db, inicial, caso == "ajustar" ? C.Revocacion : C.Suspension);
        var actor = Guid.NewGuid();
        if (caso != "sinJWT") cliente.DefaultRequestHeaders.Authorization = new("Bearer", EmitirJwt("Coordinador", sujeto: actor, otp: caso != "sin2FA"));
        if (caso == "rollback") await db.Database.ExecuteSqlRawAsync("ALTER TABLE bitacora ADD CHECK (tipo_de_evento <> 'ConsecuenciaConfirmada')");
        if (caso is "confirmar" or "conflicto" or "ajeno")
        {
            var bandeja = await cliente.GetFromJsonAsync<System.Text.Json.JsonElement[]>("/api/seguimiento/becas/incumplimientos");
            Assert.Equal(caso == "confirmar" ? 1 : 0, bandeja!.Length);
        }
        var ruta = caso switch { "llamado" or "ajustar" => "ajustar", "descartar" => "descartar", _ => "confirmar" };
        Task<HttpResponseMessage> Enviar() => cliente.PostAsJsonAsync($"/api/seguimiento/becas/consecuencias/{id}/{ruta}",
            new { justificacion = caso == "vacia" ? " " : "Caso revisado", nuevaConsecuencia = caso == "llamado" ? "LlamadoDeAtencion" : "Suspension" });
        var respuestas = caso == "simultanea" ? await Task.WhenAll(Enviar(), Enviar()) : new[] { await Enviar() };
        Assert.Equal(esperado, respuestas.Min(r => (int)r.StatusCode));
        if (caso == "simultanea") Assert.Equal(409, respuestas.Max(r => (int)r.StatusCode));
        var p = await db.Set<ConsecuenciaPropuesta>().SingleAsync();
        Assert.Equal(estado, p.Estado);
        var cambia = estado == "Confirmada" || caso == "ajustar";
        Assert.Equal(cambia ? "Suspendida" : inicial, (await db.Becas.SingleAsync()).Estado);
        Assert.Equal(cambia, await db.OutboxMensajes.AnyAsync(x => x.Tipo == "BecaSuspendida"));
        if (cambia)
        {
            var pagos = await scope.ServiceProvider.GetRequiredService<IBecasQueries>().ObtenerEstadoParaPagosAsync(new(id));
            Assert.Equal("Suspendida", pagos!.Estado);
            var evento = await db.OutboxMensajes.SingleAsync(x => x.Tipo == "BecaSuspendida");
            var contenido = System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(evento.Contenido);
            Assert.True(contenido.GetProperty("revisionIndefinida").GetBoolean());
            Assert.Equal("PorIncumplimientoORevision", contenido.GetProperty("tipo").GetString());
            Assert.Equal(2, contenido.GetProperty("versionFinancieraAnterior").GetInt64());
            var registro = await db.Bitacora.SingleAsync(x => x.TipoDeEvento == "Consecuencia" + estado);
            Assert.Equal(actor, registro.ActorId);
            Assert.Equal("Caso revisado", registro.Justificacion);
            var datos = System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(registro.Datos);
            Assert.Equal(p.Consecuencia.ToString(), datos.GetProperty("original").GetString());
            Assert.Equal("Suspension", datos.GetProperty("elegida").GetString());
        }
        if (caso == "llamado") Assert.True(await db.Bitacora.AnyAsync(x => x.TipoDeEvento == "LlamadoDeAtencionRegistrado" && x.ActorId == actor));
        if (estado == "Pendiente") Assert.Empty(await db.Bitacora.ToArrayAsync());
    }
}
