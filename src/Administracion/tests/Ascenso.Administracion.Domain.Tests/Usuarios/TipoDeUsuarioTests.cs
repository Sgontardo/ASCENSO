using Ascenso.Administracion.Domain.Usuarios;

namespace Ascenso.Administracion.Domain.Tests.Usuarios;

public class TipoDeUsuarioTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 7, 10, 0, 0, TimeSpan.Zero);

    private static TipoDeUsuario Base(string codigo) => TipoDeUsuario.Base.Single(t => t.Codigo == codigo);

    [Fact]
    public void TiposBase_Definidos_TienenSusPermisos()
    {
        TipoDeUsuario.Base.Select(t => t.Nombre).Should().BeEquivalentTo(
            "Coordinador de programa", "Miembro del comité evaluador", "Administrador financiero", "Dirección");
        TipoDeUsuario.Base.Should().OnlyContain(t => t.EsBase && t.Permisos.Count > 0);
        Base(TipoDeUsuario.Direccion).Permisos.Should().Contain(new[] { Permisos.GestionarUsuarios, Permisos.GestionarTiposDeUsuario });
    }

    [Fact]
    public void TiposBase_ListaFijaDePermisos_CadaPermisoLoTieneAlMenosUno() =>
        Permisos.Todos.Should().OnlyContain(p => TipoDeUsuario.Base.Any(t => t.Permisos.Contains(p)));

    [Fact]
    public void FA_2_CrearUnTipoNuevo()
    {
        var tipo = TipoDeUsuario.Crear("  Asistente   de programa ", new[] { Permisos.VerificarPostulaciones }, Ahora).Valor;

        tipo.Codigo.Should().Be("AsistenteDePrograma");
        tipo.Nombre.Should().Be("Asistente de programa");
        tipo.EsBase.Should().BeFalse();
        tipo.RolDelRealm.Should().Be(TipoDeUsuario.RolPersonalInterno);
        tipo.EventosPendientes.Should().ContainSingle().Which.Should().BeOfType<TipoDeUsuarioCreado>()
            .Which.Permisos.Should().Equal(Permisos.VerificarPostulaciones);
    }

    [Fact]
    public void Crear_NombreConTildesOSignos_GeneraCodigoSinEllos() =>
        TipoDeUsuario.CodigoPara("Gestión de becas - apoyo").Should().Be("GestionDeBecasApoyo");

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("¿?")]
    public void Crear_SinNombre_SeRechaza(string nombre) =>
        TipoDeUsuario.Crear(nombre, new[] { Permisos.VerificarPostulaciones }, Ahora).Error.Should().Be(TiposDeUsuarioErrors.NombreRequerido);

    [Fact]
    public void Crear_PermisosFueraDeLaListaFija_SeRechaza()
    {
        TipoDeUsuario.Crear("Apoyo", Array.Empty<string>(), Ahora).Error.Should().Be(TiposDeUsuarioErrors.SinPermisos);
        TipoDeUsuario.Crear("Apoyo", new[] { "BorrarTodo" }, Ahora).Error.Codigo.Should().Be("Validacion.PermisoDesconocido");
    }

    [Fact]
    public void CA_76_2_EvaluarYEmitirRankingChocan()
    {
        var comite = Base(TipoDeUsuario.MiembroDelComite);

        var resultado = comite.CambiarPermisos(comite.Permisos.Append(Permisos.EmitirRanking), Ahora);

        resultado.Error.Codigo.Should().Be("TiposDeUsuario.PermisosIncompatibles");
        resultado.Error.Descripcion.Should().Contain(Permisos.EvaluarPostulaciones).And.Contain(Permisos.EmitirRanking);
        comite.Permisos.Should().NotContain(Permisos.EmitirRanking);
        comite.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void Crear_RubricasYDesembolsos_IndicaTodosLosChoques()
    {
        var resultado = TipoDeUsuario.Crear("Mixto", new[]
        {
            Permisos.ConfigurarRubrica, Permisos.ProgramarDesembolsos, Permisos.ConfirmarDesembolsos
        }, Ahora);

        resultado.Error.Descripcion.Should().Contain($"{Permisos.ConfigurarRubrica} con {Permisos.ProgramarDesembolsos}")
            .And.Contain($"{Permisos.ConfigurarRubrica} con {Permisos.ConfirmarDesembolsos}");
    }

    [Fact]
    public void CA_76_5_CambioDePermisosConLaListaAnteriorYLaNueva()
    {
        var coordinador = Base(TipoDeUsuario.Coordinador);
        var anteriores = coordinador.Permisos.ToList();

        coordinador.CambiarPermisos(anteriores.Append(Permisos.ExportarReportes), Ahora).EsExito.Should().BeTrue();

        var evento = coordinador.EventosPendientes.Should().ContainSingle().Which.Should().BeOfType<PermisosDeTipoCambiados>().Subject;
        evento.PermisosAnteriores.Should().BeEquivalentTo(anteriores);
        evento.PermisosNuevos.Should().Contain(Permisos.ExportarReportes);
        coordinador.CambiarPermisos(coordinador.Permisos, Ahora).Error.Should().Be(TiposDeUsuarioErrors.SinCambios);
    }

    [Theory]
    [InlineData(Permisos.GestionarUsuarios)]
    [InlineData(Permisos.GestionarTiposDeUsuario)]
    public void CA_76_4_ALaDireccionNoSeLeQuitanSusPermisosProtegidos(string protegido)
    {
        var direccion = Base(TipoDeUsuario.Direccion);

        direccion.CambiarPermisos(direccion.Permisos.Where(p => p != protegido), Ahora)
            .Error.Should().Be(TiposDeUsuarioErrors.PermisosProtegidosDeDireccion);
    }

    [Fact]
    public void RN_12_TodoTipoInternoExigeSegundoFactor()
    {
        TipoDeUsuario.Base.Should().OnlyContain(t => t.RequiereSegundoFactor);
        TipoDeUsuario.Crear("Apoyo", new[] { Permisos.ResponderConsultas }, Ahora).Valor.RequiereSegundoFactor.Should().BeTrue();
        typeof(TipoDeUsuario).GetProperty(nameof(TipoDeUsuario.RequiereSegundoFactor))!.CanWrite.Should().BeFalse();
    }

    [Theory]
    [InlineData("Postulante")]
    [InlineData("Becario")]
    [InlineData("Becario/a")]
    public void FA_5_PostulanteYBecarioNoSonTiposEditables(string nombre) =>
        TipoDeUsuario.Crear(nombre, new[] { Permisos.ResponderConsultas }, Ahora).Error.Should().Be(TiposDeUsuarioErrors.RolExternoNoEditable);

    [Fact]
    public void CA_76_3_UnTipoConUsuariosActivosNoSeElimina()
    {
        var tipo = TipoDeUsuario.Crear("Apoyo", new[] { Permisos.ResponderConsultas }, Ahora).Valor;

        tipo.Eliminar(3, Ahora).Error.Codigo.Should().Be("TiposDeUsuario.TipoEnUso");
        tipo.Eliminar(3, Ahora).Error.Descripcion.Should().Contain("3").And.Contain("reasígnelos");
        tipo.Eliminado.Should().BeFalse();

        tipo.Eliminar(0, Ahora).EsExito.Should().BeTrue();
        tipo.Eliminado.Should().BeTrue();
        tipo.EventosPendientes.OfType<TipoDeUsuarioEliminado>().Should().ContainSingle();
    }

    [Fact]
    public void Eliminar_TipoBase_SeRechaza() =>
        Base(TipoDeUsuario.AdministradorFinanciero).Eliminar(0, Ahora).Error.Should().Be(TiposDeUsuarioErrors.TipoBaseNoSeElimina);

    [Fact]
    public void Clasificar_TipoQueSoloEvalua_EsDeComite()
    {
        TipoDeUsuario.Crear("Evaluador invitado", new[] { Permisos.EvaluarPostulaciones }, Ahora).Valor.EsDeComite.Should().BeTrue();
        Base(TipoDeUsuario.Coordinador).EsDeComite.Should().BeFalse();
    }
}
