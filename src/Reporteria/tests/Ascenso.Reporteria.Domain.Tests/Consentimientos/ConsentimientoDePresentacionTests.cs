using Ascenso.Reporteria.Domain.Consentimientos;

namespace Ascenso.Reporteria.Domain.Tests.Consentimientos;

public class ConsentimientoDePresentacionTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Becario = Guid.NewGuid();
    private static readonly BecaDelConsentimiento Beca = new(Guid.NewGuid(), Becario, Guid.NewGuid(), "Activa", null);

    private static ConsentimientoDePresentacion Otorgado(DateTimeOffset? cuando = null) =>
        ConsentimientoDePresentacion.Otorgar(null, Beca, Becario, new[] { "Nombre", "Carrera" }, null, cuando ?? Ahora).Valor;

    [Fact]
    public void CA_67_1_ElBecarioOtorgaYQuedaRegistradoConSusDatos()
    {
        var resultado = ConsentimientoDePresentacion.Otorgar(null, Beca, Becario,
            new[] { "carrera", "Nombre", "Testimonio" }, "  La beca me cambió la vida.  ", Ahora);

        resultado.EsExito.Should().BeTrue();
        var consentimiento = resultado.Valor;
        consentimiento.Estado.Should().Be(EstadoDeConsentimiento.Otorgado);
        consentimiento.Vigente.Datos.Should().Equal(DatoAutorizado.Nombre, DatoAutorizado.Carrera, DatoAutorizado.Testimonio);
        consentimiento.Vigente.Testimonio.Should().Be("La beca me cambió la vida.");
        consentimiento.EventosPendientes.Should().ContainSingle().Which.Should().BeOfType<ConsentimientoOtorgado>()
            .Which.ConTestimonio.Should().BeTrue();
    }

    [Theory]
    [InlineData("Ingreso familiar")]
    [InlineData("ComposicionFamiliar")]
    [InlineData("Cedula")]
    public void CA_67_4_LosDatosSensiblesNoSePuedenAutorizar(string dato) =>
        ConsentimientoDePresentacion.Otorgar(null, Beca, Becario, new[] { "Nombre", dato }, null, Ahora)
            .Error.Codigo.Should().Be("Validacion.DatoNoAutorizable");

    [Fact]
    public void Otorgar_DatoQueNoExiste_SeRechaza() =>
        ConsentimientoDePresentacion.Otorgar(null, Beca, Becario, new[] { "Telefono" }, null, Ahora)
            .Error.Codigo.Should().Be("Validacion.DatoDesconocido");

    [Fact]
    public void Otorgar_SinDatos_SeRechaza() =>
        ConsentimientoDePresentacion.Otorgar(null, Beca, Becario, Array.Empty<string>(), null, Ahora)
            .Error.Should().Be(ConsentimientoErrors.SinDatos);

    [Theory]
    [InlineData(true, null)]
    [InlineData(false, "Un testimonio que no autorizó")]
    public void Otorgar_TestimonioNoAutorizado_SeRechaza(bool autorizaTestimonio, string? testimonio)
    {
        var datos = autorizaTestimonio ? new[] { "Nombre", "Testimonio" } : new[] { "Nombre" };
        ConsentimientoDePresentacion.Otorgar(null, Beca, Becario, datos, testimonio, Ahora)
            .Error.Should().Be(ConsentimientoErrors.TestimonioInconsistente);
    }

    [Fact]
    public void Otorgar_TestimonioDeMasDeMilCaracteres_SeRechaza() =>
        ConsentimientoDePresentacion.Otorgar(null, Beca, Becario, new[] { "Testimonio" }, new string('a', 1001), Ahora)
            .Error.Should().Be(ConsentimientoErrors.TestimonioLargo);

    [Fact]
    public void Otorgar_OtraPersona_SeRechaza() =>
        ConsentimientoDePresentacion.Otorgar(null, Beca, Guid.NewGuid(), new[] { "Nombre" }, null, Ahora)
            .Error.Should().Be(ConsentimientoErrors.AccesoDenegado);

    [Theory]
    [InlineData("Revocada")]
    [InlineData("Concluida")]
    public void Otorgar_BecaTerminada_SeRechaza(string estado) =>
        ConsentimientoDePresentacion.Otorgar(null, Beca with { Estado = estado }, Becario, new[] { "Nombre" }, null, Ahora)
            .Error.Should().Be(ConsentimientoErrors.BecaNoVigente);

    [Fact]
    public void CA_67_3_RetirarAplicaSoloALosReportesPosteriores()
    {
        var consentimiento = Otorgado();
        consentimiento.Retirar(Becario, Ahora.AddDays(10)).EsExito.Should().BeTrue();
        var inicio = new DateOnly(2026, 7, 1);

        consentimiento.Estado.Should().Be(EstadoDeConsentimiento.Retirado);
        consentimiento.Historial.Should().HaveCount(2);
        consentimiento.AplicaA(Ahora.AddDays(5), inicio, null).Should().Equal(DatoAutorizado.Nombre, DatoAutorizado.Carrera);
        consentimiento.AplicaA(Ahora.AddDays(11), inicio, null).Should().BeNull();
        consentimiento.EventosPendientes.Last().Should().BeOfType<ConsentimientoRetirado>();
    }

    [Fact]
    public void Otorgar_CambioDeDatos_EsOtroOtorgamientoYConservaElHistorial()
    {
        var consentimiento = Otorgado();
        ConsentimientoDePresentacion.Otorgar(consentimiento, Beca, Becario, new[] { "Promedio" }, null, Ahora.AddDays(1))
            .EsExito.Should().BeTrue();

        consentimiento.Historial.Should().HaveCount(2);
        consentimiento.Vigente.Datos.Should().Equal(DatoAutorizado.Promedio);
    }

    [Fact]
    public void Retirar_SinConsentimientoOtorgado_SeRechaza()
    {
        var consentimiento = Otorgado();
        consentimiento.Retirar(Becario, Ahora.AddDays(1));

        consentimiento.Retirar(Becario, Ahora.AddDays(2)).Error.Should().Be(ConsentimientoErrors.NoOtorgado);
        consentimiento.Retirar(Guid.NewGuid(), Ahora.AddDays(2)).Error.Should().Be(ConsentimientoErrors.AccesoDenegado);
    }

    [Fact]
    public void Presentable_AntesDeOtorgar_NoApareceEnNingunReporte() =>
        Otorgado(Ahora).AplicaA(Ahora.AddDays(-1), new DateOnly(2026, 7, 1), null).Should().BeNull();

    [Fact]
    public void FA_3_ConLaBecaTerminadaSoloApareceEnPeriodosQueEmpezaronAntes()
    {
        var consentimiento = Otorgado();
        var fin = new DateOnly(2026, 11, 30);

        consentimiento.AplicaA(Ahora.AddDays(30), new DateOnly(2026, 7, 1), fin).Should().NotBeNull();
        consentimiento.AplicaA(Ahora.AddDays(30), new DateOnly(2027, 1, 1), fin).Should().BeNull();
    }
}
