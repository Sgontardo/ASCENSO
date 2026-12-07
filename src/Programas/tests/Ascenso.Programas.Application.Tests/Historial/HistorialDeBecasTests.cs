using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Historial;
using Ascenso.Programas.Application.Ofertas;
using Ascenso.Programas.Application.Programas.Presupuesto;
using Ascenso.Programas.Domain.Ofertas;
using Ascenso.Programas.Domain.Ofertas.Events;
using Ascenso.Programas.Domain.Universidades;

namespace Ascenso.Programas.Application.Tests.Historial;

/// <summary>HU-39 tareas 3.1/3.2: consulta del historial y proyección de los eventos propios (CA-39.1 a CA-39.5).</summary>
public class HistorialDeBecasTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 6, 14, 0, 0, TimeSpan.Zero);
    private static readonly Guid ProgramaA = Guid.NewGuid();
    private static readonly Guid ProgramaB = Guid.NewGuid();
    private static readonly Guid Periodo20252 = Guid.NewGuid();
    private static readonly Guid Periodo20261 = Guid.NewGuid();

    private readonly IHistorialDeBecas _historial = Substitute.For<IHistorialDeBecas>();
    private readonly IVistaDePresupuesto _vista = Substitute.For<IVistaDePresupuesto>();
    private readonly IUsuarioActual _actual = Substitute.For<IUsuarioActual>();
    private readonly Guid _coordinador = Guid.NewGuid();

    public HistorialDeBecasTests()
    {
        _actual.UsuarioId.Returns(_coordinador);
        _actual.Rol.Returns(TiposDeUsuario.Coordinador);
        _vista.ListarAsync(_coordinador, Arg.Any<CancellationToken>()).Returns([
            new PresupuestoDeProgramaDto(ProgramaA, "Beca A", _coordinador, "Vigente", 0, 0, 0, 0, 0, 0, 0, 1, 1, Ahora)]);
    }

    private static PostulacionHistorica Retirada() => new(Guid.NewGuid(), Guid.NewGuid(), "V-12345678", ProgramaA, Guid.NewGuid(), Periodo20252,
        "Retirada", "Cambio de carrera", new DateTimeOffset(2025, 9, 1, 12, 0, 0, TimeSpan.Zero));

    private static BecaHistorica Beca(Guid programa, string estado = "Activa", bool completa = true) => new(Guid.NewGuid(), Guid.NewGuid(), "V-12345678",
        programa, Periodo20261, completa ? "Total" : "Parcial", completa, estado, 1_200m, 2_400m, estado == "Suspendida" ? "Promedio bajo" : null,
        new DateTimeOffset(2026, 2, 1, 12, 0, 0, TimeSpan.Zero), [new CumplimientoPorPeriodo(Periodo20261, "Recibido", new DateTimeOffset(2026, 7, 1, 12, 0, 0, TimeSpan.Zero))]);

    private HistorialDeBecasHandler Handler() => new(_historial, _vista, _actual);

    [Fact]
    public async Task CA391_CA393_PorPersona_Cronologico_ConBecaVigente()
    {
        var retirada = Retirada();
        var beca = Beca(ProgramaA, "Suspendida");
        _historial.BuscarAsync("V-12345678", null, null, Arg.Any<CancellationToken>()).Returns(new HistorialEncontrado([retirada], [beca]));

        var r = await Handler().Handle(new HistorialDeBecasQuery(" V-12345678 ", null, null), CancellationToken.None);

        r.Valor.Elementos.Select(e => (e.Tipo, e.Estado)).Should().Equal(("Postulacion", "Retirada"), ("Beca", "Suspendida"));
        r.Valor.Elementos[0].Motivo.Should().Be("Cambio de carrera");
        var vigente = r.Valor.BecaVigente!;
        (vigente.TieneBecaVigente, vigente.DeCoberturaCompleta).Should().Be((true, true));
        vigente.Coberturas.Should().Equal("Total");
    }

    [Fact]
    public async Task CA392_PorProgramaYPeriodo_SinResumenDePersona()
    {
        var becas = Enumerable.Range(0, 12).Select(_ => Beca(ProgramaA)).ToList();
        _historial.BuscarAsync(null, ProgramaA, Periodo20261, Arg.Any<CancellationToken>()).Returns(new HistorialEncontrado([], becas));

        var r = await Handler().Handle(new HistorialDeBecasQuery(null, ProgramaA, Periodo20261), CancellationToken.None);

        r.Valor.Elementos.Should().HaveCount(12);
        r.Valor.BecaVigente.Should().BeNull();
    }

    [Fact]
    public async Task CA394_Coordinador_DeOtroPrograma_NoVeMontosNiCumplimiento()
    {
        var propia = Beca(ProgramaA);
        var ajena = Beca(ProgramaB, "Suspendida");
        var postulacionAjena = Retirada() with { ProgramaId = ProgramaB };
        _historial.BuscarAsync("V-12345678", null, null, Arg.Any<CancellationToken>()).Returns(new HistorialEncontrado([postulacionAjena], [propia, ajena]));

        var r = await Handler().Handle(new HistorialDeBecasQuery("V-12345678", null, null), CancellationToken.None);

        var deB = r.Valor.Elementos.Single(e => e.Tipo == "Beca" && e.ProgramaId == ProgramaB);
        (deB.DetalleLimitado, deB.MontoPorPeriodo, deB.TotalDesembolsado, deB.Motivo, deB.Cumplimiento).Should()
            .Be((true, (decimal?)null, (decimal?)null, (string?)null, (IReadOnlyList<CumplimientoPorPeriodo>?)null));
        (deB.Estado, deB.Cobertura, deB.PeriodoAcademicoId).Should().Be(("Suspendida", "Total", (Guid?)Periodo20261));
        var deA = r.Valor.Elementos.Single(e => e.Tipo == "Beca" && e.ProgramaId == ProgramaA);
        (deA.DetalleLimitado, deA.MontoPorPeriodo, deA.TotalDesembolsado).Should().Be((false, (decimal?)1_200m, (decimal?)2_400m));
        deA.Cumplimiento.Should().ContainSingle();
        r.Valor.Elementos.Single(e => e.Tipo == "Postulacion").Motivo.Should().BeNull();
    }

    [Fact]
    public async Task DireccionYFinanzas_VenTodo_YSinResultadosEsVacio()
    {
        _actual.Rol.Returns(TiposDeUsuario.Direccion);
        _historial.BuscarAsync("V-1", null, null, Arg.Any<CancellationToken>()).Returns(new HistorialEncontrado([], [Beca(ProgramaB, "Concluida")]));

        var r = await Handler().Handle(new HistorialDeBecasQuery("V-1", null, null), CancellationToken.None);
        r.Valor.Elementos.Single().DetalleLimitado.Should().BeFalse();
        r.Valor.BecaVigente!.TieneBecaVigente.Should().BeFalse();
        await _vista.DidNotReceiveWithAnyArgs().ListarAsync(default, default);

        _historial.BuscarAsync("V-2", null, null, Arg.Any<CancellationToken>()).Returns(new HistorialEncontrado([], []));
        (await Handler().Handle(new HistorialDeBecasQuery("V-2", null, null), CancellationToken.None)).Valor.Elementos.Should().BeEmpty();   // FA-1
    }

    [Fact]
    public void Validador_AlMenosUnCriterio()
    {
        new HistorialDeBecasValidator().Validate(new HistorialDeBecasQuery(" ", null, null)).IsValid.Should().BeFalse();
        new HistorialDeBecasValidator().Validate(new HistorialDeBecasQuery(null, ProgramaA, null)).IsValid.Should().BeTrue();
        new HistorialDeBecasValidator().Validate(new HistorialDeBecasQuery(null, null, Periodo20261)).IsValid.Should().BeTrue();
    }

    [Fact]
    public void CA395_SoloCoordinadorDireccionYFinanzas_Con2FA()
    {
        var requisito = (RequiereTipoDeUsuarioAttribute)Attribute.GetCustomAttribute(typeof(HistorialDeBecasQuery), typeof(RequiereTipoDeUsuarioAttribute))!;
        requisito.Permite(TiposDeUsuario.Coordinador).Should().BeTrue();
        requisito.Permite(TiposDeUsuario.AdministradorFinanciero).Should().BeTrue();
        requisito.Permite(TiposDeUsuario.Becario).Should().BeFalse();
        requisito.Permite("MiembroDelComite").Should().BeFalse();
        requisito.Requiere2FA.Should().BeTrue();
    }

    // ── Proyector de los eventos propios ──────────────────────────────────────

    [Fact]
    public async Task Proyector_OfertaEmitida_RechazoYAceptacion()
    {
        var seleccionadas = Substitute.For<IPostulacionesSeleccionadasReader>();
        var ofertas = Substitute.For<IOfertaRepository>();
        seleccionadas.IdentificacionAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns("V-12345678");
        var oferta = OfertaDeBeca.Emitir(Guid.NewGuid(), new DatosDeOferta(Guid.NewGuid(), Guid.NewGuid(), ProgramaA, Guid.NewGuid(), Guid.NewGuid(),
                Guid.NewGuid(), Periodo20261, OrigenDeOferta.Ranking), TipoCobertura.Total, 1_200m, Dinero.Crear(1_200m).Valor, 4, [], false, 10,
            ReferenciaDeArchivo.Crear("cartas/x.pdf", "application/pdf", 10).Valor, Guid.NewGuid(), Ahora).Valor;
        ofertas.ObtenerPorIdAsync(oferta.Id, Arg.Any<CancellationToken>()).Returns(oferta);
        var proyector = new ProyectorDelHistorial(_historial, seleccionadas, ofertas);

        await proyector.Handle(new DomainEventNotification<OfertaEmitida>(new OfertaEmitida(oferta.Id, ProgramaA, oferta.CicloId, oferta.PostulacionId,
            oferta.PostulanteId, oferta.UniversidadId, oferta.CarreraId, Periodo20261, 1_200m, 4, false, Ahora.AddDays(10), "cartas/x.pdf", "Ranking", Ahora),
            Guid.NewGuid(), "Coordinador", "x"), default);
        await proyector.Handle(new DomainEventNotification<PostulacionRechazadaPorDobleBeneficio>(new PostulacionRechazadaPorDobleBeneficio(Guid.NewGuid(),
            Guid.NewGuid(), ProgramaB, Guid.NewGuid(), "B", ProgramaA, Ahora), Guid.NewGuid(), "Coordinador", "x"), default);
        var becaId = Guid.NewGuid();
        await proyector.Handle(new DomainEventNotification<OfertaAceptada>(new OfertaAceptada(oferta.Id, ProgramaA, oferta.CicloId, oferta.PostulacionId,
            oferta.PostulanteId, becaId, Guid.NewGuid(), oferta.UniversidadId, Periodo20261, 1_200m, 4, [], false, Ahora), Guid.NewGuid(), "Postulante", "x"), default);
        await proyector.Handle(new DomainEventNotification<OfertaAceptada>(new OfertaAceptada(Guid.NewGuid(), ProgramaA, Guid.NewGuid(), Guid.NewGuid(),
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Periodo20261, 500m, 2, [], false, Ahora), Guid.NewGuid(), "Postulante", "x"), default);

        await _historial.Received(1).ProyectarPostulacionAsync(Arg.Is<PostulacionHistorica>(p => p.PostulacionId == oferta.PostulacionId
            && p.Estado == "Otorgada" && p.Identificacion == "V-12345678" && p.PeriodoAcademicoId == Periodo20261), Arg.Any<CancellationToken>());
        await _historial.Received(1).ProyectarPostulacionAsync(Arg.Is<PostulacionHistorica>(p => p.Estado == "Rechazada" && p.Motivo == "no doble beneficio"
            && p.ProgramaId == ProgramaB), Arg.Any<CancellationToken>());
        await _historial.Received(1).ProyectarBecaAsync(Arg.Is<BecaHistorica>(b => b.BecaId == becaId && b.Estado == "Otorgada" && b.EsCompleta
            && b.Cobertura == "Total" && b.MontoPorPeriodo == 1_200m && b.Identificacion == "V-12345678"), Arg.Any<CancellationToken>());
        await _historial.Received(1).ProyectarBecaAsync(Arg.Is<BecaHistorica>(b => b.Cobertura == "—" && !b.EsCompleta), Arg.Any<CancellationToken>());
    }
}
