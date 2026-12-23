using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Conflictos;
using static Ascenso.Administracion.Domain.Tests.Conflictos.ConflictoDeInteresTests;

namespace Ascenso.Administracion.Domain.Tests.Conflictos;

public class ResponsableAlternoTests
{
    [Fact]
    public void HU_79_LaReasignacionNacePendienteParaElDeclarante()
    {
        var conflicto = Declarado();

        var reasignacion = ResponsableAlterno.PendientePara(conflicto, Ahora);

        reasignacion.Estado.Should().Be(EstadoDeReasignacion.PendienteDeAsignacion);
        reasignacion.ResponsableOriginalId.Should().Be(conflicto.DeclaranteId);
        reasignacion.PostulanteId.Should().Be(Postulante);
        reasignacion.AlternoId.Should().BeNull();
    }

    [Fact]
    public void Crear_ConflictoDelComite_NoGeneraReasignacion()
    {
        var conflicto = ConflictoDeInteres.ConsolidarDelComite(UsuarioId.Nuevo(), Postulante, CausaDeConflicto.Otra,
            "Motivo.", null, Ahora).Valor;

        var crear = () => ResponsableAlterno.PendientePara(conflicto, Ahora);

        crear.Should().Throw<InvalidOperationException>();
    }

    [Theory]
    [InlineData(RolDelPersonal.Coordinador)]
    [InlineData(RolDelPersonal.Direccion)]
    public void HU_79_Paso6_LaDireccionAsignaOtroCoordinadorODireccion(RolDelPersonal rolDelAlterno)
    {
        var reasignacion = ResponsableAlterno.PendientePara(Declarado(), Ahora);
        var alterno = UsuarioId.Nuevo();

        var resultado = reasignacion.Asignar(alterno, rolDelAlterno, alternoTieneConflicto: false, Ahora.AddHours(1));

        resultado.EsExito.Should().BeTrue();
        reasignacion.Estado.Should().Be(EstadoDeReasignacion.Asignado);
        reasignacion.AlternoId.Should().Be(alterno);
        reasignacion.AsignadoEn.Should().Be(Ahora.AddHours(1));
        reasignacion.EventosPendientes.Should().ContainSingle().Which.Should().BeOfType<ResponsableReasignado>()
            .Which.AlternoId.Should().Be(alterno);
    }

    [Fact]
    public void HU_79_FA_2_SiDeclaroDireccion_ElAlternoEsOtroUsuarioDeDireccion()
    {
        var reasignacion = ResponsableAlterno.PendientePara(Declarado(RolDelPersonal.Direccion), Ahora);

        var resultado = reasignacion.Asignar(UsuarioId.Nuevo(), RolDelPersonal.Coordinador, false, Ahora);

        resultado.Error.Should().Be(ConflictosErrors.AlternoDebeSerDireccion);
    }

    [Fact]
    public void Asignar_AlternoEsQuienDeclaro_SeRechaza()
    {
        var declarante = UsuarioId.Nuevo();
        var reasignacion = ResponsableAlterno.PendientePara(Declarado(declarante: declarante), Ahora);

        reasignacion.Asignar(declarante, RolDelPersonal.Coordinador, false, Ahora).Error
            .Should().Be(ConflictosErrors.AlternoEsElOriginal);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(RolDelPersonal.MiembroDelComite)]
    public void Asignar_AlternoInactivoOQueNoDecide_SeRechaza(RolDelPersonal? rol)
    {
        var reasignacion = ResponsableAlterno.PendientePara(Declarado(), Ahora);

        reasignacion.Asignar(UsuarioId.Nuevo(), rol, false, Ahora).Error.Should().Be(ConflictosErrors.AlternoNoDisponible);
    }

    [Fact]
    public void Asignar_AlternoConConflictoConElPostulante_SeRechaza()
    {
        var reasignacion = ResponsableAlterno.PendientePara(Declarado(), Ahora);

        reasignacion.Asignar(UsuarioId.Nuevo(), RolDelPersonal.Coordinador, alternoTieneConflicto: true, Ahora).Error
            .Should().Be(ConflictosErrors.AlternoConConflicto);
    }

    [Fact]
    public void Asignar_ReasignacionYaAsignada_SeRechaza()
    {
        var reasignacion = ResponsableAlterno.PendientePara(Declarado(), Ahora);
        reasignacion.Asignar(UsuarioId.Nuevo(), RolDelPersonal.Coordinador, false, Ahora);

        reasignacion.Asignar(UsuarioId.Nuevo(), RolDelPersonal.Coordinador, false, Ahora).Error
            .Should().Be(ConflictosErrors.YaAsignado);
    }
}
