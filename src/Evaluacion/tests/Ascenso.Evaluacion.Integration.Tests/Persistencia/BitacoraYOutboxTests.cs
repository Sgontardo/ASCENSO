using Ascenso.Evaluacion.Application.Comites.AgregarMiembros;
using Ascenso.Evaluacion.Application.Comites.DesignarJefatura;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Infrastructure.Contexto;
using Ascenso.Evaluacion.Infrastructure.Persistencia;
using Ascenso.Evaluacion.Integration.Tests.Apoyo;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Ascenso.Evaluacion.Integration.Tests.Persistencia;

/// <summary>
/// Requisito "Bitácora de los cambios del comité" (RN-03, RF-35, D-A2-03): la bitácora se escribe en la misma
/// transacción que el cambio, no se puede editar, y un cambio rechazado no deja rastro.
/// </summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public class BitacoraYOutboxTests
{
    private readonly BaseDeDatosFixture _bd;

    public BitacoraYOutboxTests(BaseDeDatosFixture bd) => _bd = bd;

    private async Task<List<RegistroDeBitacora>> BitacoraDe(ServiceProvider servicios, ProgramaId programa)
    {
        await using var alcance = servicios.CreateAsyncScope();
        return await alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>()
            .Bitacora.AsNoTracking().Where(b => b.ProgramaId == programa.Valor).ToListAsync();
    }

    private async Task<List<MensajeDeOutbox>> OutboxDe(ServiceProvider servicios, IEnumerable<Guid> eventos)
    {
        await using var alcance = servicios.CreateAsyncScope();
        var ids = eventos.ToList();
        return await alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>()
            .Outbox.AsNoTracking().Where(o => ids.Contains(o.Id)).ToListAsync();
    }

    [Fact]
    public async Task ComandoExitoso_DejaSuBitacora_ConActorProgramaMiembroYFecha_YSuMensajeEnOutbox()
    {
        var programa = ProgramaId.Nuevo();
        var ana = _bd.Candidato("Ana Pérez", TipoDeMiembro.Interno);
        await using var servicios = _bd.CrearServicios();

        UsuarioId coordinador;
        await using (var alcance = servicios.ComoCoordinador(programa))
        {
            coordinador = alcance.ServiceProvider.GetRequiredService<ContextoDeEjecucion>().Id;
            var resultado = await alcance.ServiceProvider.GetRequiredService<ISender>()
                .Send(new AgregarMiembrosAlComite(programa.Valor, new[] { ana.UsuarioId.Valor }));
            resultado.EsExito.Should().BeTrue();
        }

        var bitacora = await BitacoraDe(servicios, programa);
        var registro = bitacora.Should().ContainSingle().Subject;
        registro.Evento.Should().Be(nameof(MiembroAgregadoAlComite));
        registro.Agregado.Should().Be(nameof(ComiteEvaluador));
        registro.ActorId.Should().Be(coordinador.Valor);
        registro.ActorRol.Should().Be("Coordinador");
        registro.Datos.Should().Contain(ana.UsuarioId.Valor.ToString());
        registro.OcurridoEn.Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(1));
        registro.Correlacion.Should().NotBeNullOrWhiteSpace();

        var outbox = await OutboxDe(servicios, new[] { registro.EventoId });
        outbox.Should().ContainSingle().Which.ProcesadoEn.Should().BeNull();
    }

    [Fact]
    public async Task ComandoRechazado_NoDejaBitacoraNiOutbox()
    {
        var programa = ProgramaId.Nuevo();
        var ana = _bd.Candidato("Ana Pérez", TipoDeMiembro.Interno);
        await using var servicios = _bd.CrearServicios();
        await using (var alcance = servicios.ComoCoordinador(programa))
            await alcance.ServiceProvider.GetRequiredService<ISender>()
                .Send(new AgregarMiembrosAlComite(programa.Valor, new[] { ana.UsuarioId.Valor }));
        var antes = await BitacoraDe(servicios, programa);

        await using (var alcance = servicios.ComoCoordinador(programa))
        {
            var resultado = await alcance.ServiceProvider.GetRequiredService<ISender>()
                .Send(new DesignarJefaturaDelComite(programa.Valor, Guid.NewGuid()));
            resultado.Error.Should().Be(ComiteErrors.MiembroNoActivo);
        }

        var despues = await BitacoraDe(servicios, programa);
        despues.Should().HaveCount(antes.Count);
        despues.Should().NotContain(b => b.Evento == nameof(JefaturaDelComiteDesignada));
    }

    [Fact]
    public async Task SiFallaLaBitacora_ElCambioDelComiteNoSeConfirma()
    {
        var programa = ProgramaId.Nuevo();
        var ana = _bd.Candidato("Ana Pérez", TipoDeMiembro.Interno);
        await using var servicios = _bd.CrearServicios();

        await using (var alcance = servicios.CreateAsyncScope())
        {
            // Un actor sin rol viola la restricción NOT NULL de bitacora.actor_rol: la inserción en bitácora falla.
            alcance.ServiceProvider.GetRequiredService<ContextoDeEjecucion>()
                .EstablecerUsuario(UsuarioId.Nuevo(), rol: null!, new[] { programa }, tiene2FA: true);

            var accion = () => alcance.ServiceProvider.GetRequiredService<ISender>()
                .Send(new AgregarMiembrosAlComite(programa.Valor, new[] { ana.UsuarioId.Valor }));

            await accion.Should().ThrowAsync<DbUpdateException>();
        }

        await using var consulta = servicios.CreateAsyncScope();
        var db = consulta.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
        (await db.Comites.AnyAsync(c => c.ProgramaId == programa)).Should().BeFalse();
        (await BitacoraDe(servicios, programa)).Should().BeEmpty();
    }

    [Fact]
    public async Task LaBitacora_NoSePuedeModificarNiEliminar()
    {
        var programa = ProgramaId.Nuevo();
        var ana = _bd.Candidato("Ana Pérez", TipoDeMiembro.Interno);
        await using var servicios = _bd.CrearServicios();
        await using (var alcance = servicios.ComoCoordinador(programa))
            await alcance.ServiceProvider.GetRequiredService<ISender>()
                .Send(new AgregarMiembrosAlComite(programa.Valor, new[] { ana.UsuarioId.Valor }));

        await using var consulta = servicios.CreateAsyncScope();
        var db = consulta.ServiceProvider.GetRequiredService<EvaluacionDbContext>();

        var modificar = () => db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE evaluacion.bitacora SET actor_rol = 'Otro' WHERE programa_id = {programa.Valor}");
        var eliminar = () => db.Database.ExecuteSqlInterpolatedAsync(
            $"DELETE FROM evaluacion.bitacora WHERE programa_id = {programa.Valor}");

        (await modificar.Should().ThrowAsync<PostgresException>()).Which.MessageText.Should().Contain("solo inserción");
        await eliminar.Should().ThrowAsync<PostgresException>();
        (await BitacoraDe(servicios, programa)).Should().ContainSingle().Which.ActorRol.Should().Be("Coordinador");
    }
}
