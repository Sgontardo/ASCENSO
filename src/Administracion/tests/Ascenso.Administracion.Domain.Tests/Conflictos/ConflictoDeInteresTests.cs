using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Conflictos;

namespace Ascenso.Administracion.Domain.Tests.Conflictos;

public class ConflictoDeInteresTests
{
    internal static readonly DateTimeOffset Ahora = new(2026, 9, 10, 14, 0, 0, TimeSpan.Zero);
    internal static readonly PersonaId Postulante = new(Guid.NewGuid());

    internal static ConflictoDeInteres Declarado(RolDelPersonal rol = RolDelPersonal.Coordinador, UsuarioId? declarante = null)
    {
        var conflicto = ConflictoDeInteres.Declarar(declarante ?? UsuarioId.Nuevo(), rol, Postulante,
            CausaDeConflicto.Parentesco, "Es mi sobrino.", origenId: null, Ahora).Valor;
        conflicto.LimpiarEventos();
        return conflicto;
    }

    [Theory]
    [InlineData(RolDelPersonal.Coordinador)]
    [InlineData(RolDelPersonal.Direccion)]
    public void HU_79_ElPersonalDeclara_YSePublicaElEventoSinLaExplicacion(RolDelPersonal rol)
    {
        var declarante = UsuarioId.Nuevo();
        var origen = Guid.NewGuid();

        var resultado = ConflictoDeInteres.Declarar(declarante, rol, Postulante, CausaDeConflicto.RelacionLaboral,
            "  Trabajamos juntos en 2024.  ", origen, Ahora);

        resultado.EsExito.Should().BeTrue();
        var conflicto = resultado.Valor;
        conflicto.Explicacion.Should().Be("Trabajamos juntos en 2024.");
        conflicto.DeclaradoEn.Should().Be(Ahora);
        conflicto.RequiereResponsableAlterno.Should().BeTrue();
        conflicto.EventosPendientes.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new ConflictoDeInteresDeclarado(conflicto.Id, declarante, rol, Postulante, CausaDeConflicto.RelacionLaboral,
                origen, Ahora),
            o => o.Excluding(e => e.EventoId));
    }

    [Fact]
    public void HU_79_UnMiembroDelComiteNoDeclaraAqui_LoHaceEnEvaluacion()
    {
        var resultado = ConflictoDeInteres.Declarar(UsuarioId.Nuevo(), RolDelPersonal.MiembroDelComite, Postulante,
            CausaDeConflicto.Otra, "Motivo.", null, Ahora);

        resultado.Error.Should().Be(Error.AccesoDenegado);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void CA_I_CI4_LaExplicacionEsObligatoria(string? explicacion)
    {
        var resultado = ConflictoDeInteres.Declarar(UsuarioId.Nuevo(), RolDelPersonal.Coordinador, Postulante,
            CausaDeConflicto.Parentesco, explicacion, null, Ahora);

        resultado.Error.Should().Be(ConflictosErrors.ExplicacionRequerida);
    }

    [Fact]
    public void CA_I_CI4_LaExplicacionAdmiteHasta500Caracteres()
    {
        var resultado = ConflictoDeInteres.Declarar(UsuarioId.Nuevo(), RolDelPersonal.Coordinador, Postulante,
            CausaDeConflicto.Parentesco, new string('x', 501), null, Ahora);

        resultado.Error.Should().Be(ConflictosErrors.ExplicacionMuyLarga);
    }

    [Fact]
    public void CA_I_CI4_LaCausaDebeSerUnaDeLaLista()
    {
        var resultado = ConflictoDeInteres.Declarar(UsuarioId.Nuevo(), RolDelPersonal.Coordinador, Postulante,
            (CausaDeConflicto)99, "Motivo.", null, Ahora);

        resultado.Error.Should().Be(ConflictosErrors.CausaInvalida);
    }

    [Fact]
    public void Declarar_SinPostulante_SeRechaza()
    {
        var resultado = ConflictoDeInteres.Declarar(UsuarioId.Nuevo(), RolDelPersonal.Coordinador, new PersonaId(Guid.Empty),
            CausaDeConflicto.Parentesco, "Motivo.", null, Ahora);

        resultado.Error.Should().Be(ConflictosErrors.PostulanteRequerido);
    }

    [Fact]
    public void HU_79_FA_5_ElConflictoDelComiteSeConsolidaConSuFechaYNoPideAlterno()
    {
        var evaluador = UsuarioId.Nuevo();
        var declaradoEn = Ahora.AddDays(-3);
        var postulacion = Guid.NewGuid();

        var conflicto = ConflictoDeInteres.ConsolidarDelComite(evaluador, Postulante, CausaDeConflicto.RelacionAcademica,
            "Fue mi tesista.", postulacion, declaradoEn).Valor;

        conflicto.RolDelDeclarante.Should().Be(RolDelPersonal.MiembroDelComite);
        conflicto.DeclaradoEn.Should().Be(declaradoEn);
        conflicto.RequiereResponsableAlterno.Should().BeFalse();
        conflicto.EventosPendientes.Should().ContainSingle().Which.Should().BeOfType<ConflictoDelComiteConsolidado>();
    }
}
