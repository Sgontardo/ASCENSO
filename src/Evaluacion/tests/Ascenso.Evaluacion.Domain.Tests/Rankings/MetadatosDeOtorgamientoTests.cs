using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.ListasDeEspera;
using Ascenso.Evaluacion.Domain.Rankings;
using static Ascenso.Evaluacion.Domain.Tests.Ciclos.CicloDePrueba;

namespace Ascenso.Evaluacion.Domain.Tests.Rankings;

/// <summary>
/// HU-20 y HU-24 (RF-09, RF-10): los metadatos de otorgamiento (identificación, universidad, carrera y periodo
/// académico) se preservan de forma aditiva en el ranking, la lista de espera y sus eventos, sin alterar los ids.
/// </summary>
public class MetadatosDeOtorgamientoTests
{
    private static readonly UsuarioId Coordinador = UsuarioId.Nuevo();
    private static readonly DateOnly Hoy = DateOnly.FromDateTime(Ahora.UtcDateTime);
    private static readonly VigenciaDeListaDeEspera Vigencia = VigenciaDeListaDeEspera.Crear(Hoy.AddDays(30), Hoy).Valor;
    private static readonly Guid Periodo = Guid.NewGuid();
    private static readonly Guid Universidad = Guid.NewGuid();
    private static readonly Guid Carrera = Guid.NewGuid();

    private readonly ServicioDeConsolidacion _consolidacion = new();
    private readonly PoliticaDeLineaDeCorte _corte = new();

    private static CicloDeEvaluacion CicloCerrado()
    {
        var ciclo = Nuevo();
        ciclo.GuardarRubrica(Valida(), Ahora).EsExito.Should().BeTrue();
        ciclo.RegistrarAsignacion(Limite, Ahora).EsExito.Should().BeTrue();
        ciclo.CerrarPeriodoDeRevision(AvanceDeRevision.Vacio, Coordinador, Ahora.AddDays(1)).EsExito.Should().BeTrue();
        ciclo.LimpiarEventos();
        return ciclo;
    }

    private static PostulacionAConsolidar Post(
        string nombre, decimal puntaje, string identificacion, Guid? universidad = null, Guid? carrera = null) =>
        new(PostulacionId.Nuevo(), PostulanteId.Nuevo(), nombre, Ahora, Dinero.Crear(1000m).Valor,
            [Puntaje.Crear(puntaje).Valor], identificacion, universidad, carrera);

    private Ranking RankingEmitido(int cupo, params PostulacionAConsolidar[] posts)
    {
        var ranking = Ranking.Consolidar(CicloCerrado(), posts,
            new CondicionesDeOtorgamiento(cupo, Dinero.Crear(10000m).Valor), _consolidacion, _corte, Ahora).Valor;
        ranking.Emitir(Vigencia, Coordinador, Ahora.AddHours(1), Periodo).EsExito.Should().BeTrue();
        return ranking;
    }

    [Fact]
    public void ConsolidacionYPosicion_PreservanLosMetadatosDeLaPostulacion()
    {
        var post = Post("Ana", 90m, "V-11111111", Universidad, Carrera);

        var consolidado = _consolidacion.Consolidar([post], CicloCerrado().Rubrica).Valor.Single();
        var posicion = _corte.Aplicar([consolidado], new CondicionesDeOtorgamiento(1, Dinero.Crear(10000m).Valor), null)
            .Posiciones.Single();

        consolidado.Identificacion.Should().Be("V-11111111");
        consolidado.UniversidadId.Should().Be(Universidad);
        consolidado.CarreraId.Should().Be(Carrera);
        posicion.Identificacion.Should().Be("V-11111111");
        posicion.UniversidadId.Should().Be(Universidad);
        posicion.CarreraId.Should().Be(Carrera);
    }

    [Fact]
    public void Emitir_ProyectaDetalleSeleccionadasConMetadatosYConservaSeleccionadasComoIds()
    {
        var ana = Post("Ana", 90m, "V-11111111", Universidad, Carrera);
        var ranking = RankingEmitido(2, ana, Post("Luis", 80m, "V-22222222", Universidad, Carrera));

        var emitido = ranking.EventosPendientes.OfType<RankingEmitido>().Should().ContainSingle().Subject;

        emitido.Seleccionadas.Should().HaveCount(2);
        emitido.DetalleSeleccionadas.Should().HaveCount(2);
        var detalle = emitido.DetalleSeleccionadas.Single(d => d.PostulacionId == ana.PostulacionId);
        detalle.PostulanteId.Should().Be(ana.PostulanteId);
        detalle.NombreDelPostulante.Should().Be("Ana");
        detalle.Identificacion.Should().Be("V-11111111");
        detalle.UniversidadId.Should().Be(Universidad);
        detalle.CarreraId.Should().Be(Carrera);
        detalle.PeriodoAcademicoId.Should().Be(Periodo);
        detalle.TieneDiscrepancia.Should().BeFalse();
    }

    [Fact]
    public void ConformarYProponerSiguiente_ConservanLosMetadatosDeLaEntrada()
    {
        var luis = Post("Luis", 80m, "V-22222222", Universidad, Carrera);
        var ranking = RankingEmitido(1, Post("Ana", 90m, "V-11111111"), luis);

        var lista = ListaDeEspera.Conformar(ranking, Ahora.AddHours(2)).Valor;
        lista.PeriodoAcademicoId.Should().Be(Periodo);

        var entrada = lista.Entradas.Single();
        entrada.Identificacion.Should().Be("V-22222222");
        entrada.UniversidadId.Should().Be(Universidad);
        entrada.CarreraId.Should().Be(Carrera);

        lista.LimpiarEventos();
        var (resultado, propuesta) = lista.ProponerSiguiente(
            Dinero.Crear(1000m).Valor, MotivoDeLiberacionDeCupo.OfertaExpirada, Ahora.AddHours(3));

        resultado.Should().Be(ResultadoDePropuesta.PropuestaEmitida);
        propuesta.Should().NotBeNull();
        var evento = lista.EventosPendientes.OfType<PostulanteDeListaDeEsperaPropuesto>().Should().ContainSingle().Subject;
        evento.PostulacionId.Should().Be(luis.PostulacionId);
        evento.Identificacion.Should().Be("V-22222222");
        evento.UniversidadId.Should().Be(Universidad);
        evento.CarreraId.Should().Be(Carrera);
        evento.PeriodoAcademicoId.Should().Be(Periodo);
    }
}
