using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Usuarios;

namespace Ascenso.Administracion.Domain.Tests.Usuarios;

public class UsuarioTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 7, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid ProgramaA = Guid.NewGuid();

    internal static TipoDeUsuario Tipo(string codigo) => TipoDeUsuario.Base.Single(t => t.Codigo == codigo);
    private static Correo Correo_(string c = "ana@fundacion.test") => Correo.Crear(c).Valor;
    private static Alcance Programas(params Guid[] ids) => Alcance.Crear(TipoDeAlcance.Programas, ids).Valor;
    private static Alcance Comites(params Guid[] ids) => Alcance.Crear(TipoDeAlcance.ComitesDe, ids).Valor;

    internal static Usuario Interno(string tipo = TipoDeUsuario.Coordinador, Alcance? alcance = null) =>
        Usuario.CrearInterno(UsuarioId.Nuevo(), Correo_(), "Ana", Tipo(tipo), alcance ?? Alcance.Todos, Ahora).Valor;

    [Fact]
    public void CA_75_1_AdministradorFinancieroNuevo_QuedaActivoConSuEvento()
    {
        var usuario = Usuario.CrearInterno(UsuarioId.Nuevo(), Correo_(" Ana@Fundacion.TEST "), "Ana", Tipo(TipoDeUsuario.AdministradorFinanciero),
            Alcance.Todos, Ahora).Valor;

        usuario.Estado.Should().Be(EstadoDeUsuario.Activo);
        usuario.Correo.Valor.Should().Be("ana@fundacion.test");
        usuario.EventosPendientes.Should().ContainSingle().Which.Should().BeOfType<UsuarioInternoCreado>()
            .Which.Tipo.Should().Be(TipoDeUsuario.AdministradorFinanciero);
    }

    [Fact]
    public void TiposBase_Permisos_NoSonIncompatibles() =>
        TipoDeUsuario.Base.Should().OnlyContain(t => CatalogoDeIncompatibilidades.PrimerChoque(t.Permisos) == null);

    [Fact]
    public void FA_2_UnEvaluadorExternoSoloEsDelComite()
    {
        Usuario.CrearEvaluadorExterno(UsuarioId.Nuevo(), Correo_(), "Luis", "UCV", Tipo(TipoDeUsuario.AdministradorFinanciero),
            Comites(ProgramaA), Ahora).Error.Should().Be(UsuariosErrors.ExternoSoloDeComite);
        Usuario.CrearEvaluadorExterno(UsuarioId.Nuevo(), Correo_(), "Luis", "UCV", Tipo(TipoDeUsuario.MiembroDelComite),
            Alcance.Todos, Ahora).Error.Should().Be(UsuariosErrors.ExternoSoloDeComite);
        Usuario.CrearEvaluadorExterno(UsuarioId.Nuevo(), Correo_(), "Luis", " ", Tipo(TipoDeUsuario.MiembroDelComite),
            Comites(ProgramaA), Ahora).Error.Should().Be(UsuariosErrors.InstitucionRequerida);

        var externo = Usuario.CrearEvaluadorExterno(UsuarioId.Nuevo(), Correo_(), "Luis", "UCV", Tipo(TipoDeUsuario.MiembroDelComite),
            Comites(ProgramaA), Ahora).Valor;
        externo.Clase.Should().Be(ClaseDeUsuario.EvaluadorExterno);
        externo.Alcance.Incluye(ProgramaA).Should().BeTrue();
        externo.Alcance.Incluye(Guid.NewGuid()).Should().BeFalse();
    }

    [Fact]
    public void Crear_UsuarioInternoConAlcancePorComite_SeRechaza() =>
        Usuario.CrearInterno(UsuarioId.Nuevo(), Correo_(), "Ana", Tipo(TipoDeUsuario.Coordinador), Comites(ProgramaA), Ahora)
            .Error.Should().Be(UsuariosErrors.InternoSinAlcanceDeComite);

    [Fact]
    public void CA_75_4_CambiarAlcance_RegistraElAnteriorYElNuevo()
    {
        var programaB = Guid.NewGuid();
        var usuario = Interno(alcance: Programas(ProgramaA, programaB));
        usuario.LimpiarEventos();

        usuario.CambiarTipoYAlcance(Tipo(TipoDeUsuario.Coordinador), Programas(programaB), Ahora).EsExito.Should().BeTrue();

        usuario.Alcance.Incluye(ProgramaA).Should().BeFalse();
        var evento = usuario.EventosPendientes.Should().ContainSingle().Which.Should().BeOfType<PermisosDeUsuarioCambiados>().Subject;
        evento.ProgramasAnteriores.Should().BeEquivalentTo(new[] { ProgramaA, programaB });
        evento.ProgramasNuevos.Should().Equal(programaB);
        usuario.CambiarTipoYAlcance(Tipo(TipoDeUsuario.Coordinador), Programas(programaB), Ahora).Error.Should().Be(UsuariosErrors.SinCambios);
    }

    [Fact]
    public void FA_4_YFA_7_DesactivarConMotivoYReactivarConservaLosDatos()
    {
        var usuario = Interno();
        usuario.Desactivar(" ", Ahora).Error.Should().Be(UsuariosErrors.MotivoRequerido);

        usuario.Desactivar("fin de contrato", Ahora).EsExito.Should().BeTrue();
        usuario.Estado.Should().Be(EstadoDeUsuario.Desactivado);
        usuario.EventosPendientes.OfType<UsuarioDesactivado>().Single().Motivo.Should().Be("fin de contrato");
        usuario.Desactivar("otra vez", Ahora).Error.Should().Be(UsuariosErrors.YaDesactivado);
        usuario.CambiarTipoYAlcance(Tipo(TipoDeUsuario.Direccion), Alcance.Todos, Ahora).Error.Should().Be(UsuariosErrors.UsuarioDesactivado);

        usuario.Reactivar(Ahora).EsExito.Should().BeTrue();
        usuario.Estado.Should().Be(EstadoDeUsuario.Activo);
        usuario.Tipo.Should().Be(TipoDeUsuario.Coordinador);
        usuario.EventosPendientes.OfType<UsuarioReactivado>().Should().ContainSingle();
    }

    [Fact]
    public void HU_76_FA_3_ReactivarConOtroTipoCuandoElSuyoFueEliminado()
    {
        var usuario = Interno();
        usuario.Desactivar("licencia", Ahora);
        var asistente = TipoDeUsuario.Crear("Asistente de programa", new[] { Permisos.VerificarPostulaciones }, Ahora).Valor;

        usuario.Reactivar(Ahora, asistente).EsExito.Should().BeTrue();

        usuario.Tipo.Should().Be("AsistenteDePrograma");
        usuario.EventosPendientes.OfType<PermisosDeUsuarioCambiados>().Single().TipoAnterior.Should().Be(TipoDeUsuario.Coordinador);
        usuario.EventosPendientes.OfType<UsuarioReactivado>().Single().Tipo.Should().Be("AsistenteDePrograma");
    }

    [Fact]
    public void FA_6_RestablecerElSegundoFactor()
    {
        var usuario = Interno();
        usuario.RestablecerSegundoFactor(Ahora).EsExito.Should().BeTrue();
        usuario.EventosPendientes.OfType<SegundoFactorRestablecido>().Should().ContainSingle();
    }

    [Fact]
    public void HU_74_LoQueOcurreEnKeycloakQuedaEnLaBitacoraDelUsuario()
    {
        var usuario = Interno();
        usuario.LimpiarEventos();
        usuario.RegistrarSegundoFactorConfigurado(Ahora);
        usuario.RegistrarSesionConDosPasos(Ahora);
        usuario.RegistrarVerificacionEnDosPasosFallida(5, Ahora.AddMinutes(15), Ahora);

        usuario.EventosPendientes.Select(e => e.GetType()).Should().Equal(
            typeof(SegundoFactorConfigurado), typeof(SesionIniciadaConDosPasos), typeof(VerificacionEnDosPasosFallida));
        usuario.EventosPendientes.OfType<VerificacionEnDosPasosFallida>().Single().BloqueadaHasta.Should().Be(Ahora.AddMinutes(15));
    }

    [Fact]
    public void CA_75_6_ElUsuarioNoTieneMetodoParaBorrarse() =>
        typeof(Usuario).GetMethods().Select(m => m.Name).Should()
            .NotContain(n => n.Contains("Borrar") || n.Contains("Eliminar"));

    [Theory]
    [InlineData("no-es-correo")]
    [InlineData("")]
    public void Crear_CorreoInvalido_SeRechaza(string correo) => Correo.Crear(correo).Error.Should().Be(UsuariosErrors.CorreoInvalido);
}
