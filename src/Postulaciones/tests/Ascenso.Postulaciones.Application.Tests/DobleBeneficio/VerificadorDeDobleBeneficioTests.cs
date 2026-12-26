using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Application.DobleBeneficio;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.DobleBeneficio;
using Ascenso.Postulaciones.Domain.Postulantes;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Ascenso.Postulaciones.Application.Tests.DobleBeneficio;

public sealed class VerificadorDeDobleBeneficioTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 3, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid ProgramaId = Guid.NewGuid();
    private static readonly Guid CicloId = Guid.NewGuid();

    private readonly IRepositorioDePostulantes _postulantes = Substitute.For<IRepositorioDePostulantes>();
    private readonly ICiclosLectura _ciclos = Substitute.For<ICiclosLectura>();
    private readonly IHistorialDeBecas _historial = Substitute.For<IHistorialDeBecas>();
    private readonly IProgramas _programas = Substitute.For<IProgramas>();
    private readonly IRegistroDeBitacora _bitacora = Substitute.For<IRegistroDeBitacora>();
    private readonly IReloj _reloj = Substitute.For<IReloj>();

    private readonly Postulante _postulante;

    public VerificadorDeDobleBeneficioTests()
    {
        _postulante = Postulante.Registrar(
            CuentaId.Crear("sub-1").Valor,
            new DatosPerfilPostulante(
                Identificacion.Crear("V", "12345678").Valor,
                DatosDeContacto.Crear("ana@correo.com", "04121234567", "Calle 1").Valor,
                DatosAcademicos.Crear(new UniversidadId(Guid.NewGuid()), new CarreraId(Guid.NewGuid()), "2026-1", CondicionAcademica.Matriculado).Valor,
                DatosSocioeconomicos.Crear(500m, 3).Valor),
            Ahora).Valor;

        _reloj.AhoraUtc.Returns(Ahora);
        _postulantes.ObtenerPorIdAsync(_postulante.Id, Arg.Any<CancellationToken>()).Returns(_postulante);
        _ciclos.ObtenerCicloAsync(CicloId, Arg.Any<CancellationToken>())
            .Returns(new CicloResumenDto(CicloId, ProgramaId, "2026-1"));
        _programas.ObtenerProgramaAsync(ProgramaId, Arg.Any<CancellationToken>())
            .Returns(new ProgramaResumenDto(ProgramaId, "Programa X", TipoCobertura.Parcial, false, "Activo"));
    }

    [Fact]
    public async Task Bloqueo_con_registrarBloqueo_true_escribe_en_bitacora_FA1()
    {
        var becaId = Guid.NewGuid();
        _historial.BecasPorIdentificacionAsync(_postulante.Identificacion, Arg.Any<CancellationToken>())
            .Returns(new[] { new BecaExistente(becaId, Guid.NewGuid(), "Talento UCAB", "2026-1", TipoCobertura.Parcial, EstadoBeca.Activa) });

        var verificador = new VerificadorDeDobleBeneficio(_postulantes, _ciclos, _historial, _programas, _bitacora, _reloj);
        var resultado = await verificador.VerificarAsync(_postulante.Id, CicloId, registrarBloqueo: true);

        resultado.EsFallido.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("DobleBeneficio.Bloqueado");
        await _bitacora.Received(1).RegistrarBloqueoDobleBeneficioAsync(
            _postulante.Id.Valor,
            _postulante.CuentaId.Valor,
            ProgramaId,
            CicloId,
            becaId,
            ReglaDobleBeneficio.A,
            Ahora,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Permitido_no_escribe_en_bitacora()
    {
        _historial.BecasPorIdentificacionAsync(_postulante.Identificacion, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<BecaExistente>());

        var verificador = new VerificadorDeDobleBeneficio(_postulantes, _ciclos, _historial, _programas, _bitacora, _reloj);
        var resultado = await verificador.VerificarAsync(_postulante.Id, CicloId, registrarBloqueo: true);

        resultado.EsExitoso.Should().BeTrue();
        await _bitacora.DidNotReceiveWithAnyArgs().RegistrarBloqueoDobleBeneficioAsync(
            default, default!, default, default, default, default, default, default);
    }

    [Fact]
    public async Task Puerto_caido_falla_cerrado_con_503_y_sin_bitacora_RD107()
    {
        _historial.BecasPorIdentificacionAsync(_postulante.Identificacion, Arg.Any<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("Timeout"));

        var verificador = new VerificadorDeDobleBeneficio(_postulantes, _ciclos, _historial, _programas, _bitacora, _reloj);
        var resultado = await verificador.VerificarAsync(_postulante.Id, CicloId, registrarBloqueo: true);

        resultado.EsFallido.Should().BeTrue();
        resultado.Error.Tipo.Should().Be(TipoDeError.ServicioNoDisponible);
        await _bitacora.DidNotReceiveWithAnyArgs().RegistrarBloqueoDobleBeneficioAsync(
            default, default!, default, default, default, default, default, default);
    }

    [Fact]
    public async Task PeriodoDelCicloSinIdNoSeComparaConElIdDelHistorial()
    {
        var periodo = Guid.NewGuid();
        _historial.BecasPorIdentificacionAsync(_postulante.Identificacion, Arg.Any<CancellationToken>())
            .Returns(new[] { new BecaExistente(Guid.NewGuid(), Guid.NewGuid(), "Talento UCAB", periodo.ToString(),
                TipoCobertura.Parcial, EstadoBeca.Activa, periodo) });
        var verificador = new VerificadorDeDobleBeneficio(_postulantes, _ciclos, _historial, _programas, _bitacora, _reloj);

        var resultado = await verificador.VerificarAsync(_postulante.Id, CicloId, registrarBloqueo: true);

        resultado.Error.Codigo.Should().Be("DobleBeneficio.VerificacionNoDisponible");
        await _bitacora.DidNotReceiveWithAnyArgs().RegistrarBloqueoDobleBeneficioAsync(
            default, default!, default, default, default, default, default, default);
    }

    [Fact]
    public async Task LaReglaBNoNecesitaElIdDelPeriodoDelCiclo()
    {
        var periodo = Guid.NewGuid();
        _programas.ObtenerProgramaAsync(ProgramaId, Arg.Any<CancellationToken>())
            .Returns(new ProgramaResumenDto(ProgramaId, "Programa X", TipoCobertura.Completa, true, "Vigente"));
        _historial.BecasPorIdentificacionAsync(_postulante.Identificacion, Arg.Any<CancellationToken>())
            .Returns(new[] { new BecaExistente(Guid.NewGuid(), Guid.NewGuid(), "Talento UCAB", periodo.ToString(),
                TipoCobertura.Completa, EstadoBeca.Renovada, periodo) });
        var verificador = new VerificadorDeDobleBeneficio(_postulantes, _ciclos, _historial, _programas, _bitacora, _reloj);

        var resultado = await verificador.VerificarAsync(_postulante.Id, CicloId, registrarBloqueo: false);

        resultado.Error.Codigo.Should().Be("DobleBeneficio.Bloqueado");
        resultado.Error.Detalles!["regla"].Should().Equal("B");
    }
}
