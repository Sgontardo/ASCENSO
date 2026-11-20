using Ascenso.Evaluacion.Application.Comites.AgregarMiembros;
using Ascenso.Evaluacion.Application.Comites.DesactivarMiembro;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Infrastructure.Contexto;
using Ascenso.Evaluacion.Infrastructure.Mensajeria;
using Ascenso.Evaluacion.Infrastructure.Persistencia;
using Ascenso.Evaluacion.Integration.Tests.Apoyo;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Ascenso.Evaluacion.Integration.Tests.Mensajeria;

using Evaluacion = Ascenso.Evaluacion.Domain.Evaluaciones.Evaluacion;

/// <summary>CA-14.4 de punta a punta: la desactivación llega por el outbox y anula las evaluaciones pendientes.</summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public class DespachadorDeOutboxTests
{
    private readonly BaseDeDatosFixture _bd;
    private readonly IPublicadorDeIntegracion _publicador = Substitute.For<IPublicadorDeIntegracion>();

    public DespachadorDeOutboxTests(BaseDeDatosFixture bd) => _bd = bd;

    private ServiceProvider Servicios() => _bd.CrearServicios(s =>
    {
        s.RemoveAll<IPublicadorDeIntegracion>();
        s.AddSingleton(_publicador);
    });

    /// <summary>Comité con Ana, una evaluación Asignada y otra Enviada de Ana; luego se desactiva a Ana.</summary>
    private async Task<(ProgramaId Programa, UsuarioId Ana, EvaluacionId Asignada, EvaluacionId Enviada, Guid EventoId)>
        DesactivarAAnaConEvaluaciones(ServiceProvider servicios)
    {
        var programa = ProgramaId.Nuevo();
        var ana = _bd.Candidato("Ana Pérez", TipoDeMiembro.Interno);
        var luis = _bd.Candidato("Luis Gómez", TipoDeMiembro.Externo);
        var asignada = EvaluacionId.Nuevo();
        var enviada = EvaluacionId.Nuevo();

        await using (var alcance = servicios.ComoCoordinador(programa))
        {
            await alcance.ServiceProvider.GetRequiredService<ISender>().Send(
                new AgregarMiembrosAlComite(programa.Valor, new[] { ana.UsuarioId.Valor, luis.UsuarioId.Valor }));

            var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
            db.Evaluaciones.AddRange(
                Evaluacion.Restaurar(asignada, CicloId.Nuevo(), programa, PostulacionId.Nuevo(), ana.UsuarioId, EstadoEvaluacion.Asignada),
                Evaluacion.Restaurar(enviada, CicloId.Nuevo(), programa, PostulacionId.Nuevo(), ana.UsuarioId, EstadoEvaluacion.Enviada));
            await db.SaveChangesAsync();
        }

        await using (var alcance = servicios.ComoCoordinador(programa))
        {
            var resultado = await alcance.ServiceProvider.GetRequiredService<ISender>()
                .Send(new DesactivarMiembroDelComite(programa.Valor, ana.UsuarioId.Valor));
            resultado.EsExito.Should().BeTrue();
        }

        await using var consulta = servicios.CreateAsyncScope();
        // La fila de bitácora y el mensaje de outbox comparten el id del evento.
        var eventoId = await consulta.ServiceProvider.GetRequiredService<EvaluacionDbContext>().Bitacora
            .Where(b => b.ProgramaId == programa.Valor && b.Evento == nameof(MiembroDesactivadoDelComite))
            .Select(b => b.EventoId).SingleAsync();

        return (programa, ana.UsuarioId, asignada, enviada, eventoId);
    }

    private static async Task<Evaluacion> Cargar(ServiceProvider servicios, EvaluacionId id)
    {
        await using var alcance = servicios.CreateAsyncScope();
        return await alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>()
            .Evaluaciones.AsNoTracking().SingleAsync(e => e.Id == id);
    }

    [Fact]
    public async Task CA_14_4_AlDespachar_LaAsignadaPasaAAnulada_YLaEnviadaSeConserva()
    {
        await using var servicios = Servicios();
        var caso = await DesactivarAAnaConEvaluaciones(servicios);

        (await Cargar(servicios, caso.Asignada)).Estado.Should().Be(EstadoEvaluacion.Asignada, "aún no se despachó");

        // La base es compartida por toda la colección: se procesa todo lo pendiente, no solo el primer lote de 50,
        // para que el evento de esta prueba no quede detrás de los de otras pruebas.
        await servicios.GetRequiredService<DespachadorDeOutbox>().ProcesarPendientesAsync(lote: 10_000);

        var asignada = await Cargar(servicios, caso.Asignada);
        asignada.Estado.Should().Be(EstadoEvaluacion.Anulada);
        asignada.MotivoDeAnulacion.Should().Be(MotivoDeAnulacion.MiembroDesactivado);
        (await Cargar(servicios, caso.Enviada)).Estado.Should().Be(EstadoEvaluacion.Enviada);
    }

    [Fact]
    public async Task AlDespachar_LaAnulacionQuedaEnBitacoraComoAccionDelSistema_YSeMarcaElMensaje()
    {
        await using var servicios = Servicios();
        var caso = await DesactivarAAnaConEvaluaciones(servicios);

        await servicios.GetRequiredService<DespachadorDeOutbox>().ProcesarAsync(caso.EventoId);

        await using var consulta = servicios.CreateAsyncScope();
        var db = consulta.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
        var anulacion = await db.Bitacora.AsNoTracking()
            .SingleAsync(b => b.ProgramaId == caso.Programa.Valor && b.Evento == nameof(EvaluacionAnulada));
        anulacion.ActorId.Should().Be(ContextoDeEjecucion.IdDelSistema.Valor);
        anulacion.ActorRol.Should().Be(ContextoDeEjecucion.RolDelSistema);

        (await db.Outbox.AsNoTracking().SingleAsync(o => o.Id == caso.EventoId)).ProcesadoEn.Should().NotBeNull();
        (await db.Outbox.AsNoTracking().AnyAsync(o => o.Id == anulacion.EventoId)).Should().BeTrue(
            "la anulación también se publica para que Comunicaciones alerte la reasignación");
        await _publicador.Received().Publicar(Arg.Is<MensajeDeOutbox>(m => m.Id == caso.EventoId), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UnEventoEntregadoDosVeces_SoloSeProcesaUnaVez()
    {
        await using var servicios = Servicios();
        var caso = await DesactivarAAnaConEvaluaciones(servicios);
        var despachador = servicios.GetRequiredService<DespachadorDeOutbox>();
        await despachador.ProcesarAsync(caso.EventoId);

        // Una nueva evaluación Asignada de Ana, y el mismo mensaje vuelve a quedar pendiente (entrega repetida).
        var nueva = EvaluacionId.Nuevo();
        await using (var alcance = servicios.CreateAsyncScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
            db.Evaluaciones.Add(Evaluacion.Restaurar(
                nueva, CicloId.Nuevo(), caso.Programa, PostulacionId.Nuevo(), caso.Ana, EstadoEvaluacion.Asignada));
            await db.SaveChangesAsync();
            await db.Outbox.Where(o => o.Id == caso.EventoId)
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.ProcesadoEn, (DateTimeOffset?)null));
        }

        await despachador.ProcesarAsync(caso.EventoId);

        (await Cargar(servicios, nueva)).Estado.Should().Be(EstadoEvaluacion.Asignada);
    }

    [Fact]
    public async Task SiFallaLaPublicacion_ElMensajeQuedaPendiente_ConElErrorYSinAnularNada()
    {
        _publicador.Publicar(default!, default).ThrowsAsyncForAnyArgs(new HttpRequestException("Área 6 no responde"));
        await using var servicios = Servicios();
        var caso = await DesactivarAAnaConEvaluaciones(servicios);

        var exito = await servicios.GetRequiredService<DespachadorDeOutbox>().ProcesarAsync(caso.EventoId);

        exito.Should().BeFalse();
        await using var consulta = servicios.CreateAsyncScope();
        var mensaje = await consulta.ServiceProvider.GetRequiredService<EvaluacionDbContext>()
            .Outbox.AsNoTracking().SingleAsync(o => o.Id == caso.EventoId);
        mensaje.ProcesadoEn.Should().BeNull();
        mensaje.Intentos.Should().Be(1);
        mensaje.UltimoError.Should().Contain("Área 6 no responde");
        (await Cargar(servicios, caso.Asignada)).Estado.Should().Be(EstadoEvaluacion.Asignada,
            "la anulación se revierte junto con la transacción y se reintenta en la siguiente pasada");
    }
}
