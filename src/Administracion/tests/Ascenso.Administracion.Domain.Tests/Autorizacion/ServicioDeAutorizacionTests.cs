using Ascenso.Administracion.Domain.Autorizacion;
using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Usuarios;

namespace Ascenso.Administracion.Domain.Tests.Autorizacion;

public class ServicioDeAutorizacionTests
{
    private static readonly Guid ProgramaA = Guid.NewGuid();
    private static readonly Guid ProgramaB = Guid.NewGuid();
    private static readonly Guid Postulante = Guid.NewGuid();

    private static ContextoDeAutorizacion Interno(string tipo, bool activo = true, TipoDeAlcance alcance = TipoDeAlcance.Programas,
        Guid[]? programas = null, Guid[]? conflictos = null, Guid[]? alterno = null) =>
        new(Guid.NewGuid(), ClaseDeSujeto.Interno, activo, tipo, TipoDeUsuario.Base.Single(t => t.Codigo == tipo).Permisos, alcance,
            (programas ?? new[] { ProgramaA }).ToHashSet(), (conflictos ?? Array.Empty<Guid>()).ToHashSet(),
            (alterno ?? Array.Empty<Guid>()).ToHashSet());

    private static ContextoDeAutorizacion Becario(Guid id) => new(id, ClaseDeSujeto.Becario, true, null, new HashSet<string>(),
        TipoDeAlcance.Programas, new HashSet<Guid>(), new HashSet<Guid>(), new HashSet<Guid>());

    [Fact]
    public void OperacionPermitida_ConPermisoYAlcance()
    {
        var decision = ServicioDeAutorizacion.Autorizar(Interno(TipoDeUsuario.Coordinador), true, Permisos.VerificarPostulaciones,
            new RecursoProtegido(ProgramaA));

        decision.Permitido.Should().BeTrue();
        decision.VerDatosSensibles.Should().BeTrue();
    }

    [Fact]
    public void CA_77_2_UnMiembroDelComiteNoConfirmaDesembolsos() =>
        ServicioDeAutorizacion.Autorizar(Interno(TipoDeUsuario.MiembroDelComite), true, Permisos.ConfirmarDesembolsos, null)
            .Motivo.Should().Be(MotivoDeDenegacion.SinPermiso);

    [Fact]
    public void FA_2_ElAdministradorFinancieroNoRevocaBecas() =>
        ServicioDeAutorizacion.Autorizar(Interno(TipoDeUsuario.AdministradorFinanciero), true, Permisos.RevocarBecas, null)
            .Should().Be(Decision.Denegar(MotivoDeDenegacion.SinPermiso));

    [Fact]
    public void CA_77_8_ElAdministradorFinancieroNoTocaRubricas() =>
        ServicioDeAutorizacion.Autorizar(Interno(TipoDeUsuario.AdministradorFinanciero), true, Permisos.ConfigurarRubrica, null)
            .Permitido.Should().BeFalse();

    [Fact]
    public void RN_12_SinSegundoFactorElPersonalNoEntra() =>
        ServicioDeAutorizacion.Autorizar(Interno(TipoDeUsuario.Coordinador), false, Permisos.VerificarPostulaciones, null)
            .Motivo.Should().Be(MotivoDeDenegacion.SegundoFactorRequerido);

    [Fact]
    public void Autorizar_UsuarioDesactivado_NoEntra() =>
        ServicioDeAutorizacion.Autorizar(Interno(TipoDeUsuario.Coordinador, activo: false), true, Permisos.VerificarPostulaciones, null)
            .Motivo.Should().Be(MotivoDeDenegacion.UsuarioInactivo);

    [Fact]
    public void CA_77_4_FueraDeAlcanceSeDeniegaIgualQueSinPermiso()
    {
        var fuera = ServicioDeAutorizacion.Autorizar(Interno(TipoDeUsuario.Coordinador), true, Permisos.VerificarPostulaciones,
            new RecursoProtegido(ProgramaB));

        fuera.Motivo.Should().Be(MotivoDeDenegacion.FueraDeAlcance);
        Decision.MensajeUniforme.Should().Be("No tiene permiso para esta operación.");
    }

    [Fact]
    public void Autorizar_AlcanceATodosLosProgramas_EntraACualquierPrograma() =>
        ServicioDeAutorizacion.Autorizar(Interno(TipoDeUsuario.Coordinador, alcance: TipoDeAlcance.Todos), true,
            Permisos.VerificarPostulaciones, new RecursoProtegido(ProgramaB)).Permitido.Should().BeTrue();

    [Fact]
    public void Autorizar_ResponsableAlternoFueraDeSuAlcance_Entra() =>
        ServicioDeAutorizacion.Autorizar(Interno(TipoDeUsuario.Coordinador, alterno: new[] { Postulante }), true,
            Permisos.VerificarPostulaciones, new RecursoProtegido(ProgramaB, Postulante)).Permitido.Should().BeTrue();

    [Fact]
    public void CA_77_6_ConConflictoDeclaradoLaPostulacionQuedaFuera() =>
        ServicioDeAutorizacion.Autorizar(Interno(TipoDeUsuario.Coordinador, conflictos: new[] { Postulante }), true,
            Permisos.VerificarPostulaciones, new RecursoProtegido(ProgramaA, Postulante)).Motivo.Should().Be(MotivoDeDenegacion.ConflictoDeInteres);

    [Fact]
    public void CA_77_1_UnBecarioSoloVeLoSuyo()
    {
        var becario = Guid.NewGuid();

        ServicioDeAutorizacion.Autorizar(Becario(becario), false, null, new RecursoProtegido(PropietarioId: Guid.NewGuid()))
            .Motivo.Should().Be(MotivoDeDenegacion.DatoAjeno);
        ServicioDeAutorizacion.Autorizar(Becario(becario), false, null, new RecursoProtegido(PropietarioId: becario))
            .Permitido.Should().BeTrue();
    }

    [Fact]
    public void CA_77_3_SinPermisoDeVerDatosSocioeconomicosNoSeEntregan()
    {
        var finanzas = Interno(TipoDeUsuario.AdministradorFinanciero, alcance: TipoDeAlcance.Todos);

        var decision = ServicioDeAutorizacion.Autorizar(finanzas, true, Permisos.ExportarReportes, new RecursoProtegido(ProgramaA));

        decision.Permitido.Should().BeTrue();
        decision.VerDatosSensibles.Should().BeFalse();
    }

    [Fact]
    public void Autorizar_UsuarioNoReconocido_NoEntra() =>
        ServicioDeAutorizacion.Autorizar(ContextoDeAutorizacion.SinAcceso(Guid.NewGuid()), true, Permisos.ExportarReportes, null)
            .Permitido.Should().BeFalse();
}

public class AccesoDenegadoRegistradoTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 7, 10, 0, 0, TimeSpan.Zero);

    private static AccesoDenegadoRegistrado Registrar(int previos, bool alerta) => AccesoDenegadoRegistrado.Registrar(
        UsuarioId.Nuevo(), Permisos.RevocarBecas, MotivoDeDenegacion.SinPermiso, "Desembolsos", null, null, previos, alerta, Ahora).Valor;

    [Fact]
    public void FA_2_SeRegistraAccesoDenegado() =>
        Registrar(0, false).EventosPendientes.Should().ContainSingle().Which.Should().BeOfType<AccesoDenegado>()
            .Which.Motivo.Should().Be(MotivoDeDenegacion.SinPermiso);

    [Fact]
    public void CA_77_5_ElDecimoEnDiezMinutosAvisaALaDireccion()
    {
        Registrar(8, false).EventosPendientes.OfType<AccesosDenegadosRepetidos>().Should().BeEmpty();

        var decimo = Registrar(9, false);
        decimo.DisparoAlerta.Should().BeTrue();
        decimo.EventosPendientes.OfType<AccesosDenegadosRepetidos>().Single().Cantidad.Should().Be(10);
    }

    [Fact]
    public void Autorizar_IntentosRepetidos_AvisaUnaSolaVezPorVentana() =>
        Registrar(14, true).EventosPendientes.OfType<AccesosDenegadosRepetidos>().Should().BeEmpty();

    [Fact]
    public void Autorizar_SinUsuarioUOperacion_SeRechaza()
    {
        AccesoDenegadoRegistrado.Registrar(default, "X", MotivoDeDenegacion.SinPermiso, "Y", null, null, 0, false, Ahora)
            .Error.Should().Be(AutorizacionErrors.UsuarioRequerido);
        AccesoDenegadoRegistrado.Registrar(UsuarioId.Nuevo(), " ", MotivoDeDenegacion.SinPermiso, "Y", null, null, 0, false, Ahora)
            .Error.Should().Be(AutorizacionErrors.OperacionRequerida);
    }
}
