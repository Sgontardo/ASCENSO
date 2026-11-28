using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Application.Postulantes.Consultas;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Postulantes;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.Postulantes;

/// <summary>
/// Confidencialidad de los datos socioeconómicos (CA-01.5, RD-103). El escenario del Coordinador responsable
/// se prueba aquí con el doble de <see cref="IRepositorioDePostulantes"/>; su integración real
/// (<c>TienePostulacionEnviadaEnProgramasAsync</c> consultando la tabla <c>postulaciones</c>) y la copia del
/// perfil al enviar (CA-01.6) se completan en HU-05, cuando exista esa tabla.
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

        var repo = Substitute.For<IRepositorioDePostulantes>();
        repo.ObtenerPorIdAsync(postulante.Id, Arg.Any<CancellationToken>()).Returns(postulante);

        var handler = new ObtenerPerfilPostulanteQueryHandler(usuario, repo);
        var resultado = await handler.Handle(new ObtenerPerfilPostulanteQuery(postulante.Id.Valor), CancellationToken.None);

        resultado.EsExitoso.Should().BeTrue();
        resultado.Valor.IngresoFamiliar.Should().Be(750m);
        resultado.Valor.Integrantes.Should().Be(4);
    }

    [Fact]
    public async Task Coordinador_responsable_ve_datos_socioeconomicos_RD103()
    {
        var postulante = CrearPostulante();
        var programaId = Guid.NewGuid();
        var usuario = Substitute.For<IContextoDeUsuario>();
        usuario.CuentaId.Returns("sub-coord");
        usuario.EsCoordinador.Returns(true);
        usuario.ProgramasAutorizados.Returns(new[] { programaId });

        var repo = Substitute.For<IRepositorioDePostulantes>();
        repo.ObtenerPorIdAsync(postulante.Id, Arg.Any<CancellationToken>()).Returns(postulante);
        repo.TienePostulacionEnviadaEnProgramasAsync(postulante.Id, usuario.ProgramasAutorizados, Arg.Any<CancellationToken>())
            .Returns(true);

        var handler = new ObtenerPerfilPostulanteQueryHandler(usuario, repo);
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
        usuario.CuentaId.Returns("sub-coord-ajeno");
        usuario.EsCoordinador.Returns(true);
        usuario.ProgramasAutorizados.Returns(new[] { programaId });

        var repo = Substitute.For<IRepositorioDePostulantes>();
        repo.ObtenerPorIdAsync(postulante.Id, Arg.Any<CancellationToken>()).Returns(postulante);
        repo.TienePostulacionEnviadaEnProgramasAsync(postulante.Id, usuario.ProgramasAutorizados, Arg.Any<CancellationToken>())
            .Returns(false);

        var handler = new ObtenerPerfilPostulanteQueryHandler(usuario, repo);
        var resultado = await handler.Handle(new ObtenerPerfilPostulanteQuery(postulante.Id.Valor), CancellationToken.None);

        resultado.EsExitoso.Should().BeTrue();
        resultado.Valor.IngresoFamiliar.Should().BeNull();
        resultado.Valor.Integrantes.Should().BeNull();
    }
}
