using System.Net;
using System.Net.Http.Json;
using Ascenso.Comunicaciones.Application.Abstracciones;
using Ascenso.Comunicaciones.Application.Recordatorios;
using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Recordatorios;
using Ascenso.Comunicaciones.Infrastructure.Mensajeria;
using Ascenso.Comunicaciones.Infrastructure.Persistencia;
using Ascenso.Comunicaciones.Infrastructure.Recordatorios;
using Ascenso.Comunicaciones.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Comunicaciones.Integration.Tests.Recordatorios;

/// <summary>HU-64 / HU-75: UsuarioDesactivado anula los plazos RevisionDelComite pendientes del evaluador.</summary>
public sealed class DesactivacionDeEvaluadorTests : IClassFixture<ApiDePrueba>
{
    private readonly ApiDePrueba _api;

    public DesactivacionDeEvaluadorTests(ApiDePrueba api) => _api = api;

    [Fact]
    public async Task EvaluadorDesactivado_AnulaSusPlazosDelComiteRegistraBitacoraYOutboxYNoAfectaAOtros()
    {
        var evaluador = Guid.NewGuid();
        var otro = Guid.NewGuid();
        var cicloA = Guid.NewGuid();
        var cicloB = Guid.NewGuid();
        var programaA = Guid.NewGuid();
        var programaB = Guid.NewGuid();
        await AsignarEvaluador(evaluador, cicloA, programaA);
        await AsignarEvaluador(evaluador, cicloB, programaB);
        await AsignarEvaluador(otro, cicloA, programaA);
        var oferta = Guid.NewGuid();
        await Publicar("OfertaEmitida", new
        {
            ofertaId = oferta, programaId = programaA, postulanteId = evaluador,
            fechaLimiteDeRespuesta = DateTimeOffset.UtcNow.AddDays(7)
        });
        await ProcesarBandeja();

        Guid plazoA, plazoB, plazoOtro, plazoOtroTipo;
        await using (var alcance = _api.Services.CreateAsyncScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
            var delEvaluador = await db.Plazos.AsNoTracking()
                .Where(p => p.ResponsableId == evaluador && p.Tipo == TipoDePlazo.RevisionDelComite).ToListAsync();
            delEvaluador.Should().HaveCount(2).And.OnlyContain(p => p.Estado == EstadoDePlazo.Pendiente);
            plazoA = delEvaluador.Single(p => p.ProgramaId == programaA).Id.Valor;
            plazoB = delEvaluador.Single(p => p.ProgramaId == programaB).Id.Valor;
            plazoOtro = (await db.Plazos.AsNoTracking().SingleAsync(
                p => p.ResponsableId == otro && p.Tipo == TipoDePlazo.RevisionDelComite)).Id.Valor;
            plazoOtroTipo = (await db.Plazos.AsNoTracking().SingleAsync(p => p.ReferenciaId == oferta)).Id.Valor;
        }

        var eventoId = Guid.NewGuid();
        await PublicarDesactivacion(eventoId, evaluador);
        await ProcesarBandeja();

        await using (var alcance = _api.Services.CreateAsyncScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
            var plazos = await db.Plazos.AsNoTracking()
                .Where(p => p.ResponsableId == evaluador || p.ResponsableId == otro).ToListAsync();
            var anulados = plazos.Where(p => p.Id.Valor == plazoA || p.Id.Valor == plazoB).ToList();
            anulados.Should().HaveCount(2).And.OnlyContain(p => p.Estado == EstadoDePlazo.Anulado && p.CerradoEn != null);
            plazos.Single(p => p.Id.Valor == plazoOtro).Estado.Should().Be(EstadoDePlazo.Pendiente);
            plazos.Single(p => p.Id.Valor == plazoOtroTipo).Estado.Should().Be(EstadoDePlazo.Pendiente);
            plazos.Should().NotContain(p => p.ResponsableId == otro && p.Estado == EstadoDePlazo.Anulado);

            var bitacora = await db.Bitacora.AsNoTracking()
                .Where(b => b.Evento == nameof(PlazoAnulado)).Select(b => b.Datos).ToListAsync();
            var outbox = await db.Outbox.AsNoTracking()
                .Where(o => o.Tipo == nameof(PlazoAnulado)).Select(o => o.Contenido).ToListAsync();
            foreach (var id in new[] { plazoA, plazoB })
            {
                bitacora.Count(d => d.Contains(id.ToString())).Should().Be(1);
                outbox.Count(c => c.Contains(id.ToString())).Should().Be(1);
            }
            bitacora.Should().NotContain(d => d.Contains(plazoOtro.ToString()) || d.Contains(plazoOtroTipo.ToString()));
            outbox.Should().NotContain(c => c.Contains(plazoOtro.ToString()) || c.Contains(plazoOtroTipo.ToString()));
        }
    }

    [Fact]
    public async Task EventoDuplicado_NoRegistraNuevosEventosNiMensajesDeOutbox()
    {
        var evaluador = Guid.NewGuid();
        await AsignarEvaluador(evaluador, Guid.NewGuid(), Guid.NewGuid());
        await ProcesarBandeja();
        var plazoId = await PlazoIdDelComite(evaluador);

        var eventoId = Guid.NewGuid();
        await PublicarDesactivacion(eventoId, evaluador);
        await ProcesarBandeja();
        (await ContarEventosDeAnulacion(plazoId)).Should().Be((1, 1));

        // El mismo eventoId: la bandeja lo descarta.
        await PublicarDesactivacion(eventoId, evaluador);
        await ProcesarBandeja();
        (await ContarEventosDeAnulacion(plazoId)).Should().Be((1, 1));

        // Otro eventoId con el mismo usuario: el plazo ya no está Pendiente y no se vuelve a anular.
        await PublicarDesactivacion(Guid.NewGuid(), evaluador);
        await ProcesarBandeja();
        (await ContarEventosDeAnulacion(plazoId)).Should().Be((1, 1));

        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
        (await db.Plazos.AsNoTracking().SingleAsync(
            p => p.ResponsableId == evaluador && p.Tipo == TipoDePlazo.RevisionDelComite)).Estado
            .Should().Be(EstadoDePlazo.Anulado);
        (await db.EventosRecibidos.AsNoTracking().CountAsync(e => e.EventoId == eventoId)).Should().Be(1);
    }

    [Fact]
    public async Task UsuarioDesactivado_SinUsuarioId_SeDescartaSinReintentar()
    {
        var eventoId = Guid.NewGuid();
        await Publicar(eventoId, "UsuarioDesactivado", "Ascenso.Administracion", new
        {
            tipo = "EvaluadorExterno", clase = "Evaluador", motivo = "Fin de contrato"
        });
        await ProcesarBandeja();

        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
        var recibido = await db.EventosRecibidos.AsNoTracking().SingleAsync(e => e.EventoId == eventoId);
        recibido.ProcesadoEn.Should().NotBeNull();
    }

    [Fact]
    public async Task EvaluadorDesactivado_ElPlazoAnuladoNoEsConsideradoPorLosTrabajosDelComite()
    {
        var evaluador = Guid.NewGuid();
        var ciclo = Guid.NewGuid();
        var cierre = DateTimeOffset.UtcNow.AddHours(23);
        for (var i = 0; i < 3; i++)
            await Publicar("EvaluadorAsignado", new
            {
                evaluacionId = new { valor = Guid.NewGuid() }, programaId = new { valor = ApiDePrueba.ProgramaConCoordinador },
                cicloId = new { valor = ciclo }, postulacionId = new { valor = Guid.NewGuid() },
                evaluadorId = new { valor = evaluador }, fechaLimite = cierre
            });
        await ProcesarBandeja();
        var plazoId = await PlazoIdDelComite(evaluador);

        await PublicarDesactivacion(Guid.NewGuid(), evaluador);
        await ProcesarBandeja();

        await using (var alcance = _api.Services.CreateAsyncScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
            (await db.Plazos.AsNoTracking().SingleAsync(p => p.ResponsableId == evaluador)).Estado
                .Should().Be(EstadoDePlazo.Anulado);
            var lectura = alcance.ServiceProvider.GetRequiredService<ILecturaDePlazos>();
            var ahora = alcance.ServiceProvider.GetRequiredService<IReloj>().Ahora;
            (await lectura.PendientesAsync(ahora, delComite: true)).Should().NotContain(new PlazoId(plazoId));
            (await lectura.ConAvisoPendienteAsync()).Should().NotContain(new PlazoId(plazoId));
        }

        // Aunque el lote cumpla la ventana y falte poco para el cierre, el trabajo no avisa ni recuerda el plazo anulado.
        await using (var alcance = _api.Services.CreateAsyncScope())
            await alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>().Plazos
                .Where(p => p.ResponsableId == evaluador)
                .ExecuteUpdateAsync(p => p
                    .SetProperty(x => x.UltimaAsignacionEn, DateTimeOffset.UtcNow.AddMinutes(-2))
                    .SetProperty(x => x.CreadoEn, DateTimeOffset.UtcNow.AddDays(-2)));
        await _api.Services.GetRequiredService<TrabajoAvisosYRecordatoriosDelComite>().Procesar();

        await using (var alcance = _api.Services.CreateAsyncScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
            var notificaciones = await db.Notificaciones.AsNoTracking()
                .Where(n => n.Tipo == ContenidoDeRecordatorios.TipoAvisoDeAsignaciones
                            || n.Tipo == ContenidoDeRecordatorios.TipoRecordatorioUrgenteDelComite
                            || n.Tipo == ContenidoDeRecordatorios.TipoCopiaAlCoordinador
                            || n.Tipo == "RecordatorioRevisionDelComite")
                .ToListAsync();
            notificaciones.Where(n => n.Destinatario.CuentaId.Valor == evaluador).Should().BeEmpty();
            var bitacora = await db.Bitacora.AsNoTracking()
                .Where(b => b.Evento == nameof(RecordatorioAlComiteEnviado) || b.Evento == nameof(AsignacionesAvisadasAlComite))
                .Select(b => b.Datos).ToListAsync();
            bitacora.Should().NotContain(d => d.Contains(evaluador.ToString()));
        }
    }

    private async Task AsignarEvaluador(Guid evaluador, Guid ciclo, Guid programa) =>
        await Publicar("EvaluadorAsignado", new
        {
            evaluacionId = new { valor = Guid.NewGuid() }, programaId = new { valor = programa },
            cicloId = new { valor = ciclo }, postulacionId = new { valor = Guid.NewGuid() },
            evaluadorId = new { valor = evaluador }, fechaLimite = DateTimeOffset.UtcNow.AddDays(5)
        });

    private Task PublicarDesactivacion(Guid eventoId, Guid usuarioId) =>
        Publicar(eventoId, "UsuarioDesactivado", "Ascenso.Administracion", new
        {
            usuarioId, tipo = "EvaluadorExterno", clase = "Evaluador", motivo = "Fin de contrato",
            ocurridoEn = DateTimeOffset.UtcNow
        });

    private async Task Publicar(string tipo, object contenido) =>
        await Publicar(Guid.NewGuid(), tipo, "Ascenso.Pruebas", contenido);

    private async Task Publicar(Guid eventoId, string tipo, string origen, object contenido) =>
        (await _api.ClienteDeServicio().PostAsJsonAsync("internos/eventos", new
        {
            eventoId, tipo, origen, ocurridoEn = DateTimeOffset.UtcNow, correlacion = "prueba", contenido
        })).StatusCode.Should().Be(HttpStatusCode.OK);

    private Task ProcesarBandeja() => _api.Services.GetRequiredService<ProcesadorDeEventosRecibidos>().ProcesarPendientes();

    private async Task<Guid> PlazoIdDelComite(Guid evaluador)
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
        return (await db.Plazos.AsNoTracking().SingleAsync(
            p => p.ResponsableId == evaluador && p.Tipo == TipoDePlazo.RevisionDelComite)).Id.Valor;
    }

    private async Task<(int Bitacora, int Outbox)> ContarEventosDeAnulacion(Guid plazoId)
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
        var bitacora = await db.Bitacora.AsNoTracking()
            .Where(b => b.Evento == nameof(PlazoAnulado)).Select(b => b.Datos).ToListAsync();
        var outbox = await db.Outbox.AsNoTracking()
            .Where(o => o.Tipo == nameof(PlazoAnulado)).Select(o => o.Contenido).ToListAsync();
        return (bitacora.Count(d => d.Contains(plazoId.ToString())), outbox.Count(c => c.Contains(plazoId.ToString())));
    }
}
