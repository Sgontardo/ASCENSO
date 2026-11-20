using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Infrastructure.Persistencia;
using Ascenso.Evaluacion.Integration.Tests.Apoyo;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Evaluacion.Integration.Tests.Persistencia;

using Evaluacion = Ascenso.Evaluacion.Domain.Evaluaciones.Evaluacion;

[Collection(ColeccionBaseDeDatos.Nombre)]
public class RepositoriosYLecturaTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 18, 10, 0, 0, TimeSpan.Zero);
    private readonly BaseDeDatosFixture _bd;

    public RepositoriosYLecturaTests(BaseDeDatosFixture bd) => _bd = bd;

    private static async Task Confirmar(IServiceProvider sp)
    {
        var unidad = sp.GetRequiredService<IUnidadDeTrabajo>();
        await using var transaccion = await unidad.IniciarTransaccionAsync();
        await unidad.ConfirmarAsync();
        await transaccion.CompletarAsync();
    }

    private async Task<(ProgramaId Programa, MiembroCandidato Ana, MiembroCandidato Luis)> ComiteGuardado()
    {
        var programa = ProgramaId.Nuevo();
        var ana = new MiembroCandidato(UsuarioId.Nuevo(), "Ana Pérez", TipoDeMiembro.Interno);
        var luis = new MiembroCandidato(UsuarioId.Nuevo(), "Luis Gómez", TipoDeMiembro.Externo);

        await using var servicios = _bd.CrearServicios();
        await using var alcance = servicios.ComoCoordinador(programa);
        var comite = ComiteEvaluador.Conformar(programa);
        comite.AgregarMiembro(ana, Ahora);
        comite.AgregarMiembro(luis, Ahora);
        comite.DesignarJefatura(ana.UsuarioId, Ahora);
        alcance.ServiceProvider.GetRequiredService<IComiteEvaluadorRepository>().Agregar(comite);
        await Confirmar(alcance.ServiceProvider);
        return (programa, ana, luis);
    }

    [Fact]
    public async Task ElComite_SeGuardaYSeRecupera_Completo()
    {
        var (programa, ana, luis) = await ComiteGuardado();

        await using var servicios = _bd.CrearServicios();
        await using var alcance = servicios.ComoCoordinador(programa);
        var comite = await alcance.ServiceProvider.GetRequiredService<IComiteEvaluadorRepository>()
            .ObtenerDelPrograma(programa);

        comite.Should().NotBeNull();
        comite!.JefaturaId.Should().Be(ana.UsuarioId);
        comite.Miembros.Should().HaveCount(2);
        comite.Miembros.Single(m => m.UsuarioId == luis.UsuarioId).Tipo.Should().Be(TipoDeMiembro.Externo);
        comite.Miembros.Should().OnlyContain(m => m.EstaActivo && m.IncorporadoEn == Ahora);
        comite.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public async Task UnCambioSoloEnUnMiembro_TambienSeGuarda()
    {
        var (programa, ana, _) = await ComiteGuardado();

        await using (var servicios = _bd.CrearServicios())
        await using (var alcance = servicios.ComoCoordinador(programa))
        {
            var comite = await alcance.ServiceProvider.GetRequiredService<IComiteEvaluadorRepository>().ObtenerDelPrograma(programa);
            comite!.DesactivarMiembro(ana.UsuarioId, Ahora.AddDays(1));
            await Confirmar(alcance.ServiceProvider);
        }

        await using var lectura = _bd.CrearServicios();
        await using var otro = lectura.ComoCoordinador(programa);
        var recargado = await otro.ServiceProvider.GetRequiredService<IComiteEvaluadorRepository>().ObtenerDelPrograma(programa);
        recargado!.EsMiembroActivo(ana.UsuarioId).Should().BeFalse();
        recargado.JefaturaId.Should().BeNull();
    }

    [Fact]
    public async Task DosGuardadosConcurrentes_DelMismoComite_ProducenConflictoDeConcurrencia()
    {
        var (programa, ana, luis) = await ComiteGuardado();
        await using var servicios = _bd.CrearServicios();
        await using var alcanceA = servicios.ComoCoordinador(programa);
        await using var alcanceB = servicios.ComoCoordinador(programa);
        var comiteA = await alcanceA.ServiceProvider.GetRequiredService<IComiteEvaluadorRepository>().ObtenerDelPrograma(programa);
        var comiteB = await alcanceB.ServiceProvider.GetRequiredService<IComiteEvaluadorRepository>().ObtenerDelPrograma(programa);

        comiteA!.DesignarJefatura(luis.UsuarioId, Ahora);
        await Confirmar(alcanceA.ServiceProvider);

        comiteB!.DesactivarMiembro(ana.UsuarioId, Ahora); // solo cambia un miembro, igual debe chocar con la versión
        var segundo = () => Confirmar(alcanceB.ServiceProvider);

        await segundo.Should().ThrowAsync<ConflictoDeConcurrenciaException>();
    }

    [Fact]
    public async Task RD_39_PendientesDelMiembro_SoloAsignadasYEnBorradorDelPrograma()
    {
        var programaA = ProgramaId.Nuevo();
        var programaB = ProgramaId.Nuevo();
        var miembro = UsuarioId.Nuevo();
        Evaluacion Nueva(ProgramaId programa, EstadoEvaluacion estado) => Evaluacion.Restaurar(
            EvaluacionId.Nuevo(), CicloId.Nuevo(), programa, PostulacionId.Nuevo(), miembro, estado);

        await using var servicios = _bd.CrearServicios();
        await using (var alcance = servicios.ComoCoordinador(programaA))
        {
            var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
            db.Evaluaciones.AddRange(
                Nueva(programaA, EstadoEvaluacion.Asignada), Nueva(programaA, EstadoEvaluacion.EnBorrador),
                Nueva(programaA, EstadoEvaluacion.Enviada), Nueva(programaA, EstadoEvaluacion.Anulada),
                Nueva(programaB, EstadoEvaluacion.Asignada));
            await db.SaveChangesAsync();
        }

        await using var consulta = servicios.ComoCoordinador(programaA);
        var pendientes = await consulta.ServiceProvider.GetRequiredService<IEvaluacionRepository>()
            .ObtenerPendientesDelMiembro(miembro, programaA);

        pendientes.Should().HaveCount(2);
        pendientes.Select(e => e.Estado).Should().BeEquivalentTo(new[] { EstadoEvaluacion.Asignada, EstadoEvaluacion.EnBorrador });
        pendientes.Should().OnlyContain(e => e.ProgramaId == programaA);
    }

    [Fact]
    public async Task Lectura_DelComite_ActivosPrimero_ConLaJefaturaMarcada()
    {
        var (programa, ana, luis) = await ComiteGuardado();
        await using (var servicios = _bd.CrearServicios())
        await using (var alcance = servicios.ComoCoordinador(programa))
        {
            var comite = await alcance.ServiceProvider.GetRequiredService<IComiteEvaluadorRepository>().ObtenerDelPrograma(programa);
            comite!.DesactivarMiembro(luis.UsuarioId, Ahora);
            await Confirmar(alcance.ServiceProvider);
        }

        await using var lectura = _bd.CrearServicios();
        await using var otro = lectura.ComoCoordinador(programa);
        var dto = await otro.ServiceProvider.GetRequiredService<ILecturaDelComite>().ObtenerComite(programa);

        dto!.Miembros.Select(m => m.Nombre).Should().ContainInOrder("Ana Pérez", "Luis Gómez");
        dto.Miembros[0].Should().BeEquivalentTo(new { Activo = true, EsJefatura = true, Tipo = "Interno" });
        dto.Miembros[1].Should().BeEquivalentTo(new { Activo = false, EsJefatura = false, Tipo = "Externo" });
        dto.CumpleMinimoDeMiembros.Should().BeFalse();
    }

    [Fact]
    public async Task Lectura_DeUnProgramaSinComite_DevuelveNull()
    {
        await using var servicios = _bd.CrearServicios();
        await using var alcance = servicios.ComoCoordinador();

        var dto = await alcance.ServiceProvider.GetRequiredService<ILecturaDelComite>().ObtenerComite(ProgramaId.Nuevo());

        dto.Should().BeNull();
    }
}
