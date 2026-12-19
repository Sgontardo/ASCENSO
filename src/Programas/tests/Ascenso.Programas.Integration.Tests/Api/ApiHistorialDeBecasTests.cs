using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Infrastructure.Persistence.Entities;
using Ascenso.Programas.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Programas.Integration.Tests.Api;

/// <summary>HU-39 tareas 4.1 y 5.1: historial de becas de extremo a extremo (CA-39.1 a CA-39.5).</summary>
[Collection(ColeccionPostgreSql.Nombre)]
public class ApiHistorialDeBecasTests : IClassFixture<ApiDePrueba>
{
    private readonly ApiDePrueba _api;

    public ApiHistorialDeBecasTests(ApiDePrueba api) => _api = api;

    private static async Task<JsonElement> Json(HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>();

    private static string IdentificacionNueva() => "V-" + Random.Shared.Next(10_000_000, 99_999_999);

    private async Task EventoAsync(string tipo, object contenido, Guid? eventoId = null)
        => (await _api.Cliente("Integracion", con2FA: false).PostAsJsonAsync("/internos/eventos", new
        {
            eventoId = eventoId ?? Guid.NewGuid(), tipo, origen = "Ascenso.Otra", ocurridoEn = DateTimeOffset.UtcNow, correlacion = "hu39", contenido
        })).EnsureSuccessStatusCode();

    private sealed record BecaDePrueba(Guid BecaId, Guid ProgramaId, Guid Coordinador, Guid Postulante);

    /// <summary>Oferta emitida y aceptada (programa de cobertura total): la beca entra al historial como Otorgada.</summary>
    private async Task<BecaDePrueba> BecaAsync(string identificacion, Guid? postulante = null)
    {
        var universidad = await _api.RegistrarUniversidadAsync();
        var programa = await _api.RegistrarProgramaVigenteAsync(5_000m, 2, null, false, universidad);
        var carrera = universidad.Carreras["Ingeniería Informática"];
        var detalle = await _api.Cliente("Direccion").GetFromJsonAsync<JsonElement>($"/api/programas/universidades/{universidad.Id}");
        var periodo = detalle.GetProperty("costos").EnumerateArray().Single(c => c.GetProperty("carreraId").GetGuid() == carrera)
            .GetProperty("periodoAcademicoId").GetGuid();
        var postulacion = Guid.NewGuid();
        var usuario = postulante ?? Guid.NewGuid();
        await EventoAsync("RankingEmitido", new
        {
            cicloId = Guid.NewGuid(), programaId = programa.Id,
            seleccionadas = new[]
            {
                new { postulacionId = postulacion, postulanteId = usuario, nombreDelPostulante = "Ana Pérez", identificacion,
                    universidadId = universidad.Id, carreraId = carrera, periodoAcademicoId = periodo }
            }
        });
        var emision = await Json(await _api.Cliente("Coordinador", usuarioId: programa.CoordinadorId)
            .PostAsJsonAsync($"/api/programas/{programa.Id}/ofertas", new { postulacionIds = new[] { postulacion } }));
        var oferta = emision.GetProperty("emitidas")[0].GetProperty("ofertaId").GetGuid();
        var beca = (await Json(await _api.Cliente("Postulante", con2FA: false, usuarioId: usuario)
            .PostAsync($"/api/programas/ofertas/{oferta}/aceptacion", null))).GetProperty("becaId").GetGuid();
        return new BecaDePrueba(beca, programa.Id, programa.CoordinadorId, usuario);
    }

    private async Task<JsonElement> HistorialAsync(string consulta, HttpClient? cliente = null)
    {
        var r = await (cliente ?? _api.Cliente("Direccion")).GetAsync($"/api/programas/historial?{consulta}");
        r.StatusCode.Should().Be(HttpStatusCode.OK);
        return await Json(r);
    }

    [Fact]
    public async Task CA391_CA393_PorPersona_RetiradaYBecaActiva_ConBecaVigenteCompleta()
    {
        var identificacion = IdentificacionNueva();
        var postulacionRetirada = Guid.NewGuid();
        await EventoAsync("PostulacionRecibida", new
        {
            postulacionId = postulacionRetirada, postulanteId = Guid.NewGuid(), identificacion, programaId = Guid.NewGuid(), cicloId = Guid.NewGuid(),
            periodoAcademicoId = Guid.NewGuid(), fecha = "2025-09-01T12:00:00Z"
        });
        await EventoAsync("PostulacionRetirada", new { postulacionId = postulacionRetirada, motivo = "Cambio de carrera" });
        var b = await BecaAsync(identificacion);
        await EventoAsync("BecaActivada", new { becaId = b.BecaId });

        var h = await HistorialAsync($"identificacion={identificacion}");

        var elementos = h.GetProperty("elementos").EnumerateArray().ToList();
        elementos.Select(e => (e.GetProperty("tipo").GetString(), e.GetProperty("estado").GetString())).Should()
            .Equal(("Postulacion", "Retirada"), ("Postulacion", "Otorgada"), ("Beca", "Activa"));
        elementos[0].GetProperty("motivo").GetString().Should().Be("Cambio de carrera");
        h.GetProperty("becaVigente").GetProperty("tieneBecaVigente").GetBoolean().Should().BeTrue();

        await EventoAsync("BecaSuspendida", new { becaId = b.BecaId, motivo = "Promedio bajo" });                // CA-39.3
        var suspendida = await HistorialAsync($"identificacion={identificacion}");
        suspendida.GetProperty("becaVigente").GetProperty("deCoberturaCompleta").GetBoolean().Should().BeTrue();
        suspendida.GetProperty("elementos").EnumerateArray().Last().GetProperty("motivo").GetString().Should().Be("Promedio bajo");
    }

    [Fact]
    public async Task UnRetiroAparecePorPersonaYProgramaAunqueLaRecepcionLlegueDespues()
    {
        var postulacionId = Guid.NewGuid();
        var postulanteId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var cicloId = Guid.NewGuid();
        var periodoAcademicoId = Guid.NewGuid();
        var identificacion = IdentificacionNueva();
        await EventoAsync("PostulacionRetirada", new { postulacionId, postulanteId, programaId, cicloId,
            periodoAcademicoId, identificacion, motivo = "Cambio de carrera",
            recibidaEn = "2025-09-01T12:00:00Z", fecha = "2025-09-02T12:00:00Z" });
        await Task.WhenAll(
            EventoAsync("PostulacionRecibida", new { postulacionId, fecha = "2025-09-01T12:00:00Z" }),
            EventoAsync("PostulacionEnVerificacion", new { postulacionId, fecha = "2025-09-02T11:00:00Z" }));

        foreach (var filtro in new[] { $"identificacion={identificacion}", $"programaId={programaId}&periodoAcademicoId={periodoAcademicoId}" })
        {
            var historial = await HistorialAsync(filtro);
            var fila = historial.GetProperty("elementos").EnumerateArray().Single();
            fila.GetProperty("estado").GetString().Should().Be("Retirada");
            fila.GetProperty("motivo").GetString().Should().Be("Cambio de carrera");
            fila.GetProperty("cicloId").GetGuid().Should().Be(cicloId);
            fila.GetProperty("fecha").GetDateTimeOffset().Should().Be(DateTimeOffset.Parse("2025-09-01T12:00:00Z"));
        }
    }

    [Fact]
    public async Task CA392_PorProgramaYPeriodo_Doce()
    {
        var programa = Guid.NewGuid();
        var periodo = Guid.NewGuid();
        using (var scope = _api.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BecasDbContext>();
            for (var i = 0; i < 12; i++)
                db.HistorialBecas.Add(new HistorialBecaFila
                {
                    BecaId = Guid.NewGuid(), PostulanteId = Guid.NewGuid(), Identificacion = IdentificacionNueva(), ProgramaId = programa,
                    PeriodoAcademicoId = periodo, Cobertura = "Total", EsCompleta = true, Estado = "Activa", MontoPorPeriodo = 1_200m,
                    OtorgadaEn = DateTimeOffset.UtcNow.AddDays(-i), ActualizadaEn = DateTimeOffset.UtcNow
                });
            await db.SaveChangesAsync();
        }

        var h = await HistorialAsync($"programaId={programa}&periodoAcademicoId={periodo}");

        h.GetProperty("elementos").GetArrayLength().Should().Be(12);
        h.GetProperty("becaVigente").ValueKind.Should().Be(JsonValueKind.Null);
        (await HistorialAsync($"periodoAcademicoId={periodo}")).GetProperty("elementos").GetArrayLength().Should().Be(12);
    }

    [Fact]
    public async Task CA394_CoordinadorDeOtroPrograma_NoVeMontos()
    {
        var identificacion = IdentificacionNueva();
        var b = await BecaAsync(identificacion);
        var otroCoordinador = (await _api.RegistrarProgramaVigenteAsync()).CoordinadorId;

        var limitado = await HistorialAsync($"identificacion={identificacion}", _api.Cliente("Coordinador", usuarioId: otroCoordinador));
        var beca = limitado.GetProperty("elementos").EnumerateArray().Single(e => e.GetProperty("tipo").GetString() == "Beca");
        beca.GetProperty("detalleLimitado").GetBoolean().Should().BeTrue();
        beca.GetProperty("montoPorPeriodo").ValueKind.Should().Be(JsonValueKind.Null);
        beca.GetProperty("cumplimiento").ValueKind.Should().Be(JsonValueKind.Null);
        beca.GetProperty("cobertura").GetString().Should().Be("Total");

        var propio = await HistorialAsync($"identificacion={identificacion}", _api.Cliente("Coordinador", usuarioId: b.Coordinador));
        propio.GetProperty("elementos").EnumerateArray().Single(e => e.GetProperty("tipo").GetString() == "Beca")
            .GetProperty("montoPorPeriodo").GetDecimal().Should().Be(1_200m);

        var reasignacion = await _api.Cliente("Direccion").PutAsJsonAsync($"/api/programas/{b.ProgramaId}/coordinador",
            new { NuevoCoordinadorId = otroCoordinador, Justificacion = "Traspaso del programa" });
        reasignacion.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var anterior = await HistorialAsync($"identificacion={identificacion}", _api.Cliente("Coordinador", usuarioId: b.Coordinador));
        anterior.GetProperty("elementos").EnumerateArray().Single(e => e.GetProperty("tipo").GetString() == "Beca")
            .GetProperty("montoPorPeriodo").ValueKind.Should().Be(JsonValueKind.Null);
        var nuevo = await HistorialAsync($"identificacion={identificacion}", _api.Cliente("Coordinador", usuarioId: otroCoordinador));
        nuevo.GetProperty("elementos").EnumerateArray().Single(e => e.GetProperty("tipo").GetString() == "Beca")
            .GetProperty("montoPorPeriodo").GetDecimal().Should().Be(1_200m);
    }

    [Fact]
    public async Task CA395_AccesoDenegado_YSinCriterio400_YSinResultadosVacio()
    {
        (await _api.Cliente("MiembroDelComite").GetAsync("/api/programas/historial?identificacion=V-1")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await _api.Cliente("Coordinador", con2FA: false).GetAsync("/api/programas/historial?identificacion=V-1")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await _api.Cliente("Direccion").GetAsync("/api/programas/historial")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await HistorialAsync($"identificacion={IdentificacionNueva()}")).GetProperty("elementos").GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task TotalDesembolsado_DescuentaDevueltos_YCumplimientoPorPeriodo()
    {
        var identificacion = IdentificacionNueva();
        var b = await BecaAsync(identificacion);
        var periodo = Guid.NewGuid();
        var devuelto = Guid.NewGuid();
        await EventoAsync("DesembolsoPagado", new { becaId = b.BecaId, desembolsoId = Guid.NewGuid(), monto = 600m });
        await EventoAsync("DesembolsoPagado", new { becaId = b.BecaId, desembolsoId = devuelto, monto = 600m });
        await EventoAsync("DesembolsoDevuelto", new { desembolsoId = devuelto, monto = 600m });
        await EventoAsync("ReporteAcademicoRecibido", new { becaId = b.BecaId, periodoAcademicoId = periodo });

        var beca = (await HistorialAsync($"identificacion={identificacion}")).GetProperty("elementos").EnumerateArray()
            .Single(e => e.GetProperty("tipo").GetString() == "Beca");

        beca.GetProperty("totalDesembolsado").GetDecimal().Should().Be(600m);
        beca.GetProperty("cumplimiento")[0].GetProperty("resultado").GetString().Should().Be("Recibido");
    }

    [Fact]
    public async Task HastaRecibirElPago_UnaDevolucionPendienteNoDescuentaOtrosDesembolsos()
    {
        var identificacion = IdentificacionNueva();
        var b = await BecaAsync(identificacion);
        var desembolso = Guid.NewGuid();
        await EventoAsync("DesembolsoPagado", new { becaId = b.BecaId, desembolsoId = Guid.NewGuid(), monto = 300m });
        await EventoAsync("DesembolsoDevuelto", new { desembolsoId = desembolso, montoDevuelto = 150m });
        (await TotalDesembolsadoAsync(identificacion)).Should().Be(300m);

        await EventoAsync("DesembolsoPagado", new { becaId = b.BecaId, desembolsoId = desembolso, monto = 600m });
        (await TotalDesembolsadoAsync(identificacion)).Should().Be(750m);
    }

    [Fact]
    public async Task DevolucionesParcialesConcurrentesYCopiaDelMismoEvento_DescuentanCadaImporteUnaVez()
    {
        var identificacion = IdentificacionNueva();
        var b = await BecaAsync(identificacion);
        var desembolso = Guid.NewGuid();
        var evento = Guid.NewGuid();
        var primeraDevolucion = new { desembolsoId = desembolso, montoDevuelto = 150m };

        await Task.WhenAll(
            EventoAsync("DesembolsoPagado", new { becaId = b.BecaId, desembolsoId = desembolso, monto = 600m }),
            EventoAsync("DesembolsoDevuelto", primeraDevolucion, evento),
            EventoAsync("DesembolsoDevuelto", primeraDevolucion, evento),
            EventoAsync("DesembolsoDevuelto", new { desembolsoId = desembolso, montoDevuelto = 50m }));

        (await TotalDesembolsadoAsync(identificacion)).Should().Be(400m);
        await EventoAsync("DesembolsoDevuelto", new { desembolsoId = desembolso, montoDevuelto = 500m });
        (await TotalDesembolsadoAsync(identificacion)).Should().Be(0m);
    }

    private async Task<decimal> TotalDesembolsadoAsync(string identificacion)
        => (await HistorialAsync($"identificacion={identificacion}")).GetProperty("elementos").EnumerateArray()
            .Single(e => e.GetProperty("tipo").GetString() == "Beca").GetProperty("totalDesembolsado").GetDecimal();

    [Fact]
    public async Task BecaRevocada_ActualizaReplicaEHistorial_YElNoDobleBeneficioUsaElHistorial()
    {
        var identificacion = IdentificacionNueva();
        var postulante = Guid.NewGuid();
        var b = await BecaAsync(identificacion, postulante);
        await EventoAsync("BecaRevocada", new { becaId = b.BecaId, motivo = "Incumplimiento" });
        await EventoAsync("BecaReactivada", new { becaId = b.BecaId });

        using (var scope = _api.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BecasDbContext>();
            (await db.EstadosDeBeca.AsNoTracking().SingleAsync(e => e.BecaId == b.BecaId)).Estado.Should().Be("Revocada");
            (await db.HistorialBecas.AsNoTracking().SingleAsync(h => h.BecaId == b.BecaId)).Estado.Should().Be("Revocada");

            // Una beca vigente de cobertura completa en el historial (de otro programa) impide otra oferta completa al mismo postulante.
            db.HistorialBecas.Add(new HistorialBecaFila
            {
                BecaId = Guid.NewGuid(), PostulanteId = postulante, Identificacion = identificacion, ProgramaId = Guid.NewGuid(),
                PeriodoAcademicoId = Guid.NewGuid(), Cobertura = "Total", EsCompleta = true, Estado = "Activa", MontoPorPeriodo = 1m,
                OtorgadaEn = DateTimeOffset.UtcNow, ActualizadaEn = DateTimeOffset.UtcNow
            });
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE programas.ofertas_de_beca SET estado = 'Expirada' WHERE postulante_id = {postulante}");
            await db.SaveChangesAsync();
        }

        var universidad = await _api.RegistrarUniversidadAsync();
        var programa = await _api.RegistrarProgramaVigenteAsync(5_000m, 2, null, true, universidad);
        var carrera = universidad.Carreras["Ingeniería Informática"];
        var detalle = await _api.Cliente("Direccion").GetFromJsonAsync<JsonElement>($"/api/programas/universidades/{universidad.Id}");
        var periodo = detalle.GetProperty("costos").EnumerateArray().Single(c => c.GetProperty("carreraId").GetGuid() == carrera)
            .GetProperty("periodoAcademicoId").GetGuid();
        var postulacion = Guid.NewGuid();
        await EventoAsync("RankingEmitido", new
        {
            cicloId = Guid.NewGuid(), programaId = programa.Id,
            seleccionadas = new[]
            {
                new { postulacionId = postulacion, postulanteId = postulante, nombreDelPostulante = "Ana Pérez", identificacion,
                    universidadId = universidad.Id, carreraId = carrera, periodoAcademicoId = periodo }
            }
        });
        var r = await Json(await _api.Cliente("Coordinador", usuarioId: programa.CoordinadorId)
            .PostAsJsonAsync($"/api/programas/{programa.Id}/ofertas", new { postulacionIds = new[] { postulacion } }));

        r.GetProperty("noEmitidas")[0].GetProperty("motivo").GetString().Should().Be("NoDobleBeneficio");
    }
}
