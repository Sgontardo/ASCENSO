namespace Ascenso.Programas.Domain.Tests.Programas.Revisiones;

/// <summary>
/// HU-28 tarea 2.3: tabla estado × acción del patrón State (design, decisión 1; revision-estados-bitacora.spec.md).
/// </summary>
public class EstadoDelProgramaTests
{
    public enum Accion { EnviarAAprobacion, Aprobar, Devolver }

    /// <summary>(estado actual, acción, estado esperado o null si se rechaza, código de error si se rechaza)</summary>
    public static TheoryData<EstadoPrograma, Accion, EstadoPrograma?, string?> Transiciones => new()
    {
        { EstadoPrograma.EnConfiguracion,       Accion.EnviarAAprobacion, EstadoPrograma.PendienteDeAprobacion, null },
        { EstadoPrograma.EnConfiguracion,       Accion.Aprobar,           null, "Revision.NoEstaPendiente" },
        { EstadoPrograma.EnConfiguracion,       Accion.Devolver,          null, "Revision.NoEstaPendiente" },
        { EstadoPrograma.PendienteDeAprobacion, Accion.EnviarAAprobacion, null, "Configuracion.ProgramaNoEditable" },
        { EstadoPrograma.PendienteDeAprobacion, Accion.Aprobar,           EstadoPrograma.Vigente, null },
        { EstadoPrograma.PendienteDeAprobacion, Accion.Devolver,          EstadoPrograma.EnConfiguracion, null },
        { EstadoPrograma.Vigente,               Accion.EnviarAAprobacion, null, "Configuracion.ProgramaVigente" },
        { EstadoPrograma.Vigente,               Accion.Aprobar,           null, "Revision.NoEstaPendiente" },
        { EstadoPrograma.Vigente,               Accion.Devolver,          null, "Revision.NoEstaPendiente" },
    };

    [Theory]
    [MemberData(nameof(Transiciones))]
    public void Transitar_SegunEstado_RespetaLaTablaDeTransiciones(EstadoPrograma actual, Accion accion, EstadoPrograma? esperado, string? error)
    {
        var estado = EstadoDelPrograma.Desde(actual);

        var r = accion switch
        {
            Accion.EnviarAAprobacion => estado.EnviarAAprobacion(),
            Accion.Aprobar => estado.Aprobar(),
            _ => estado.Devolver()
        };

        if (esperado is not null)
        {
            r.EsExito.Should().BeTrue();
            r.Valor.Should().Be(esperado.Value);
        }
        else
        {
            r.EsFallo.Should().BeTrue();
            r.Error.Codigo.Should().Be(error);
        }
    }

    [Theory]
    [InlineData(EstadoPrograma.EnConfiguracion, true, false)]
    [InlineData(EstadoPrograma.PendienteDeAprobacion, false, false)]
    [InlineData(EstadoPrograma.Vigente, false, true)]
    public void PermisosPorEstado_EditarConfiguracion_Y_CA284_PublicarCiclos(
        EstadoPrograma actual, bool editaConfiguracion, bool publicaCiclos)
    {
        var estado = EstadoDelPrograma.Desde(actual);

        estado.Valor.Should().Be(actual);
        estado.PermiteEditarConfiguracion.Should().Be(editaConfiguracion);
        estado.PuedePublicarCiclos.Should().Be(publicaCiclos);
    }

    [Fact]
    public void Rechazo_InformaElEstadoActual()
    {
        var r = EstadoDelPrograma.Desde(EstadoPrograma.Vigente).Devolver();

        r.Error.Descripcion.Should().Contain("Vigente");
    }

    [Fact]
    public void EstadoDesconocido_LanzaExcepcion()
    {
        var accion = () => EstadoDelPrograma.Desde((EstadoPrograma)99);

        accion.Should().Throw<ArgumentOutOfRangeException>();
    }
}
