using System.Net;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using System.Net.Http.Json;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Integration.Tests.Infraestructura;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Desembolsos.Integration.Tests.Api;

[Collection(PostgresCollection.Nombre)]
public class FinDeBecaPersistenciaYConcurrenciaTests(PostgresFixture postgres)
{
    [Fact]
    public async Task EventosDeBecaApi_RevocacionAntesDeOtorgamiento_Devuelve409YAdmiteReintento()
    {
        await using var api = new ApiDePrueba(postgres);
        using var http = api.ConToken(ApiDePrueba.Token(UsuarioId.Nuevo(), ["Integracion"], null));
        await using var db = postgres.CrearContexto();
        var becaId = Guid.NewGuid();
        var becarioId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var instante = DateTimeOffset.UtcNow;
        const string origen = "Ascenso.GestionDeBecas";
        const string ruta = "/internos/eventos";
        var cierre = new { eventoId = Guid.NewGuid(), tipo = "BecaRevocada", origen, ocurridoEn = instante,
            contenido = new { becaId, becarioId, programaId, causa = "Otra", instante, versionDeEstado = 2, versionFinancieraAnterior = 1 } };
        Assert.Equal(HttpStatusCode.Conflict, (await http.PostAsJsonAsync(ruta, cierre)).StatusCode);
        Assert.False(await db.EventosProcesados.AnyAsync(x => x.EventoId == cierre.eventoId));
        var alta = new { eventoId = Guid.NewGuid(), tipo = "BecaOtorgada", origen, ocurridoEn = instante,
            contenido = new { becaId, becarioId, programaId, periodo = "2026-1", montoAprobadoDelPeriodo = 600,
                moneda = "USD", compromisoExigido = true, versionDeEstado = 1 } };
        Assert.Equal(HttpStatusCode.Accepted, (await http.PostAsJsonAsync(ruta, alta)).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await http.PostAsJsonAsync(ruta, cierre)).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await http.PostAsJsonAsync(ruta, cierre)).StatusCode);
        var renovacion = alta with { eventoId = Guid.NewGuid(), tipo = "BecaRenovada",
            contenido = alta.contenido with { versionDeEstado = 4 } };
        Assert.Equal(HttpStatusCode.Accepted, (await http.PostAsJsonAsync(ruta, renovacion)).StatusCode);
        Assert.Equal("Revocada", (await db.BecasParaPagos.SingleAsync(x => x.BecaId == becaId)).Estado);
        Assert.False(await db.Calendarios.AnyAsync(x => x.BecaId == becaId));
        var suspensionId = Guid.NewGuid();
        var suspension = new { eventoId = Guid.NewGuid(), tipo = "BecaSuspendida", origen, ocurridoEn = instante,
            contenido = new { becaId, becarioId, programaId, personaId = Guid.NewGuid(), suspensionId,
                tipo = "PorIncumplimientoORevision", motivo = "Motivo", accionEsperada = "Informe",
                fechaDeRevision = DateOnly.FromDateTime(instante.AddDays(2).Date), revisionIndefinida = false,
                versionDeEstado = 5, versionFinancieraAnterior = 2, instante } };
        Assert.Equal(HttpStatusCode.Accepted, (await http.PostAsJsonAsync(ruta, suspension)).StatusCode);
        Assert.False(await db.Set<Ascenso.Desembolsos.Domain.Revisiones.RevisionDeSuspension>()
            .AnyAsync(x => x.BecaId == becaId && x.Estado == Ascenso.Desembolsos.Domain.Revisiones.EstadoDeRevisionDeSuspension.Vigente));
    }
}
