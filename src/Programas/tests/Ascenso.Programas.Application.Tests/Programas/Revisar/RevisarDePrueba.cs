using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Programas.Configurar;
using MediatR;
using static Ascenso.Programas.Application.Tests.Programas.Configurar.ConfigurarDePrueba;

namespace Ascenso.Programas.Application.Tests.Programas.Revisar;

/// <summary>Datos de prueba de la HU-28: programas en cada estado y usuarios de la Dirección.</summary>
internal static class RevisarDePrueba
{
    public static readonly Guid DireccionId = Guid.NewGuid();
    public static readonly DateTimeOffset Despues = Ahora.AddDays(3);

    /// <summary>Programa configurado completo y enviado: Pendiente de aprobación (sin eventos pendientes).</summary>
    public static async Task<ProgramaDeBeca> ProgramaPendienteAsync(DateTimeOffset? enviadoEn = null)
    {
        var programa = Programa();
        var repo = Substitute.For<IProgramaRepository>();
        repo.ObtenerPorIdAsync(programa.Id, Arg.Any<CancellationToken>()).Returns(programa);
        var universidades = Substitute.For<IUniversidadesElegiblesReader>();
        universidades.ObtenerAsync(Arg.Any<CancellationToken>()).Returns(Catalogo());

        await new GuardarConfiguracionDelProgramaHandler(repo, universidades, Coordinador(), Reloj(), Substitute.For<IPublisher>())
            .Handle(GuardarCompleto(programa.Id), CancellationToken.None);
        programa.EnviarAAprobacion(CoordinadorId, enviadoEn ?? Ahora).EsExito.Should().BeTrue();
        programa.LimpiarEventos();
        return programa;
    }

    public static IUsuarioActual Usuario(string tipo, bool con2FA = true, Guid? id = null)
    {
        var actual = Substitute.For<IUsuarioActual>();
        actual.Rol.Returns(tipo);
        actual.Tiene2FA.Returns(con2FA);
        actual.UsuarioId.Returns(id ?? Guid.NewGuid());
        return actual;
    }

    public static IUsuarioActual Direccion() => Usuario(TiposDeUsuario.Direccion, id: DireccionId);

    public static IReloj RelojDespues()
    {
        var reloj = Substitute.For<IReloj>();
        reloj.Ahora.Returns(Despues);
        return reloj;
    }

    public static IProgramaRepository RepositorioCon(params ProgramaDeBeca[] programas)
    {
        var repo = Substitute.For<IProgramaRepository>();
        foreach (var p in programas)
            repo.ObtenerPorIdAsync(p.Id, Arg.Any<CancellationToken>()).Returns(p);
        return repo;
    }
}
