using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Application.Postulantes.Consultas;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Postulantes;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.Postulantes;

/// <summary>
/// Confidencialidad de los datos socioeconómicos (CA-01.5, RD-103) y proyección CA-77.3: el perfil solo incluye
/// ingreso familiar e integrantes al dueño o a personal activo con VerDatosSocioeconomicos y alcance sobre una
/// postulación enviada del programa.
/// </summary>
public sealed class ObtenerPerfilTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 3, 1, 12, 0, 0, TimeSpan.Zero);

    private static Postulante CrearPostulante() => Postulante.Registrar(
        CuentaId.Crear("sub-dueno").Valor,
        new DatosPerfilPostulante(
            Identificacion.Crear("V", "12345678").Valor,
            DatosDeContacto.Crear("ana@correo.com", "04121234567", "Calle 1").Valor,
            DatosAcademicos.Crear(
                new UniversidadId(Guid.NewGuid()),
                new CarreraId(Guid.NewGuid()),
                "2026-I",
                CondicionAcademica.Matriculado).Valor,
            DatosSocioeconomicos.Crear(750m, 4).Valor),
        Ahora).Valor;

    [Fact]
    public async Task Dueno_ve_datos_socioeconomicos_RD103()
    {
        var postulante = CrearPostulante();
        var usuario = Substitute.For<IContextoDeUsuario>();
        usuario.CuentaId.Returns("sub-dueno");
        var autorizacion = Substitute.For<IAutorizacion>();
        var repo = Substitute.For<IRepositorioDePostulantes>();
        repo.ObtenerPorIdAsync(postulante.Id, Arg.Any<CancellationToken>()).Returns(postulante);

        var handler = new ObtenerPerfilPostulanteQueryHandler(usuario, repo, autorizacion);
        var resultado = await handler.Handle(new ObtenerPerfilPostulanteQuery(postulante.Id.Valor), CancellationToken.None);

        resultado.EsExitoso.Should().BeTrue();
        resultado.Valor.IngresoFamiliar.Should().Be(750m);
        resultado.Valor.Integrantes.Should().Be(4);
        await autorizacion.DidNotReceiveWithAnyArgs().ObtenerAsync(default, default!, default);
    }

    [Fact]
    public async Task Coordinador_responsable_ve_datos_socioeconomicos_RD103()
    {
        var postulante = CrearPostulante();
        var programaId = Guid.NewGuid();
        var usuario = Substitute.For<IContextoDeUsuario>();
        usuario.CuentaId.Returns(Guid.NewGuid().ToString());
        usuario.EsCoordinador.Returns(true);
        usuario.ProgramasAutorizados.Returns(new[] { programaId });
        var autorizacion = Autorizacion(true, new[] { PermisosDePostulaciones.VerDatosSocioeconomicos }, false, programaId);

        var repo = Substitute.For<IRepositorioDePostulantes>();
        repo.ObtenerPorIdAsync(postulante.Id, Arg.Any<CancellationToken>()).Returns(postulante);
        repo.TienePostulacionEnviadaEnProgramasAsync(postulante.Id, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var handler = new ObtenerPerfilPostulanteQueryHandler(usuario, repo, autorizacion);
        var resultado = await handler.Handle(new ObtenerPerfilPostulanteQuery(postulante.Id.Valor), CancellationToken.None);

        resultado.EsExitoso.Should().BeTrue();
        resultado.Valor.IngresoFamiliar.Should().Be(750m);
        resultado.Valor.Integrantes.Should().Be(4);
    }

    [Fact]
    public async Task Coordinador_ajeno_no_ve_datos_socioeconomicos_CA01_5()
    {
        var postulante = CrearPostulante();
        var programaId = Guid.NewGuid();
        var usuario = Substitute.For<IContextoDeUsuario>();
        usuario.CuentaId.Returns(Guid.NewGuid().ToString());
        usuario.EsCoordinador.Returns(true);
        usuario.ProgramasAutorizados.Returns(new[] { programaId });
        var autorizacion = Autorizacion(true, new[] { PermisosDePostulaciones.VerDatosSocioeconomicos }, false, programaId);

        var repo = Substitute.For<IRepositorioDePostulantes>();
        repo.ObtenerPorIdAsync(postulante.Id, Arg.Any<CancellationToken>()).Returns(postulante);
        repo.TienePostulacionEnviadaEnProgramasAsync(postulante.Id, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(false);

        var handler = new ObtenerPerfilPostulanteQueryHandler(usuario, repo, autorizacion);
        var resultado = await handler.Handle(new ObtenerPerfilPostulanteQuery(postulante.Id.Valor), CancellationToken.None);

        resultado.EsExitoso.Should().BeTrue();
        resultado.Valor.IngresoFamiliar.Should().BeNull();
        resultado.Valor.Integrantes.Should().BeNull();
    }

    [Fact]
    public async Task Personal_sin_VerDatosSocioeconomicos_no_ve_los_campos_CA77_3()
    {
        var postulante = CrearPostulante();
        var programaId = Guid.NewGuid();
        var usuario = Substitute.For<IContextoDeUsuario>();
        usuario.CuentaId.Returns(Guid.NewGuid().ToString());
        var repo = Substitute.For<IRepositorioDePostulantes>();
        repo.ObtenerPorIdAsync(postulante.Id, Arg.Any<CancellationToken>()).Returns(postulante);
        var autorizacion = Autorizacion(true, Array.Empty<string>(), true);

        var handler = new ObtenerPerfilPostulanteQueryHandler(usuario, repo, autorizacion);
        var resultado = await handler.Handle(new ObtenerPerfilPostulanteQuery(postulante.Id.Valor), CancellationToken.None);

        resultado.EsExitoso.Should().BeTrue();
        resultado.Valor.IngresoFamiliar.Should().BeNull();
        resultado.Valor.Integrantes.Should().BeNull();
    }

    [Fact]
    public async Task Consulta_PerfilDirectoDelComite_OcultaSocioeconomicosAunqueTengaPrograma()
    {
        var postulante = CrearPostulante();
        var programaId = Guid.NewGuid();
        var usuario = Substitute.For<IContextoDeUsuario>();
        usuario.CuentaId.Returns(Guid.NewGuid().ToString());
        usuario.Roles.Returns(new[] { "MiembroDelComite" });
        var repo = Substitute.For<IRepositorioDePostulantes>();
        repo.ObtenerPorIdAsync(postulante.Id, Arg.Any<CancellationToken>()).Returns(postulante);
        repo.TienePostulacionEnviadaEnProgramasAsync(postulante.Id, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(true);
        var autorizacion = Autorizacion(true, new[] { PermisosDePostulaciones.VerDatosSocioeconomicos }, false, programaId);

        var resultado = await new ObtenerPerfilPostulanteQueryHandler(usuario, repo, autorizacion)
            .Handle(new ObtenerPerfilPostulanteQuery(postulante.Id.Valor), CancellationToken.None);

        resultado.EsExitoso.Should().BeTrue();
        resultado.Valor.IngresoFamiliar.Should().BeNull();
        resultado.Valor.Integrantes.Should().BeNull();
    }

    [Fact]
    public async Task Consulta_AlcanceGlobalSinProgramaVinculado_OcultaSocioeconomicos()
    {
        var postulante = CrearPostulante();
        var usuario = Substitute.For<IContextoDeUsuario>();
        usuario.CuentaId.Returns(Guid.NewGuid().ToString());
        var repo = Substitute.For<IRepositorioDePostulantes>();
        repo.ObtenerPorIdAsync(postulante.Id, Arg.Any<CancellationToken>()).Returns(postulante);
        var autorizacion = Autorizacion(true, new[] { PermisosDePostulaciones.VerDatosSocioeconomicos }, true);

        var resultado = await new ObtenerPerfilPostulanteQueryHandler(usuario, repo, autorizacion)
            .Handle(new ObtenerPerfilPostulanteQuery(postulante.Id.Valor), CancellationToken.None);

        resultado.EsExitoso.Should().BeTrue();
        resultado.Valor.IngresoFamiliar.Should().BeNull();
        resultado.Valor.Integrantes.Should().BeNull();
    }

    [Fact]
    public async Task Usuario_inactivo_devuelve_403_sin_datos()
    {
        var postulante = CrearPostulante();
        var usuario = Substitute.For<IContextoDeUsuario>();
        usuario.CuentaId.Returns(Guid.NewGuid().ToString());
        var repo = Substitute.For<IRepositorioDePostulantes>();
        repo.ObtenerPorIdAsync(postulante.Id, Arg.Any<CancellationToken>()).Returns(postulante);
        var autorizacion = Autorizacion(false, new[] { PermisosDePostulaciones.VerDatosSocioeconomicos }, true);

        var handler = new ObtenerPerfilPostulanteQueryHandler(usuario, repo, autorizacion);
        var resultado = await handler.Handle(new ObtenerPerfilPostulanteQuery(postulante.Id.Valor), CancellationToken.None);

        resultado.EsFallido.Should().BeTrue();
        resultado.Error.Tipo.Should().Be(TipoDeError.Prohibido);
    }

    [Fact]
    public async Task Si_autorizacion_falla_devuelve_503()
    {
        var postulante = CrearPostulante();
        var usuario = Substitute.For<IContextoDeUsuario>();
        usuario.CuentaId.Returns(Guid.NewGuid().ToString());
        var repo = Substitute.For<IRepositorioDePostulantes>();
        repo.ObtenerPorIdAsync(postulante.Id, Arg.Any<CancellationToken>()).Returns(postulante);
        var autorizacion = Substitute.For<IAutorizacion>();
        autorizacion.ObtenerAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Result.Fallo<ContextoDeAutorizacion>(
                Error.ServicioNoDisponible("Area7.AutorizacionNoDisponible", "No disponible")));

        var handler = new ObtenerPerfilPostulanteQueryHandler(usuario, repo, autorizacion);
        var resultado = await handler.Handle(new ObtenerPerfilPostulanteQuery(postulante.Id.Valor), CancellationToken.None);

        resultado.EsFallido.Should().BeTrue();
        resultado.Error.Tipo.Should().Be(TipoDeError.ServicioNoDisponible);
    }

    private static IAutorizacion Autorizacion(
        bool activo,
        IEnumerable<string> permisos,
        bool alcanceTodos,
        params Guid[] programas)
    {
        var autorizacion = Substitute.For<IAutorizacion>();
        autorizacion.ObtenerAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Result.Exito(new ContextoDeAutorizacion(
                activo,
                "Coordinador",
                permisos.ToHashSet(),
                alcanceTodos,
                programas.ToHashSet())));
        return autorizacion;
    }
}
