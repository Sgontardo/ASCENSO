using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Application.Postulantes.RegistrarPerfil;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Postulantes;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Ascenso.Postulaciones.Application.Tests.Postulantes;

public sealed class RegistrarPerfilTests
{
    private static readonly Guid UniversidadId = Guid.NewGuid();
    private static readonly Guid CarreraId = Guid.NewGuid();
    private static readonly DateTimeOffset Ahora = new(2026, 3, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly IContextoDeUsuario _usuario = Substitute.For<IContextoDeUsuario>();
    private readonly IRepositorioDePostulantes _repositorio = Substitute.For<IRepositorioDePostulantes>();
    private readonly IConvenios _convenios = Substitute.For<IConvenios>();
    private readonly ICalendarioAcademico _calendario = Substitute.For<ICalendarioAcademico>();
    private readonly IReloj _reloj = Substitute.For<IReloj>();

    public RegistrarPerfilTests()
    {
        _usuario.CuentaId.Returns("sub-postulante-1");
        _usuario.CorreoVerificado.Returns(true);
        _reloj.AhoraUtc.Returns(Ahora);
        _calendario.PeriodoActualAsync(Arg.Any<CancellationToken>()).Returns("2026-I");
        _convenios.UniversidadesConConvenioVigenteAsync(Arg.Any<CancellationToken>())
            .Returns(new[] { new UniversidadConvenioDto(UniversidadId, "UCV", "Vigente") });
        _convenios.CarrerasElegiblesAsync(UniversidadId, Arg.Any<CancellationToken>())
            .Returns(new[] { new CarreraElegibleDto(CarreraId, "Ingeniería") });
    }

    private static RegistrarPerfilCommand ComandoValido() => new(
        "V", "12345678", "ana@correo.com", "04121234567", "Calle 1",
        UniversidadId, CarreraId, "Matriculado", 500m, 3);

    [Fact]
    public async Task Registrar_con_universidad_no_elegible_retorna_error_RD105()
    {
        _convenios.UniversidadesConConvenioVigenteAsync(Arg.Any<CancellationToken>())
            .Returns(new[] { new UniversidadConvenioDto(UniversidadId, "UCV", "Vencido") });

        var handler = new RegistrarPerfilCommandHandler(_usuario, _repositorio, _convenios, _calendario, _reloj);
        var resultado = await handler.Handle(ComandoValido(), CancellationToken.None);

        resultado.EsFallido.Should().BeTrue();
        resultado.Error.Should().Be(PostulanteErrors.UniversidadOCarreraNoElegible);
    }

    [Fact]
    public async Task Registrar_en_cuenta_que_ya_tiene_perfil_retorna_conflicto_RD101()
    {
        var existente = Postulante.Registrar(
            CuentaId.Crear("sub-postulante-1").Valor,
            new DatosPerfilPostulante(
                Identificacion.Crear("V", "12345678").Valor,
                DatosDeContacto.Crear("ana@correo.com", "04121234567", "Calle 1").Valor,
                DatosAcademicos.Crear(new UniversidadId(UniversidadId), new CarreraId(CarreraId), "2026-I", CondicionAcademica.Matriculado).Valor,
                DatosSocioeconomicos.Crear(500m, 3).Valor),
            Ahora).Valor;

        _repositorio.ObtenerPorCuentaAsync(Arg.Any<CuentaId>(), Arg.Any<CancellationToken>())
            .Returns(existente);

        var handler = new RegistrarPerfilCommandHandler(_usuario, _repositorio, _convenios, _calendario, _reloj);
        var resultado = await handler.Handle(ComandoValido(), CancellationToken.None);

        resultado.EsFallido.Should().BeTrue();
        resultado.Error.Should().Be(PostulanteErrors.CuentaYaTienePerfil);
    }

    [Fact]
    public async Task Registrar_cuando_Area3_no_responde_retorna_503()
    {
        _convenios.UniversidadesConConvenioVigenteAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("Connection refused"));

        var handler = new RegistrarPerfilCommandHandler(_usuario, _repositorio, _convenios, _calendario, _reloj);
        var resultado = await handler.Handle(ComandoValido(), CancellationToken.None);

        resultado.EsFallido.Should().BeTrue();
        resultado.Error.Tipo.Should().Be(TipoDeError.ServicioNoDisponible);
    }

    [Fact]
    public async Task Registrar_con_condicion_academica_invalida_fuera_del_pipeline_retorna_error()
    {
        var handler = new RegistrarPerfilCommandHandler(_usuario, _repositorio, _convenios, _calendario, _reloj);
        var comando = ComandoValido() with { CondicionAcademica = "Graduado" };

        var resultado = await handler.Handle(comando, CancellationToken.None);

        resultado.EsFallido.Should().BeTrue();
        resultado.Error.Should().Be(PostulanteErrors.CondicionAcademicaInvalida);
    }
}
