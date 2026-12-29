using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Events;
using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Application.Universidades;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Programas.Reservas;
using Ascenso.Programas.Domain.Shared;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Infrastructure.Persistence.Entities;
using Ascenso.Programas.Integration.Tests.Apoyo;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Programas.Integration.Tests.Api;

/// <summary>HU-32 tareas 4.1 y 5.1: modelo de lectura del presupuesto de extremo a extremo (CA-32.3 a CA-32.5, FA-1, FA-3).</summary>
[Collection(ColeccionPostgreSql.Nombre)]
public class ApiPresupuestoDeProgramasTests : IClassFixture<ApiDePrueba>
{
    private readonly ApiDePrueba _api;

    public ApiPresupuestoDeProgramasTests(ApiDePrueba api) => _api = api;

    private static async Task<JsonElement> Json(HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>();

    private Task<HttpResponseMessage> ReservarAsync(Guid programa, decimal monto, string origen = "Oferta")
        => _api.Cliente("Integracion", con2FA: false).PostAsJsonAsync($"/api/programas/{programa}/reservas",
            new { Origen = origen, OrigenId = Guid.NewGuid(), PeriodoAcademicoId = Guid.NewGuid(), Monto = monto, OperacionId = Guid.NewGuid() });

    private async Task<JsonElement> DetalleAsync(Guid programa, string rol = "AdministradorFinanciero")
        => await Json(await _api.Cliente(rol).GetAsync($"/api/programas/{programa}/presupuesto"));

    [Fact]
    public async Task ElProgramaRecienRegistrado_ApareceAntesDeLaAprobacion()
    {
        var registro = await _api.Cliente("Direccion").PostAsJsonAsync("/api/programas", new
        {
            Nombre = "Programa nuevo " + Guid.NewGuid().ToString("N"),
            PeriodoInicioId = Guid.NewGuid(),
            Cobertura = new { Tipo = 1 },
            Cupo = 2,
            DuracionPeriodos = 4,
            CoordinadorId = Guid.NewGuid(),
            Aportes = new[] { new { DonanteId = await _api.RegistrarDonanteAsync(), Monto = 5_000m } }
        });
        registro.StatusCode.Should().Be(HttpStatusCode.Created);
        var id = (await Json(registro)).GetProperty("id").GetGuid();

        var lista = await Json(await _api.Cliente("Direccion").GetAsync("/api/programas/presupuesto"));

        var fila = lista.EnumerateArray().Single(f => f.GetProperty("programaId").GetGuid() == id);
        fila.GetProperty("presupuestoTotal").GetDecimal().Should().Be(5_000m);
        fila.GetProperty("disponible").GetDecimal().Should().Be(5_000m);
        fila.GetProperty("cupoDisponible").GetInt32().Should().Be(2);
        fila.GetProperty("estado").GetString().Should().Be("EnConfiguracion");
        fila.GetProperty("sinPresupuestoDisponible").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task ReasignarCoordinador_ActualizaElAlcanceDeLaVista()
    {
        var p = await _api.RegistrarProgramaVigenteAsync();
        var nuevo = Guid.NewGuid();
        var direccion = _api.Cliente("Direccion");
        var ruta = $"/api/programas/{p.Id}/coordinador";

        var respuesta = await direccion.PutAsJsonAsync(ruta, new
        {
            NuevoCoordinadorId = nuevo,
            Justificacion = "Traspaso del programa"
        });
        respuesta.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var anterior = _api.Cliente("Coordinador", usuarioId: p.CoordinadorId);
        var actual = _api.Cliente("Coordinador", usuarioId: nuevo);
        var anteriorVista = await anterior.GetFromJsonAsync<JsonElement>("/api/programas/presupuesto");
        var actualVista = await actual.GetFromJsonAsync<JsonElement>("/api/programas/presupuesto");
        anteriorVista.EnumerateArray().Should().NotContain(f => f.GetProperty("programaId").GetGuid() == p.Id);
        actualVista.EnumerateArray().Should().Contain(f => f.GetProperty("programaId").GetGuid() == p.Id);
    }

    [Fact]
    public async Task AumentarCupoVigente_ActualizaLaVistaConElCupoYaOcupado()
    {
        var p = await _api.RegistrarProgramaVigenteAsync(cupo: 2);
        (await ReservarAsync(p.Id, 1_000m)).StatusCode.Should().Be(HttpStatusCode.Created);
        var cifras = (await DetalleAsync(p.Id)).GetProperty("cifras");

        var respuesta = await _api.Cliente("Direccion").PutAsJsonAsync($"/api/programas/{p.Id}", new
        {
            Nombre = cifras.GetProperty("nombre").GetString(),
            Cobertura = new { Tipo = 1 },
            Cupo = 3,
            DuracionPeriodos = 4,
            Justificacion = "Se aprobó ampliar el programa"
        });
        respuesta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var actual = (await DetalleAsync(p.Id)).GetProperty("cifras");
        actual.GetProperty("cupo").GetInt32().Should().Be(3);
        actual.GetProperty("cupoDisponible").GetInt32().Should().Be(2);

        using var scope = _api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BecasDbContext>();
        var entrada = await db.Bitacora.AsNoTracking().SingleAsync(b => b.AgregadoId == p.Id && b.Evento == "ProgramaDeBecaModificado");
        using var datos = JsonDocument.Parse(entrada.Datos!);
        datos.RootElement.GetProperty("CupoAnterior").GetInt32().Should().Be(2);
        datos.RootElement.GetProperty("Cupo").GetInt32().Should().Be(3);
    }

    [Fact]
    public async Task CA324_TrasUnaReserva_LaVistaCambiaYSePublicanLasCifras()
    {
        var p = await _api.RegistrarProgramaVigenteAsync(5_000m, cupo: 2);

        (await ReservarAsync(p.Id, 1_000m)).StatusCode.Should().Be(HttpStatusCode.Created);

        var detalle = await DetalleAsync(p.Id);
        detalle.GetProperty("cifras").GetProperty("disponible").GetDecimal().Should().Be(4_000m);
        detalle.GetProperty("cifras").GetProperty("ofertasEmitidas").GetDecimal().Should().Be(1_000m);
        using var scope = _api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BecasDbContext>();
        var mensajes = await db.Set<MensajeDeOutbox>().AsNoTracking().Where(m => m.Tipo == "PresupuestoDelProgramaActualizado")
            .Select(m => m.Contenido).ToListAsync();
        mensajes.Should().Contain(c => c.Contains(p.Id.ToString()) && c.Contains("4000"));
    }

    [Theory]
    [InlineData("BecaRevocada", true)]
    [InlineData("BecaRevocada", false)]
    [InlineData("BecaConcluida", true)]
    [InlineData("BecaConcluida", false)]
    public async Task FinDeBeca_ConPagoParcial_ContabilizaPagoTardio(string terminal, bool cierrePrimero)
    {
        var p = await _api.RegistrarProgramaVigenteAsync(5_000m, cupo: 1);
        var ahora = DateTimeOffset.UtcNow.AddMinutes(-3);
        var cierre = ahora.AddMinutes(1);
        var becaId = Guid.NewGuid();
        var periodoAcademicoId = Guid.NewGuid();
        var oferta = Guid.NewGuid();
        await ConfirmarMovimientoAsync(programa =>
        {
            var reserva = programa.Reservar(new SolicitudDeReserva(
                OrigenDeReserva.Oferta, oferta, periodoAcademicoId, 1200m, Guid.NewGuid()), ahora);
            return programa.VincularReservaABeca(reserva.Valor.ReservaId!.Value, oferta, becaId);
        });

        using var cliente = _api.Cliente("Integracion", con2FA: false);
        async Task Enviar(string tipo, object contenido)
        {
            var evento = new { eventoId = Guid.NewGuid(), tipo, ocurridoEn = DateTimeOffset.UtcNow, contenido,
                origen = tipo == terminal ? "Ascenso.GestionDeBecas" : "Ascenso.Desembolsos" };
            foreach (var e in new[] { evento, evento, evento with { eventoId = Guid.NewGuid() } })
                (await cliente.PostAsJsonAsync("/internos/eventos", e)).EnsureSuccessStatusCode();
        }

        var fin = new { becaId, instante = cierre };
        if (cierrePrimero) await Enviar(terminal, fin);
        await Enviar("DesembolsoCancelado", new { becaId, periodoAcademicoId, desembolsoId = Guid.NewGuid(),
            causa = "PeriodoCerrado", monto = 200m, moneda = "USD" });
        if (!cierrePrimero) await Enviar(terminal, fin);
        await Enviar("DesembolsoPagado", new { becaId, periodoAcademicoId, desembolsoId = Guid.NewGuid(),
            ocurridoEn = cierre.AddSeconds(-2), monto = 600m, moneda = "USD" });
        var actual = (await DetalleAsync(p.Id)).GetProperty("cifras");
        actual.GetProperty("comprometido").GetDecimal().Should().Be(0);
        actual.GetProperty("desembolsado").GetDecimal().Should().Be(600);
        actual.GetProperty("disponible").GetDecimal().Should().Be(4400);
        actual.GetProperty("cupoDisponible").GetInt32().Should().Be(1);
        await using var scope = _api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BecasDbContext>();
        var reserva = await db.Set<ReservaDePresupuesto>().SingleAsync(r => r.OrigenId == becaId);
        reserva.LiberadaEn.Should().BeCloseTo(cierre, TimeSpan.FromMilliseconds(1));

        async Task ConfirmarMovimientoAsync(Func<ProgramaDeBeca, Result> aplicar)
        {
            await using var alcance = _api.Services.CreateAsyncScope();
            var servicios = alcance.ServiceProvider;
            var uow = servicios.GetRequiredService<IUnitOfWork>();
            await using var transaccion = await uow.BeginAsync(CancellationToken.None);
            var programa = await servicios.GetRequiredService<IProgramaRepository>().ObtenerParaReservarAsync(p.Id);
            aplicar(programa!).EsExito.Should().BeTrue();
            await PublicadorDeEventosDeDominio.PublicarAsync(servicios.GetRequiredService<IPublisher>(),
                UsuarioSistema.Instancia, programa!, "Prueba de proyección de movimientos de presupuesto", CancellationToken.None);
            await uow.SaveChangesAsync(CancellationToken.None);
            await transaccion.CommitAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task PagoDevolucionYRevocacion_ActualizanLaVistaSinLiberarDosVeces()
    {
        var p = await _api.RegistrarProgramaVigenteAsync(5_000m, cupo: 1);
        var ahora = DateTimeOffset.UtcNow;
        var oferta = Guid.NewGuid();
        var pago = Guid.NewGuid();
        var devolucion = Guid.NewGuid();
        var beca = Guid.NewGuid();
        var reservaId = Guid.Empty;

        await ConfirmarMovimientoAsync(programa =>
        {
            var reserva = programa.Reservar(new SolicitudDeReserva(
                OrigenDeReserva.Oferta, oferta, Guid.NewGuid(), 1_200m, Guid.NewGuid()), ahora);
            reservaId = reserva.Valor.ReservaId!.Value;
            return programa.VincularReservaABeca(reservaId, oferta, beca);
        });

        await ConfirmarMovimientoAsync(programa => programa.ImputarDesembolso(reservaId, 600m, pago, ahora));
        var trasPago = (await DetalleAsync(p.Id)).GetProperty("cifras");
        (trasPago.GetProperty("comprometido").GetDecimal(), trasPago.GetProperty("desembolsado").GetDecimal())
            .Should().Be((600m, 600m));

        await ConfirmarMovimientoAsync(programa => programa.RevertirDesembolso(pago, 150m, devolucion, ahora));
        var cifras = (await DetalleAsync(p.Id)).GetProperty("cifras");
        (cifras.GetProperty("comprometido").GetDecimal(), cifras.GetProperty("desembolsado").GetDecimal(),
            cifras.GetProperty("disponible").GetDecimal(), cifras.GetProperty("cupoDisponible").GetInt32())
            .Should().Be((750m, 450m, 3_800m, 0));

        await using var scope = _api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BecasDbContext>();
        var mensajes = await db.Outbox.AsNoTracking()
            .Where(m => m.Tipo == "PresupuestoDelProgramaActualizado").Select(m => m.Contenido).ToListAsync();
        var saldos = mensajes.Select(m => JsonSerializer.Deserialize<JsonElement>(m))
            .Where(m => m.GetProperty("programaId").GetGuid() == p.Id)
            .Select(m => (m.GetProperty("comprometido").GetDecimal(), m.GetProperty("desembolsado").GetDecimal()));
        saldos.Should().ContainSingle(s => s.Item1 == 600m && s.Item2 == 600m);
        saldos.Should().ContainSingle(s => s.Item1 == 750m && s.Item2 == 450m);

        using var integracion = _api.Cliente("Integracion", con2FA: false);
        var eventoId = Guid.NewGuid();
        (await RevocarAsync(eventoId)).Should().BeTrue();
        await VerificarCifrasTrasRevocacionAsync();
        (await RevocarAsync(eventoId)).Should().BeFalse();
        (await RevocarAsync(Guid.NewGuid())).Should().BeTrue();
        await VerificarCifrasTrasRevocacionAsync();

        var liberaciones = await db.Outbox.AsNoTracking()
            .Where(m => m.Tipo == "PresupuestoLiberado").Select(m => m.Contenido).ToListAsync();
        liberaciones.Select(m => JsonSerializer.Deserialize<JsonElement>(m))
            .Where(m => m.GetProperty("origenId").GetGuid() == beca)
            .Should().ContainSingle().Which.GetProperty("monto").GetDecimal().Should().Be(750m);

        async Task<bool> RevocarAsync(Guid id)
        {
            using var respuesta = await integracion.PostAsJsonAsync("/internos/eventos", new
            {
                eventoId = id, tipo = "BecaRevocada", origen = "Ascenso.Seguimiento",
                ocurridoEn = ahora, contenido = new { becaId = beca }
            });
            respuesta.EnsureSuccessStatusCode();
            return (await Json(respuesta)).GetProperty("procesado").GetBoolean();
        }

        async Task VerificarCifrasTrasRevocacionAsync()
        {
            var actual = (await DetalleAsync(p.Id)).GetProperty("cifras");
            (actual.GetProperty("comprometido").GetDecimal(), actual.GetProperty("desembolsado").GetDecimal(),
                actual.GetProperty("disponible").GetDecimal(), actual.GetProperty("cupoDisponible").GetInt32())
                .Should().Be((0m, 450m, 4_550m, 1));
        }

        async Task ConfirmarMovimientoAsync(Func<ProgramaDeBeca, Result> aplicar)
        {
            await using var alcance = _api.Services.CreateAsyncScope();
            var servicios = alcance.ServiceProvider;
            var uow = servicios.GetRequiredService<IUnitOfWork>();
            await using var transaccion = await uow.BeginAsync(CancellationToken.None);
            var programa = await servicios.GetRequiredService<IProgramaRepository>().ObtenerParaReservarAsync(p.Id);
            aplicar(programa!).EsExito.Should().BeTrue();
            await PublicadorDeEventosDeDominio.PublicarAsync(servicios.GetRequiredService<IPublisher>(),
                UsuarioSistema.Instancia, programa!, "Prueba de proyección de movimientos de presupuesto", CancellationToken.None);
            await uow.SaveChangesAsync(CancellationToken.None);
            await transaccion.CommitAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task CA323_RenovacionPendiente_BajaElDisponible_YLuegoSeLibera()
    {
        var p = await _api.RegistrarProgramaVigenteAsync(10_000m, cupo: 1);

        await ReservarAsync(p.Id, 3_000m, "Renovacion");

        var cifras = (await DetalleAsync(p.Id)).GetProperty("cifras");
        cifras.GetProperty("renovacionesPendientes").GetDecimal().Should().Be(3_000m);
        cifras.GetProperty("disponible").GetDecimal().Should().Be(7_000m);
        cifras.GetProperty("cupoDisponible").GetInt32().Should().Be(1);
    }

    [Fact]
    public async Task FA2_SinDisponible_SeMarca()
    {
        var p = await _api.RegistrarProgramaVigenteAsync(1_000m, cupo: 3);
        await ReservarAsync(p.Id, 1_000m);

        (await DetalleAsync(p.Id)).GetProperty("cifras").GetProperty("sinPresupuestoDisponible").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task CA325_FA1_FA3_AlcanceDelCoordinador()
    {
        var p = await _api.RegistrarProgramaVigenteAsync();
        var otro = await _api.RegistrarProgramaVigenteAsync();

        var suyos = await Json(await _api.Cliente("Coordinador", usuarioId: p.CoordinadorId).GetAsync("/api/programas/presupuesto"));
        suyos.EnumerateArray().Select(f => f.GetProperty("programaId").GetGuid()).Should().Equal(p.Id);
        (await Json(await _api.Cliente("Coordinador").GetAsync("/api/programas/presupuesto"))).GetArrayLength().Should().Be(0);

        (await _api.Cliente("Coordinador", usuarioId: p.CoordinadorId).GetAsync($"/api/programas/{otro.Id}/presupuesto"))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await _api.Cliente("Coordinador", usuarioId: p.CoordinadorId).GetAsync($"/api/programas/{p.Id}/presupuesto"))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        (await _api.Cliente("Direccion").GetAsync($"/api/programas/{Guid.NewGuid()}/presupuesto")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await _api.Cliente("AdministradorFinanciero", con2FA: false).GetAsync("/api/programas/presupuesto")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await _api.Cliente("Integracion", con2FA: false).GetAsync("/api/programas/presupuesto")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Detalle_AportesPorDonanteConSuNombre()
    {
        var p = await _api.RegistrarProgramaVigenteAsync(5_000m);
        var donante = await _api.RegistrarDonanteAsync(nombre: "Fundación Para Pruebas");
        (await _api.Cliente("AdministradorFinanciero").PostAsJsonAsync($"/api/programas/{p.Id}/aportes",
            new { DonanteId = donante, Monto = 2_000m, PeriodoAcademicoId = Guid.NewGuid(), FechaDelAporte = DateTimeOffset.UtcNow, ReferenciaDelAcuerdo = "Acuerdo de prueba" }))
            .IsSuccessStatusCode.Should().BeTrue();

        var detalle = await DetalleAsync(p.Id);

        detalle.GetProperty("cifras").GetProperty("presupuestoTotal").GetDecimal().Should().Be(7_000m);
        var aportes = detalle.GetProperty("aportesPorDonante").EnumerateArray().ToList();
        aportes.Should().HaveCount(2);
        aportes.Should().Contain(a => a.GetProperty("nombre").GetString() == "Fundación Para Pruebas" && a.GetProperty("neto").GetDecimal() == 2_000m);
    }

    [Fact]
    public async Task CargaInicial_LlenaLasFilasQueFaltan()
    {
        var p = await _api.RegistrarProgramaVigenteAsync(5_000m, cupo: 3);
        await ReservarAsync(p.Id, 1_200m);
        using var scope = _api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BecasDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM programas.vista_presupuesto_de_programas WHERE programa_id = {p.Id}");

        await db.Database.ExecuteSqlRawAsync(CargaInicialDeLaVistaDePresupuesto.Sql);
        await db.Database.ExecuteSqlRawAsync(CargaInicialDeLaVistaDePresupuesto.Sql);                    // idempotente

        var fila = await db.VistaDePresupuesto.AsNoTracking().SingleAsync(v => v.ProgramaId == p.Id);
        (fila.PresupuestoTotal, fila.OfertasEmitidas, fila.Comprometido, fila.Disponible, fila.CupoDisponible, fila.Estado)
            .Should().Be((5_000m, 1_200m, 1_200m, 3_800m, 2, "Vigente"));
    }

    [Fact]
    public async Task Reparacion_ActualizaLaFilaQueTieneOtroCoordinadorYCifrasAtrasadas()
    {
        var p = await _api.RegistrarProgramaVigenteAsync(5_000m, cupo: 3);
        (await ReservarAsync(p.Id, 1_200m)).StatusCode.Should().Be(HttpStatusCode.Created);
        using var scope = _api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BecasDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE programas.vista_presupuesto_de_programas
            SET coordinador_id = {Guid.NewGuid()}, disponible = 0, cupo_disponible = 0
            WHERE programa_id = {p.Id}
            """);

        await db.Database.ExecuteSqlRawAsync(CargaInicialDeLaVistaDePresupuesto.ActualizarSql);
        await db.Database.ExecuteSqlRawAsync(CargaInicialDeLaVistaDePresupuesto.ActualizarSql);

        var fila = await db.VistaDePresupuesto.AsNoTracking().SingleAsync(v => v.ProgramaId == p.Id);
        (fila.CoordinadorId, fila.Disponible, fila.CupoDisponible).Should().Be((p.CoordinadorId, 3_800m, 2));
    }
}
