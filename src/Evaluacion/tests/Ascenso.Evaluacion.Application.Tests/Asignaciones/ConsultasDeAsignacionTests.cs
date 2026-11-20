using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.Asignaciones;
using Ascenso.Evaluacion.Application.Asignaciones.Consultas;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using NSubstitute;
using static Ascenso.Evaluacion.Application.Tests.Asignaciones.EscenarioDeAsignacion;

namespace Ascenso.Evaluacion.Application.Tests.Asignaciones;

/// <summary>HU-16 pasos 1 a 5, FA-3, FA-4, CA-16.4, CA-16.6, RD-46, RD-54.</summary>
public class ConsultasDeAsignacionTests
{
    private readonly EscenarioDeAsignacion _e = new();

    private ObtenerBandejaDeAsignacionHandler Bandeja() => new(_e.CatalogoDeCiclos, _e.Postulaciones, _e.Lectura);

    private ObtenerEvaluadoresDisponiblesHandler Disponibles() => new(
        _e.CatalogoDeCiclos, _e.Postulaciones, _e.Comites, _e.Evaluaciones, new ServicioDeAsignacion());

    private void ConCiclo(string rubrica, string periodo, DateTimeOffset? fecha, params PostulacionId[] conExcepcion) =>
        _e.Lectura.ObtenerCiclo(_e.CicloId, Arg.Any<CancellationToken>())
            .Returns(new CicloEnAsignacion(rubrica, periodo, fecha, conExcepcion.ToHashSet()));

    private void ConConteos(params (PostulacionId Postulacion, int Validas, int Anuladas)[] conteos) =>
        _e.Lectura.ContarPorPostulacion(_e.CicloId, Arg.Any<CancellationToken>())
            .Returns(conteos.ToDictionary(c => c.Postulacion, c => new ConteoDeEvaluaciones(c.Validas, c.Anuladas)));

    private async Task<BandejaDeAsignacionDto> AbrirBandeja() =>
        (await Bandeja().Handle(new ObtenerBandejaDeAsignacion(_e.Programa.Valor, _e.CicloId.Valor), default)).Valor;

    // ── Bandeja de asignación ──

    [Fact]
    public async Task CicloSinAsignaciones_MuestraLaRubricaYPideFecha_ConLasPostulacionesEnCero()
    {
        ConCiclo("Vigente", "NoIniciado", null);
        ConConteos();

        var bandeja = await AbrirBandeja();

        bandeja.CicloId.Should().Be(_e.CicloId.Valor);
        bandeja.EstadoRubrica.Should().Be("Vigente");
        bandeja.EsPrimeraAsignacion.Should().BeTrue();
        bandeja.FechaLimiteDeRevision.Should().BeNull();
        bandeja.RevisionCerrada.Should().BeFalse();
        bandeja.Postulaciones.Should().HaveCount(2).And.OnlyContain(p =>
            p.Validas == 0 && p.Anuladas == 0 && p.Minimo == 2 && !p.RequiereReasignacion);
        bandeja.Postulaciones.Select(p => p.NombreDelPostulante).Should().Equal("María Rodríguez", "José Silva");
    }

    [Fact]
    public async Task CicloSinCicloDeEvaluacion_SeMuestraComoRubricaEnBorrador()
    {
        ConConteos();

        var bandeja = await AbrirBandeja();

        bandeja.EstadoRubrica.Should().Be(nameof(EstadoRubrica.Borrador));
        bandeja.EsPrimeraAsignacion.Should().BeTrue();
    }

    [Fact]
    public async Task MuestraLosConteosDeValidasYAnuladas_YLaFechaLimite()
    {
        ConCiclo("Congelada", "Abierto", Limite);
        ConConteos((_e.P1, 2, 0));

        var bandeja = await AbrirBandeja();

        bandeja.EsPrimeraAsignacion.Should().BeFalse();
        bandeja.FechaLimiteDeRevision.Should().Be(Limite);
        var p1 = bandeja.Postulaciones.Single(p => p.PostulacionId == _e.P1.Valor);
        p1.Validas.Should().Be(2);
        p1.Anuladas.Should().Be(0);
        p1.PostulanteId.Should().Be(_e.Postulante1.Valor);
    }

    [Fact]
    public async Task CA_16_6_UnaAnuladaYUnaValida_RequiereReasignacion_YVaPrimero()
    {
        ConCiclo("Congelada", "Abierto", Limite);
        ConConteos((_e.P1, 2, 0), (_e.P2, 1, 1));

        var bandeja = await AbrirBandeja();

        bandeja.Postulaciones.First().PostulacionId.Should().Be(_e.P2.Valor);
        bandeja.Postulaciones.First().RequiereReasignacion.Should().BeTrue();
        bandeja.Postulaciones.Last().RequiereReasignacion.Should().BeFalse();
    }

    [Fact]
    public async Task RD_54_UnaAnuladaConElMinimoCubierto_NoRequiereReasignacion()
    {
        ConCiclo("Congelada", "Abierto", Limite);
        ConConteos((_e.P1, 2, 1));

        (await AbrirBandeja()).Postulaciones.Single(p => p.PostulacionId == _e.P1.Valor)
            .RequiereReasignacion.Should().BeFalse();
    }

    [Fact]
    public async Task ConExcepcion_ElMinimoEsUno_YUnaValidaNoRequiereReasignacion()
    {
        ConCiclo("Congelada", "Abierto", Limite, _e.P2);
        ConConteos((_e.P2, 1, 1));

        var p2 = (await AbrirBandeja()).Postulaciones.Single(p => p.PostulacionId == _e.P2.Valor);

        p2.Minimo.Should().Be(1);
        p2.TieneExcepcion.Should().BeTrue();
        p2.RequiereReasignacion.Should().BeFalse();
    }

    [Fact]
    public async Task ConLaRevisionCerrada_LoIndica()
    {
        ConCiclo("Congelada", "Cerrado", Limite);
        ConConteos();

        (await AbrirBandeja()).RevisionCerrada.Should().BeTrue();
    }

    [Fact]
    public async Task RD_46_Bandeja_CicloDeOtroPrograma_NoEncontrado() =>
        (await Bandeja().Handle(new ObtenerBandejaDeAsignacion(ProgramaId.Nuevo().Valor, _e.CicloId.Valor), default))
            .Error.Should().Be(CicloErrors.NoEncontrado);

    // ── Evaluadores disponibles ──

    private Task<Result<EvaluadoresDisponiblesDto>> ConsultarDisponibles(PostulacionId postulacion) =>
        Disponibles().Handle(
            new ObtenerEvaluadoresDisponibles(_e.Programa.Valor, _e.CicloId.Valor, postulacion.Valor), default);

    [Fact]
    public async Task OfreceLosActivosConNombreYTipo_OrdenadosPorNombre()
    {
        var resultado = await ConsultarDisponibles(_e.P1);

        resultado.Valor.PostulacionId.Should().Be(_e.P1.Valor);
        resultado.Valor.Evaluadores.Should().Equal(
            new EvaluadorDisponibleDto(_e.Ana.UsuarioId.Valor, "Ana Pérez", "Interno"),
            new EvaluadorDisponibleDto(_e.Luis.UsuarioId.Valor, "Luis Gómez", "Externo"),
            new EvaluadorDisponibleDto(_e.Marta.UsuarioId.Valor, "Marta Ruiz", "Interno"));
        resultado.Valor.Mensaje.Should().BeNull();
    }

    [Fact]
    public async Task CA_16_4_ElMiembroConConflicto_NoApareceComoOpcion()
    {
        _e.Evaluaciones.MiembrosConConflictoCon(_e.Postulante1, _e.CicloId, Arg.Any<CancellationToken>())
            .Returns(new HashSet<UsuarioId> { _e.Luis.UsuarioId });

        (await ConsultarDisponibles(_e.P1)).Valor.Evaluadores.Select(m => m.UsuarioId)
            .Should().NotContain(_e.Luis.UsuarioId.Valor).And.HaveCount(2);
    }

    [Fact]
    public async Task RD_50_QuienYaEvaluoLaPostulacion_NoApareceComoOpcion()
    {
        _e.Existente(_e.P1, _e.Postulante1, _e.Ana, EstadoEvaluacion.Anulada, MotivoDeAnulacion.MiembroDesactivado);

        (await ConsultarDisponibles(_e.P1)).Valor.Evaluadores.Select(m => m.UsuarioId)
            .Should().NotContain(_e.Ana.UsuarioId.Valor);
    }

    [Fact]
    public async Task FA_4_SinEvaluadoresDisponibles_InformaQueIncorporeUnMiembroOAutoriceLaExcepcion()
    {
        _e.Evaluaciones.MiembrosConConflictoCon(_e.Postulante1, _e.CicloId, Arg.Any<CancellationToken>())
            .Returns(new HashSet<UsuarioId> { _e.Ana.UsuarioId, _e.Luis.UsuarioId });
        _e.Existente(_e.P1, _e.Postulante1, _e.Marta, EstadoEvaluacion.Asignada);

        var resultado = await ConsultarDisponibles(_e.P1);

        resultado.Valor.Evaluadores.Should().BeEmpty();
        resultado.Valor.Mensaje.Should().Be(EvaluadoresDisponiblesDto.MensajeSinDisponibles);
    }

    [Fact]
    public async Task PostulacionQueNoEstaEnEvaluacionEnElCiclo_SeRechaza() =>
        (await ConsultarDisponibles(PostulacionId.Nuevo()))
            .Error.Codigo.Should().Be(AsignacionErrors.CodigoPostulacionNoEnEvaluacion);

    [Fact]
    public async Task RD_46_Disponibles_CicloDeOtroPrograma_NoEncontrado() =>
        (await Disponibles().Handle(new ObtenerEvaluadoresDisponibles(
                ProgramaId.Nuevo().Valor, _e.CicloId.Valor, _e.P1.Valor), default))
            .Error.Should().Be(CicloErrors.NoEncontrado);
}
