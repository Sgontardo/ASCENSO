using System.Text.Json;
using Ascenso.Reporteria.Domain.Comun;
using Ascenso.Reporteria.Domain.Consentimientos;
using Ascenso.Reporteria.Domain.Impacto;

namespace Ascenso.Reporteria.Domain.Tests.Impacto;

public class ReporteDeImpactoTests
{
    private static readonly DateTimeOffset Corte = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
    private static readonly PeriodoDelReporte Periodo = new("2026-2", new DateOnly(2026, 7, 1), new DateOnly(2026, 12, 31));
    private static readonly Guid Donante = Guid.NewGuid();
    private static readonly UsuarioId Direccion = UsuarioId.Nuevo();

    private static List<BecaParaElReporte> Becas(int cantidad, string universidad, string carrera, decimal? promedio = 16m) =>
        Enumerable.Range(0, cantidad)
            .Select(i => new BecaParaElReporte(Guid.NewGuid(), $"Becario {i}", universidad, carrera, promedio, false, false, false, null))
            .ToList();

    private static Result<ReporteDeImpacto> Generar(IReadOnlyList<ProgramaParaElReporte> programas,
        IReadOnlyDictionary<Guid, ConsentimientoDePresentacion>? consentimientos = null, int umbral = 5) =>
        ReporteDeImpacto.Generar(Donante, "Fundación Amiga", Periodo, programas,
            consentimientos ?? new Dictionary<Guid, ConsentimientoDePresentacion>(), umbral, Direccion, null, Corte);

    private static ConsentimientoDePresentacion Consentimiento(BecaParaElReporte beca, string[] datos, string? testimonio = null)
    {
        var becario = Guid.NewGuid();
        return ConsentimientoDePresentacion.Otorgar(null, new BecaDelConsentimiento(beca.BecaId, becario, Guid.NewGuid(), "Activa", null),
            becario, datos, testimonio, Corte.AddDays(-30)).Valor;
    }

    [Fact]
    public void CA_68_1_DosProgramasConTreintaBecariosMuestranDistribucionPromedioYEjecucion()
    {
        var a = new ProgramaParaElReporte(Guid.NewGuid(), 20_000m, 15_000m, 6_000m,
            Becas(12, "UCV", "Ingeniería").Concat(Becas(8, "USB", "Medicina")).ToList());
        var b = new ProgramaParaElReporte(Guid.NewGuid(), 10_000m, 8_000m, 3_000m, Becas(10, "UCAB", "Derecho", 18m));

        var reporte = Generar(new[] { a, b }).Valor;

        reporte.Contenido.Becarios.Should().Be(30);
        reporte.Contenido.AporteTotal.Should().Be(30_000m);
        var resumenA = reporte.Contenido.Programas.Single(p => p.ProgramaId == a.ProgramaId);
        resumenA.PorUniversidad.Should().Equal(new GrupoDelReporte("UCV", 12), new GrupoDelReporte("USB", 8));
        resumenA.PromedioAgregado.Should().Be(16m);
        (resumenA.Comprometido, resumenA.Desembolsado).Should().Be((15_000m, 6_000m));
        reporte.EventosPendientes.Should().ContainSingle().Which.Should().BeOfType<ReporteDeImpactoGenerado>()
            .Which.Becarios.Should().Be(30);
    }

    [Fact]
    public void CA_68_2_ElContenidoNoTieneDatosSocioeconomicosNiIdentificacion()
    {
        var reporte = Generar(new[] { new ProgramaParaElReporte(Guid.NewGuid(), 1000m, 0, 0, Becas(6, "UCV", "Ingeniería")) }).Valor;

        var json = JsonSerializer.Serialize(reporte.Contenido).ToLowerInvariant();
        json.Should().NotContain("ingreso").And.NotContain("familia").And.NotContain("cedula").And.NotContain("identificacion")
            .And.NotContain("becaid");
    }

    [Fact]
    public void CA_68_3_SoloLosCuatroQueConsintieronYSoloConLoQueAutorizaron()
    {
        var becas = Becas(30, "UCV", "Ingeniería");
        var consentimientos = new Dictionary<Guid, ConsentimientoDePresentacion>
        {
            [becas[0].BecaId] = Consentimiento(becas[0], new[] { "Nombre" }),
            [becas[1].BecaId] = Consentimiento(becas[1], new[] { "Carrera", "Promedio" }),
            [becas[2].BecaId] = Consentimiento(becas[2], new[] { "Testimonio" }, "Gracias"),
            [becas[3].BecaId] = Consentimiento(becas[3], new[] { "Universidad" })
        };
        var retirado = Consentimiento(becas[4], new[] { "Nombre" });
        retirado.Retirar(retirado.BecarioId, Corte.AddDays(-1));
        consentimientos[becas[4].BecaId] = retirado;

        var perfiles = Generar(new[] { new ProgramaParaElReporte(Guid.NewGuid(), 1000m, 0, 0, becas) }, consentimientos).Valor
            .Contenido.Perfiles;

        perfiles.Should().HaveCount(4);
        perfiles.Should().ContainEquivalentOf(new { Nombre = "Becario 0", Universidad = (string?)null, Carrera = (string?)null,
            Promedio = (decimal?)null, Testimonio = (string?)null });
        perfiles.Should().ContainEquivalentOf(new { Nombre = (string?)null, Carrera = "Ingeniería", Promedio = (decimal?)16m });
        perfiles.Should().ContainEquivalentOf(new { Nombre = (string?)null, Testimonio = "Gracias" });
    }

    [Fact]
    public void FA_2_SinConsentimientosElReporteIndicaQueNoHayPerfiles()
    {
        var contenido = Generar(new[] { new ProgramaParaElReporte(Guid.NewGuid(), 1000m, 0, 0, Becas(6, "UCV", "Ingeniería")) }).Valor
            .Contenido;

        contenido.Perfiles.Should().BeEmpty();
        contenido.AvisoDePerfiles.Should().Be(ContenidoDelReporte.SinPerfiles);
    }

    [Fact]
    public void CA_68_4_UnaCarreraConDosBecariosVaEnOtras()
    {
        var becas = Becas(20, "UCV", "Ingeniería").Concat(Becas(8, "UCV", "Medicina")).Concat(Becas(2, "UCV", "Arquitectura")).ToList();

        var carreras = Generar(new[] { new ProgramaParaElReporte(Guid.NewGuid(), 1000m, 0, 0, becas) }).Valor
            .Contenido.Programas.Single().PorCarrera;

        carreras.Select(c => c.Nombre).Should().NotContain("Arquitectura").And.Contain(PoliticaDeAnonimizacion.Otras);
        carreras.Sum(c => c.Becarios).Should().Be(30);
    }

    [Fact]
    public void Generar_UmbralTresYUniversidadDeCuatro_ApareceSola()
    {
        var becas = Becas(10, "UCV", "Ingeniería").Concat(Becas(4, "ULA", "Ingeniería")).ToList();

        Generar(new[] { new ProgramaParaElReporte(Guid.NewGuid(), 1000m, 0, 0, becas) }, umbral: 3).Valor
            .Contenido.Programas.Single().PorUniversidad.Should().Contain(new GrupoDelReporte("ULA", 4));
    }

    [Theory]
    [InlineData(new[] { 10, 7, 2 }, new[] { "A:10", "Otras:9" })]
    [InlineData(new[] { 10, 3, 3 }, new[] { "A:10", "Otras:6" })]
    [InlineData(new[] { 2, 1 }, new[] { "Otras:3" })]
    public void OtrasPorDebajoDelUmbralAbsorbeAlGrupoMasPequeno(int[] cantidades, string[] esperado)
    {
        var grupos = cantidades.Select((n, i) => new GrupoDelReporte(((char)('A' + i)).ToString(), n));

        PoliticaDeAnonimizacion.Agrupar(grupos, 5).Select(g => $"{g.Nombre}:{g.Becarios}").Should().Equal(esperado);
    }

    [Fact]
    public void Generar_PromedioConMenosBecariosQueElUmbral_NoSeMuestra() =>
        Generar(new[] { new ProgramaParaElReporte(Guid.NewGuid(), 1000m, 0, 0, Becas(3, "UCV", "Ingeniería")) }).Valor
            .Contenido.Programas.Single().PromedioAgregado.Should().BeNull();

    [Fact]
    public void Generar_UmbralPorDefecto_ConservaGrupoDeCincoYAgrupaMenoresEnOtras()
    {
        // Arrange
        var becas = Becas(10, "UCV", "Ingeniería")
            .Concat(Becas(5, "UCAB", "Derecho"))
            .Concat(Becas(3, "ULA", "Medicina"))
            .Concat(Becas(2, "USB", "Física"))
            .ToList();
        var programa = new ProgramaParaElReporte(Guid.NewGuid(), 1000m, 0, 0, becas);

        // Act
        var universidades = Generar(new[] { programa }, umbral: PoliticaDeAnonimizacion.UmbralPorDefecto)
            .Valor.Contenido.Programas.Single().PorUniversidad;

        // Assert
        universidades.Should().Equal(
            new GrupoDelReporte("UCV", 10),
            new GrupoDelReporte("UCAB", 5),
            new GrupoDelReporte(PoliticaDeAnonimizacion.Otras, 5));
        universidades.Select(g => g.Nombre).Should().NotContain("ULA").And.NotContain("USB");
    }

    [Fact]
    public void Generar_Tasas_SeCalculanSobreLosBecariosDelPrograma()
    {
        var becas = Becas(10, "UCV", "Ingeniería");
        becas[0] = becas[0] with { Renovada = true };
        becas[1] = becas[1] with { Renovada = true };
        becas[2] = becas[2] with { Revocada = true };

        var resumen = Generar(new[] { new ProgramaParaElReporte(Guid.NewGuid(), 1000m, 0, 0, becas) }).Valor.Contenido.Programas.Single();

        (resumen.TasaDeRenovacion, resumen.TasaDeRevocacion, resumen.TasaDeConclusion).Should().Be((20m, 10m, 0m));
    }

    [Fact]
    public void FA_3_SinAportesNiBecariosNoHayReporte()
    {
        Generar(Array.Empty<ProgramaParaElReporte>()).Error.Should().Be(ImpactoErrors.SinDatos);
        Generar(new[] { new ProgramaParaElReporte(Guid.NewGuid(), 0, 0, 0, Array.Empty<BecaParaElReporte>()) }).Error
            .Should().Be(ImpactoErrors.SinDatos);
    }

    [Fact]
    public void CA_68_5_EnviarRegistraUsuarioDonantePeriodoYArchivo()
    {
        var reporte = Generar(new[] { new ProgramaParaElReporte(Guid.NewGuid(), 1000m, 0, 0, Becas(6, "UCV", "Ingeniería")) }).Valor;
        reporte.LimpiarEventos();

        reporte.MarcarEnviado("contacto@amiga.org", "https://enlace", Corte.AddDays(30), Direccion, Corte).EsExito.Should().BeTrue();

        reporte.Estado.Should().Be(EstadoDeReporte.Enviado);
        var enviado = reporte.EventosPendientes.Should().ContainSingle().Which.Should().BeOfType<ReporteDeImpactoEnviado>().Subject;
        (enviado.EnviadoPor, enviado.DonanteId, enviado.Periodo, enviado.Archivo).Should()
            .Be((Direccion.Valor, Donante, "2026-2", reporte.NombreDelArchivo));
    }

    [Fact]
    public void FA_4_SinCorreoQuedaParaDescargarConElAviso()
    {
        var reporte = Generar(new[] { new ProgramaParaElReporte(Guid.NewGuid(), 1000m, 0, 0, Becas(6, "UCV", "Ingeniería")) }).Valor;

        reporte.MarcarSinEnvio(ImpactoErrors.SinCorreo.Descripcion, Direccion, Corte);

        reporte.Estado.Should().Be(EstadoDeReporte.GeneradoSinEnvio);
        reporte.Aviso.Should().Contain("actualice el contacto");
        reporte.EventosPendientes.Last().Should().BeOfType<ReporteDeImpactoGeneradoSinEnvio>();
    }

    [Fact]
    public void CancelarProgramacion_YaCancelada_SeRechaza()
    {
        var programacion = ProgramacionDeReporteDeImpacto.Crear(Donante, new[] { Guid.NewGuid() }, "Amiga", "a@b.org", Direccion, Corte).Valor;

        programacion.Cancelar(Direccion, Corte).EsExito.Should().BeTrue();
        programacion.Cancelar(Direccion, Corte).Error.Should().Be(ImpactoErrors.ProgramacionInactiva);
    }
}
