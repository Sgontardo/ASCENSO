using Ascenso.Programas.Domain.Universidades;
using Ascenso.Programas.Domain.Universidades.Events;

namespace Ascenso.Programas.Domain.Tests.Universidades;

/// <summary>
/// HU-31 tarea 2.1: costos de matrícula por periodo (CA-31.1, CA-31.2, CA-31.4, FA-1, FA-2; RI-31.1 a RI-31.3).
/// </summary>
public class CostosDeMatriculaTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 6, 15, 16, 0, 0, TimeSpan.Zero);
    private static readonly Guid Direccion = Guid.NewGuid();
    private static readonly Guid Periodo2027 = Guid.NewGuid();

    private static (UniversidadAliada U, Guid Informatica, Guid Derecho, Guid Periodo2026) Universidad()
    {
        var u = UniversidadAliadaTests.Registrada();
        var informatica = u.CarrerasActivas.Single(c => c.Nombre.Valor == "Ingeniería Informática").Id;
        var derecho = u.CarrerasActivas.Single(c => c.Nombre.Valor == "Derecho").Id;
        var periodo2026 = u.Costos.First().PeriodoAcademicoId;
        return (u, informatica, derecho, periodo2026);
    }

    private static CostoNuevo Costo(Guid carrera, decimal monto) => new(carrera, Dinero.Crear(monto).Valor);
    private static Justificacion Motivo(string texto = "Error de transcripción") => Justificacion.Crear(texto).Valor;

    // ── Registrar (CA-31.1, FA-2) ─────────────────────────────────────────────

    [Fact]
    public void CA311_NuevoPeriodo_AmbosQuedanEnElHistorial()
    {
        var (u, informatica, derecho, periodo2026) = Universidad();

        var r = u.RegistrarCostos(Periodo2027, [Costo(informatica, 1_350m), Costo(derecho, 1_350m)], Direccion, Ahora);

        r.EsExito.Should().BeTrue();
        u.Costos.Where(c => c.CarreraId == informatica).Select(c => (c.PeriodoAcademicoId, c.Monto.Valor))
            .Should().BeEquivalentTo([(periodo2026, 1_200m), (Periodo2027, 1_350m)]);
        var e = u.EventosDominio.OfType<CostoDeMatriculaRegistrado>().Single();
        e.PeriodoAcademicoId.Should().Be(Periodo2027);
        e.Costos.Should().HaveCount(2);
    }

    [Fact]
    public void CA312_ValorHistoricoIntacto_ObtenerCostoPorPeriodo()
    {
        var (u, informatica, _, periodo2026) = Universidad();
        u.RegistrarCostos(Periodo2027, [Costo(informatica, 1_350m)], Direccion, Ahora);

        u.ObtenerCosto(informatica, periodo2026)!.Monto.Valor.Should().Be(1_200m);
        u.ObtenerCosto(informatica, Periodo2027)!.Monto.Valor.Should().Be(1_350m);
        u.ObtenerCosto(informatica, Guid.NewGuid()).Should().BeNull();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void FA2_CostoNoPositivo_SeRechazaSenalandoLaCarrera_YNoRegistraNinguno(decimal monto)
    {
        var (u, informatica, derecho, _) = Universidad();
        var antes = u.Costos.Count;

        var r = u.RegistrarCostos(Periodo2027, [Costo(informatica, 1_350m), Costo(derecho, monto)], Direccion, Ahora);

        r.Error.Codigo.Should().Be(CostoErrors.CodigoMontoInvalido);
        r.Error.Detalles.Should().ContainSingle(d => d.Codigo == "carreraId" && d.Elemento == derecho.ToString());
        u.Costos.Should().HaveCount(antes);
        u.EventosDominio.Should().BeEmpty();
    }

    [Fact]
    public void CostoYaRegistradoParaElPeriodo_SeRechazaSenalandoLaCarrera()
    {
        var (u, informatica, _, periodo2026) = Universidad();

        var r = u.RegistrarCostos(periodo2026, [Costo(informatica, 1_300m)], Direccion, Ahora);

        r.Error.Codigo.Should().Be(CostoErrors.CodigoYaRegistrado);
        r.Error.Detalles!.Single().Elemento.Should().Be(informatica.ToString());
    }

    [Fact]
    public void SinConvenioVigente_SeRechaza()
    {
        var (u, informatica, _, _) = Universidad();
        u.VencerSiCorresponde([], new DateTimeOffset(2029, 1, 2, 12, 0, 0, TimeSpan.Zero));

        u.RegistrarCostos(Periodo2027, [Costo(informatica, 1_350m)], Direccion, Ahora).Error.Should().Be(UniversidadErrors.SinConvenioVigente);
    }

    [Fact]
    public void RI311_CarreraRetiradaOAjena_SeRechazaSenalandoLaCarrera()
    {
        var (u, informatica, derecho, _) = Universidad();
        u.RetirarCarrera(derecho, Ahora);
        var ajena = Guid.NewGuid();

        u.RegistrarCostos(Periodo2027, [Costo(derecho, 1m)], Direccion, Ahora).Error.Codigo.Should().Be(CarreraErrors.CodigoNoEncontrada);
        u.RegistrarCostos(Periodo2027, [Costo(ajena, 1m)], Direccion, Ahora).Error.Detalles!.Single().Elemento.Should().Be(ajena.ToString());
        u.RegistrarCostos(Periodo2027, [Costo(informatica, 1m)], Direccion, Ahora).EsExito.Should().BeTrue();
    }

    [Fact]
    public void CarreraRepetidaEnLaSolicitud_OSolicitudVacia_SeRechazan()
    {
        var (u, informatica, _, _) = Universidad();

        u.RegistrarCostos(Periodo2027, [Costo(informatica, 1m), Costo(informatica, 2m)], Direccion, Ahora).Error.Codigo
            .Should().Be(CostoErrors.CodigoYaRegistrado);
        u.RegistrarCostos(Periodo2027, [], Direccion, Ahora).Error.Should().Be(CostoErrors.SinCostos);
        u.RegistrarCostos(Guid.Empty, [Costo(informatica, 1m)], Direccion, Ahora).Error.Should().Be(CostoErrors.PeriodoRequerido);
    }

    // ── Corregir (FA-1, CA-31.4) ──────────────────────────────────────────────

    [Fact]
    public void FA1_CorregirCostoNoUsado_CambiaYQuedaEnElHistorial()
    {
        var (u, informatica, _, _) = Universidad();
        u.RegistrarCostos(Periodo2027, [Costo(informatica, 1_350m)], Direccion, Ahora);
        u.LimpiarEventos();

        var r = u.CorregirCosto(informatica, Periodo2027, Dinero.Crear(1_400m).Valor, Motivo(), yaSeUso: false, Direccion, Ahora);

        r.EsExito.Should().BeTrue();
        var costo = u.ObtenerCosto(informatica, Periodo2027)!;
        costo.Monto.Valor.Should().Be(1_400m);
        var correccion = costo.Correcciones.Should().ContainSingle().Subject;
        correccion.MontoAnterior.Valor.Should().Be(1_350m);
        correccion.MontoNuevo.Valor.Should().Be(1_400m);
        correccion.Justificacion.Valor.Should().Be("Error de transcripción");
        correccion.RegistradoPor.Should().Be(Direccion);
        var e = u.EventosDominio.OfType<CostoDeMatriculaCorregido>().Single();
        (e.MontoAnterior, e.MontoNuevo).Should().Be((1_350m, 1_400m));
    }

    [Fact]
    public void CA314_CostoYaUsado_NoSeCorrige()
    {
        var (u, informatica, _, periodo2026) = Universidad();

        var r = u.CorregirCosto(informatica, periodo2026, Dinero.Crear(1_300m).Valor, Motivo(), yaSeUso: true, Direccion, Ahora);

        r.Error.Should().Be(CostoErrors.YaUsadoEnCalculos);
        u.ObtenerCosto(informatica, periodo2026)!.Monto.Valor.Should().Be(1_200m);
    }

    [Fact]
    public void RI312_CorregirAlMismoMonto_OAMontoNoPositivo_OCostoInexistente()
    {
        var (u, informatica, _, periodo2026) = Universidad();

        u.CorregirCosto(informatica, periodo2026, Dinero.Crear(1_200m).Valor, Motivo(), false, Direccion, Ahora).Error.Should().Be(CostoErrors.SinCambios);
        u.CorregirCosto(informatica, periodo2026, Dinero.Crear(0m).Valor, Motivo(), false, Direccion, Ahora).Error.Codigo.Should().Be(CostoErrors.CodigoMontoInvalido);
        u.CorregirCosto(informatica, Guid.NewGuid(), Dinero.Crear(9m).Valor, Motivo(), false, Direccion, Ahora).Error.Should().Be(CostoErrors.NoEncontrado);
    }

    [Fact]
    public void Version_SubeConRegistroYCorreccion()
    {
        var (u, informatica, _, _) = Universidad();
        var inicial = u.Version;

        u.RegistrarCostos(Periodo2027, [Costo(informatica, 1_350m)], Direccion, Ahora);
        u.CorregirCosto(informatica, Periodo2027, Dinero.Crear(1_400m).Valor, Motivo(), false, Direccion, Ahora);

        u.Version.Should().Be(inicial + 2);
    }
}
