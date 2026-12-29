using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Compromisos;
using Ascenso.Programas.Application.Ofertas;
using Ascenso.Programas.Application.Universidades;
using Ascenso.Programas.Domain.Ofertas;
using Ascenso.Programas.Domain.Universidades;

namespace Ascenso.Programas.Application.Tests.Ofertas;

/// <summary>HU-34, HU-35 y HU-38: reglas que Gestión de la Beca consulta a Programas antes de escribir.</summary>
public class PreparacionDeOtorgamientoHandlersTests
{
    private readonly IPostulacionesSeleccionadasReader _seleccionadas = Substitute.For<IPostulacionesSeleccionadasReader>();
    private readonly IProgramaRepository _programas = Substitute.For<IProgramaRepository>();
    private readonly IBecasVigentesReader _becas = Substitute.For<IBecasVigentesReader>();
    private readonly IUniversidadAliadaRepository _universidades = Substitute.For<IUniversidadAliadaRepository>();
    private readonly IBecarioRepository _becarios = Substitute.For<IBecarioRepository>();
    private readonly IConflictosDeInteres _conflictos = Substitute.For<IConflictosDeInteres>();

    private readonly UniversidadAliada _universidad = Universidades.UniversidadAliadaTestsFabrica.Registrada();
    private readonly Guid _coordinador = Guid.NewGuid();
    private readonly ProgramaDeBeca _programa;
    private PostulacionSeleccionada _seleccion;

    public PreparacionDeOtorgamientoHandlersTests()
    {
        _programa = ProgramaDeBeca.Registrar(NombrePrograma.Crear("Beca Excelencia").Valor, null, Guid.NewGuid(),
            Cobertura.Parcial(50).Valor, Cupo.Crear(3).Valor, DuracionEnPeriodos.Crear(4).Valor, false, true, _coordinador,
            [new NuevoAporte(Guid.NewGuid(), Dinero.Crear(5_000m).Valor)], DateTimeOffset.UtcNow).Valor;
        var derecho = _universidad.CarrerasActivas.Single(c => c.Nombre.Valor == "Derecho");
        var configuracion = ConfiguracionDelPrograma.Crear(new BorradorDeConfiguracion(
            [UniversidadElegible.Crear(_universidad.Id, [derecho.Id]).Valor],
            [CondicionDePermanencia.Crear("Promedio mínimo", TipoDeDato.Numero, 15m, null, true, Consecuencia.Suspension, true).Valor],
            ReglasDeRenovacion.Crear(14m, 30, false).Valor, PlazosDelPrograma.Crear(10, 15, 180, 20, 5).Valor,
            "Me comprometo a cumplir las condiciones."), exigeCompromiso: true).Valor;
        typeof(ProgramaDeBeca).GetProperty(nameof(ProgramaDeBeca.Configuracion))!.SetValue(_programa, configuracion);
        CambiarEstado(EstadoPrograma.Vigente);

        _seleccion = new PostulacionSeleccionada(Guid.NewGuid(), Guid.NewGuid(), _programa.Id, Guid.NewGuid(), "Ana Pérez",
            "V-12345678", _universidad.Id, derecho.Id, _universidad.Costos.Single(c => c.CarreraId == derecho.Id).PeriodoAcademicoId,
            OrigenDeOferta.Ranking, false);
        ConSeleccion(_seleccion);
        _programas.ObtenerPorIdAsync(_programa.Id, Arg.Any<CancellationToken>()).Returns(_programa);
        _universidades.ObtenerPorIdAsync(_universidad.Id, Arg.Any<CancellationToken>()).Returns(_universidad);
        ConBecas();
    }

    private void CambiarEstado(EstadoPrograma estado)
        => typeof(ProgramaDeBeca).GetProperty(nameof(ProgramaDeBeca.Estado))!.SetValue(_programa, estado);

    private void ConSeleccion(PostulacionSeleccionada seleccion)
    {
        _seleccion = seleccion;
        _seleccionadas.ObtenerAsync(seleccion.PostulacionId, Arg.Any<CancellationToken>()).Returns(seleccion);
    }

    private void ConBecas(params BecaVigente[] vigentes)
        => _becas.DelPostulanteAsync(Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns(vigentes);

    private Task<Result<PreparacionDeEmision>> Preparar(Guid? actor = null, string rol = TiposDeUsuario.Coordinador)
        => new PrepararEmisionHandler(_seleccionadas, _programas, _becas, _universidades)
            .Handle(new PrepararEmision(_programa.Id, _seleccion.PostulacionId, actor ?? _coordinador, rol), default);

    private Task<Result<PreparacionDeAceptacion>> PrepararAceptacion(bool coberturaTotal, Guid oferta)
        => new PrepararAceptacionDeOfertaHandler(_programas, _becas, _becarios).Handle(new PrepararAceptacionDeOferta(
            _programa.Id, oferta, _seleccion.PostulanteId, _seleccion.PeriodoAcademicoId, coberturaTotal), default);

    private Task<Result> ValidarRevision(Guid actor)
        => new ValidarRevisionDeGestionHandler(_programas, _conflictos)
            .Handle(new ValidarRevisionDeGestion(_programa.Id, actor, _seleccion.PostulanteId), default);

    [Fact]
    public async Task PrepararEmision_SeleccionValida_DevuelveMontoYDatosDeLaCarta()
    {
        var r = await Preparar();

        r.EsExito.Should().BeTrue();
        r.Valor.Monto.Should().Be(600m);
        r.Valor.DiasParaResponder.Should().Be(10);
        r.Valor.ExigeCompromiso.Should().BeTrue();
        r.Valor.Carta.Carrera.Should().Be("Derecho");
        r.Valor.Carta.Identificacion.Should().Be("V-12345678");
        r.Valor.Carta.Condiciones.Should().ContainSingle().Which.Should().Contain("Promedio mínimo");
    }

    [Fact]
    public async Task PrepararEmision_ActorSinAlcance_DevuelveAccesoDenegado()
    {
        (await Preparar(Guid.NewGuid())).Error.Should().Be(ProgramaErrors.AccesoDenegado);
        (await Preparar(Guid.Empty, TiposDeUsuario.Direccion)).Error.Should().Be(ProgramaErrors.AccesoDenegado);
        (await Preparar(_coordinador, TiposDeUsuario.Postulante)).Error.Should().Be(ProgramaErrors.AccesoDenegado);
        (await Preparar(Guid.NewGuid(), TiposDeUsuario.Direccion)).EsExito.Should().BeTrue();
    }

    [Fact]
    public async Task PrepararEmision_SeleccionDeOtroPrograma_DevuelveNoEncontrado()
    {
        ConSeleccion(_seleccion with { ProgramaId = Guid.NewGuid() });

        (await Preparar()).Error.Should().Be(ErroresDePreparacion.NoEncontrado);
    }

    [Fact]
    public async Task PrepararEmision_ConDiscrepanciaOProgramaNoVigente_DevuelveNoDisponible()
    {
        var original = _seleccion;
        ConSeleccion(original with { TieneDiscrepancia = true });
        (await Preparar()).Error.Should().Be(ErroresDePreparacion.NoDisponible);

        ConSeleccion(original);
        CambiarEstado(EstadoPrograma.EnConfiguracion);
        (await Preparar()).Error.Should().Be(ErroresDePreparacion.NoDisponible);
    }

    [Fact]
    public async Task PrepararEmision_BecaVigenteEnElMismoPeriodo_DevuelveDobleBeneficio()
    {
        ConBecas(new BecaVigente(Guid.NewGuid(), _seleccion.PeriodoAcademicoId, false));

        (await Preparar()).Error.Should().Be(ErroresDePreparacion.DobleBeneficio);
    }

    [Fact]
    public async Task PrepararEmision_PeriodoSinCosto_DevuelveSinCosto()
    {
        ConSeleccion(_seleccion with { PeriodoAcademicoId = Guid.NewGuid() });

        (await Preparar()).Error.Should().Be(ErroresDePreparacion.SinCosto);
    }

    [Fact]
    public async Task PrepararAceptacion_DosCoberturasCompletas_DevuelveDobleBeneficio()
    {
        ConBecas(new BecaVigente(Guid.NewGuid(), Guid.NewGuid(), true));

        (await PrepararAceptacion(true, Guid.NewGuid())).Error.Should().Be(ErroresDePreparacion.DobleBeneficio);
    }

    [Fact]
    public async Task PrepararAceptacion_SinIncompatibilidad_ExcluyeLaOfertaYDevuelveElCompromiso()
    {
        var oferta = Guid.NewGuid();

        var r = await PrepararAceptacion(false, oferta);

        r.Valor.Should().Be(new PreparacionDeAceptacion(null, _coordinador, "Me comprometo a cumplir las condiciones.", 15));
        await _becas.Received(1).DelPostulanteAsync(_seleccion.PostulanteId, oferta, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ValidarRevision_ResponsableConConflictoOAjeno_DevuelveAccesoDenegado()
    {
        (await ValidarRevision(_coordinador)).EsExito.Should().BeTrue();
        (await ValidarRevision(Guid.NewGuid())).Error.Should().Be(ProgramaErrors.AccesoDenegado);

        _conflictos.TieneConflictoAsync(_coordinador, _seleccion.PostulanteId, Arg.Any<CancellationToken>()).Returns(true);
        (await ValidarRevision(_coordinador)).Error.Should().Be(ProgramaErrors.AccesoDenegado);
    }

    [Fact]
    public async Task ConsultarTitular_SinBecario_UsaLaIdentificacionDeLaSeleccion()
    {
        var handler = new ConsultarTitularDeCompromisoHandler(_programas, _becarios, _seleccionadas);
        var consulta = new ConsultarTitularDeCompromiso(_programa.Id, _seleccion.PostulacionId, _seleccion.PostulanteId);
        _seleccionadas.IdentificacionDelTitularAsync(_seleccion.PostulacionId, _programa.Id, _seleccion.PostulanteId,
            Arg.Any<CancellationToken>()).Returns((string?)null, "V-12345678");

        (await handler.Handle(consulta, default)).Valor.Identificacion.Should().Be("—");
        (await handler.Handle(consulta, default)).Valor.Should().Be(new TitularDeCompromiso("Beca Excelencia", "V-12345678"));
    }
}
