using System.Net;
using System.Net.Http.Json;
using Ascenso.Comunicaciones.Application.Recordatorios;
using Ascenso.Comunicaciones.Domain.Notificaciones;
using Ascenso.Comunicaciones.Domain.Recordatorios;
using Ascenso.Comunicaciones.Infrastructure.Mensajeria;
using Ascenso.Comunicaciones.Infrastructure.Persistencia;
using Ascenso.Comunicaciones.Infrastructure.Recordatorios;
using Ascenso.Comunicaciones.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Comunicaciones.Integration.Tests.Recordatorios;

/// <summary>
/// HU-63 Tareas 3.2 y 3.3 y notificaciones del Área 5 sobre PostgreSQL real: proyección local de becas vigentes,
/// apertura/cumplimiento/reprogramación de plazos con CA-63.4 y CA-63.5, anulación por revocación o conclusión y
/// avisos sin promedio.
/// </summary>
public sealed class PlazosArea5YRevocacionTests : IClassFixture<ApiDePrueba>
{
    private readonly ApiDePrueba _api;

    public PlazosArea5YRevocacionTests(ApiDePrueba api) => _api = api;

    [Fact]
    public async Task CA_63_4_ProyectaBecaVigenteYAbreReporteConFinDelDiaLocalYPeriodo()
    {
        var beca = Guid.NewGuid();
        var becario = Guid.NewGuid();
        var programa = Guid.NewGuid();
        var periodoAcademico = Guid.NewGuid();
        await Publicar("OfertaAceptada", new
        {
            ofertaId = Guid.NewGuid(), programaId = programa, postulanteId = Guid.NewGuid(),
            becaId = beca, becarioId = becario
        });
        await ProcesarBandeja();

        await using (var alcance = _api.Services.CreateAsyncScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
            var proyeccion = await db.Set<BecaVigenteParaPlazos>().AsNoTracking().SingleAsync(b => b.BecaId == beca);
            proyeccion.BecarioId.Should().Be(becario);
            proyeccion.ProgramaId.Should().Be(programa);
            proyeccion.Vigente.Should().BeTrue();
        }

        await Publicar("PeriodoDeReporteAbierto", new
        {
            periodoAcademicoId = periodoAcademico, periodo = "2027-1", fechaLimiteDeEntrega = "2027-03-20",
            programaId = programa
        });
        await ProcesarBandeja();

        await using (var alcance = _api.Services.CreateAsyncScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
            var plazo = await db.Plazos.AsNoTracking().SingleAsync(p => p.ReferenciaId
                == CatalogoDePlazos.ReferenciaDeReporteAcademico(beca, periodoAcademico));
            plazo.Tipo.Should().Be(TipoDePlazo.ReporteAcademico);
            plazo.TipoDeResponsable.Should().Be(TipoDeDestinatario.Becario);
            plazo.ResponsableId.Should().Be(becario);
            plazo.ProgramaId.Should().Be(programa);
            plazo.Periodo.Should().Be("2027-1");
            plazo.Estado.Should().Be(EstadoDePlazo.Pendiente);
            plazo.FechaLimite.Should().Be(new DateTimeOffset(2027, 3, 21, 3, 59, 0, TimeSpan.Zero));
        }
    }

    [Theory]
    [InlineData("ReporteAcademicoRecibido")]
    [InlineData("ReporteAcademicoTardio")]
    [InlineData("ReporteAcademicoCertificadoPorUniversidad")]
    public async Task CA_63_5_ReporteRecibidoTardioOCertificado_CumpleElPlazoYNotificaSinPromedio(string tipo)
    {
        var beca = Guid.NewGuid();
        var becario = Guid.NewGuid();
        var programa = Guid.NewGuid();
        var periodoAcademico = Guid.NewGuid();
        await Publicar("BecaOtorgada", new
        {
            becaId = beca, becarioId = becario, programaId = programa, periodo = "2026-2",
            periodoAcademicoId = periodoAcademico
        });
        await Publicar("PeriodoDeReporteAbierto", new
        {
            periodoAcademicoId = periodoAcademico, periodo = "2026-2", fechaLimiteDeEntrega = "2027-02-15",
            programaId = programa
        });
        await ProcesarBandeja();

        var reporte = await Publicar(tipo, new
        {
            becaId = beca, becarioId = becario, programaId = programa, periodoAcademicoId = periodoAcademico,
            periodo = "2026-2", coordinadorId = Guid.NewGuid(), pendientes = new[] { "Pago de matrícula" },
            promedio = 16.8m, escalaMaxima = 20m
        });
        await ProcesarBandeja();

        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
        var plazo = await db.Plazos.AsNoTracking().SingleAsync(p => p.ReferenciaId
            == CatalogoDePlazos.ReferenciaDeReporteAcademico(beca, periodoAcademico));
        plazo.Estado.Should().Be(EstadoDePlazo.Cumplido);

        var avisos = await db.Notificaciones.AsNoTracking().Where(n => n.EventoOrigen.Id == reporte.EventoId).ToListAsync();
        avisos.Should().ContainSingle(a => a.Tipo == tipo);
        avisos.Should().OnlyContain(a => !a.Contenido.QueOcurrio.Contains("16.8")
                                         && !a.Contenido.QueOcurrio.Contains("promedio", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task RenovacionSolicitada_CumpleLaVentanaYNotificaSegunAvisos_SinReabrirCumplidos()
    {
        var beca = Guid.NewGuid();
        var becario = Guid.NewGuid();
        var programa = Guid.NewGuid();
        var coordinador = Guid.NewGuid();
        var periodoAcademico = Guid.NewGuid();
        await Publicar("BecaOtorgada", new
        {
            becaId = beca, becarioId = becario, programaId = programa, periodo = "2026-2",
            periodoAcademicoId = periodoAcademico
        });
        await ProcesarBandeja();

        var hasta = DateTimeOffset.UtcNow.AddDays(20);
        var apertura = new
        {
            programaId = programa, periodoAcademicoId = periodoAcademico, periodo = "2026-2",
            desde = DateTimeOffset.UtcNow, hasta, version = 1
        };
        await Publicar("VentanaDeRenovacionAbierta", apertura);
        await ProcesarBandeja();

        var referencia = CatalogoDePlazos.ReferenciaDeVentanaDeRenovacion(beca, periodoAcademico);
        await using (var alcance = _api.Services.CreateAsyncScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
            var plazo = await db.Plazos.AsNoTracking().SingleAsync(p => p.ReferenciaId == referencia);
            plazo.Tipo.Should().Be(TipoDePlazo.VentanaDeRenovacion);
            plazo.Periodo.Should().Be("2026-2");
            plazo.Estado.Should().Be(EstadoDePlazo.Pendiente);
        }

        var solicitud = await Publicar("RenovacionSolicitada", new
        {
            renovacionId = Guid.NewGuid(), becaId = beca, becarioId = becario, programaId = programa,
            periodo = "2026-2", periodoAcademicoId = periodoAcademico, coordinadorId = coordinador,
            avisarBecario = true, avisarCoordinador = true, informarADireccion = true,
            promedio = 18.2m
        });
        await ProcesarBandeja();

        await using (var alcance = _api.Services.CreateAsyncScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
            var plazo = await db.Plazos.AsNoTracking().SingleAsync(p => p.ReferenciaId == referencia);
            plazo.Estado.Should().Be(EstadoDePlazo.Cumplido);
            var avisos = await db.Notificaciones.AsNoTracking()
                .Where(n => n.EventoOrigen.Id == solicitud.EventoId).ToListAsync();
            avisos.Should().HaveCount(3);
            avisos.Select(a => a.Destinatario.CuentaId.Valor).Should().Contain(becario).And.Contain(coordinador)
                .And.Contain(ApiDePrueba.UsuarioDeDireccion);
            avisos.Should().OnlyContain(a => !a.Contenido.QueOcurrio.Contains("18.2")
                                             && !a.Contenido.QueOcurrio.Contains("promedio", StringComparison.OrdinalIgnoreCase));
        }

        // Una nueva versión de la ventana no reabre un plazo ya cumplido.
        await Publicar("VentanaDeRenovacionAbierta", apertura with { version = 2, hasta = hasta.AddDays(1) });
        await ProcesarBandeja();
        await using (var alcance = _api.Services.CreateAsyncScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
            (await db.Plazos.AsNoTracking().Where(p => p.ReferenciaId == referencia).ToListAsync())
                .Should().ContainSingle().Which.Estado.Should().Be(EstadoDePlazo.Cumplido);
        }
    }

    [Fact]
    public async Task Tarea_3_3_BecaRevocadaAnulaPlazosDelBecarioYDesactivaProyeccionSinAfectarOtrosNiComite()
    {
        var beca = Guid.NewGuid();
        var becario = Guid.NewGuid();
        var programa = Guid.NewGuid();
        var periodoAcademico = Guid.NewGuid();
        var becaAjena = Guid.NewGuid();
        var becarioAjeno = Guid.NewGuid();
        var evaluador = Guid.NewGuid();

        await Publicar("BecaOtorgada", new
        {
            becaId = beca, becarioId = becario, programaId = programa, periodo = "2026-2",
            periodoAcademicoId = periodoAcademico
        });
        await Publicar("CompromisoRequerido", new
        {
            compromisoId = Guid.NewGuid(), becaId = beca, becarioId = becario, programaId = programa,
            fechaLimiteDeEntrega = DateTimeOffset.UtcNow.AddDays(5)
        });
        await Publicar("PeriodoDeReporteAbierto", new
        {
            periodoAcademicoId = periodoAcademico, periodo = "2026-2", fechaLimiteDeEntrega = "2027-02-15",
            programaId = programa
        });
        await Publicar("VentanaDeRenovacionAbierta", new
        {
            programaId = programa, periodoAcademicoId = periodoAcademico, periodo = "2026-2",
            desde = DateTimeOffset.UtcNow, hasta = DateTimeOffset.UtcNow.AddDays(10), version = 1
        });
        await Publicar("BecaOtorgada", new
        {
            becaId = becaAjena, becarioId = becarioAjeno, programaId = programa, periodo = "2026-2",
            periodoAcademicoId = Guid.NewGuid()
        });
        await Publicar("CompromisoRequerido", new
        {
            compromisoId = Guid.NewGuid(), becaId = becaAjena, becarioId = becarioAjeno, programaId = programa,
            fechaLimiteDeEntrega = DateTimeOffset.UtcNow.AddDays(5)
        });
        await Publicar("EvaluadorAsignado", new
        {
            evaluacionId = Guid.NewGuid(), programaId = programa, cicloId = Guid.NewGuid(),
            postulacionId = Guid.NewGuid(), evaluadorId = evaluador, fechaLimite = DateTimeOffset.UtcNow.AddDays(5)
        });
        await ProcesarBandeja();

        await Publicar("BecaRevocada", new
        {
            becaId = beca, becarioId = becario, causa = "InformacionFalsa", motivo = "Información falsa",
            estadoAnterior = "Activa"
        });
        await ProcesarBandeja();

        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
        var propios = await db.Plazos.AsNoTracking()
            .Where(p => p.ResponsableId == becario && p.TipoDeResponsable == TipoDeDestinatario.Becario).ToListAsync();
        propios.Should().HaveCount(3).And.OnlyContain(p => p.Estado == EstadoDePlazo.Anulado);

        (await db.Plazos.AsNoTracking().SingleAsync(p => p.ResponsableId == becarioAjeno
                                                          && p.Tipo == TipoDePlazo.Compromiso))
            .Estado.Should().Be(EstadoDePlazo.Pendiente);
        (await db.Plazos.AsNoTracking().SingleAsync(p => p.ResponsableId == evaluador
                                                          && p.Tipo == TipoDePlazo.RevisionDelComite))
            .Estado.Should().Be(EstadoDePlazo.Pendiente);
        (await db.Set<BecaVigenteParaPlazos>().AsNoTracking().SingleAsync(b => b.BecaId == beca))
            .Vigente.Should().BeFalse();
        (await db.Set<BecaVigenteParaPlazos>().AsNoTracking().SingleAsync(b => b.BecaId == becaAjena))
            .Vigente.Should().BeTrue();
    }

    [Fact]
    public async Task Tarea_3_3_BecaConcluidaAnulaPendientesYUnaAperturaPosteriorNoAbreParaEsaBeca()
    {
        var beca = Guid.NewGuid();
        var becario = Guid.NewGuid();
        var programa = Guid.NewGuid();
        var periodoAcademico = Guid.NewGuid();
        await Publicar("BecaOtorgada", new
        {
            becaId = beca, becarioId = becario, programaId = programa, periodo = "2026-2",
            periodoAcademicoId = periodoAcademico
        });
        await Publicar("PeriodoDeReporteAbierto", new
        {
            periodoAcademicoId = periodoAcademico, periodo = "2026-2", fechaLimiteDeEntrega = "2027-02-15",
            programaId = programa
        });
        await ProcesarBandeja();

        await Publicar("BecaConcluida", new
        {
            becaId = beca, becarioId = becario, programaId = programa, periodo = "2026-2",
            periodoAcademicoId = periodoAcademico, causa = "FinDelPeriodo", motivo = "Cumplió el periodo"
        });
        await ProcesarBandeja();

        await Publicar("PeriodoDeReporteAbierto", new
        {
            periodoAcademicoId = Guid.NewGuid(), periodo = "2027-1", fechaLimiteDeEntrega = "2027-03-20",
            programaId = programa
        });
        await ProcesarBandeja();

        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
        var plazos = await db.Plazos.AsNoTracking()
            .Where(p => p.ResponsableId == becario && p.TipoDeResponsable == TipoDeDestinatario.Becario).ToListAsync();
        plazos.Should().ContainSingle().Which.Estado.Should().Be(EstadoDePlazo.Anulado);
        (await db.Set<BecaVigenteParaPlazos>().AsNoTracking().SingleAsync(b => b.BecaId == beca))
            .Vigente.Should().BeFalse();
    }

    private async Task<SobreDePrueba> Publicar(string tipo, object contenido)
    {
        var sobre = new SobreDePrueba(Guid.NewGuid(), tipo, "Ascenso.Pruebas", DateTimeOffset.UtcNow, "prueba", contenido);
        (await _api.ClienteDeServicio().PostAsJsonAsync("internos/eventos", sobre)).StatusCode.Should().Be(HttpStatusCode.OK);
        return sobre;
    }

    private Task ProcesarBandeja() => _api.Services.GetRequiredService<ProcesadorDeEventosRecibidos>().ProcesarPendientes();

    private sealed record SobreDePrueba(Guid EventoId, string Tipo, string Origen, DateTimeOffset OcurridoEn,
        string Correlacion, object Contenido);
}
