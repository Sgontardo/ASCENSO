using Ascenso.Reporteria.Domain.Comun;
using Ascenso.Reporteria.Domain.Institucional;

namespace Ascenso.Reporteria.Domain.Tests.Institucional;

public class CalculadoraInstitucionalTests
{
    private static readonly PeriodoInstitucional P1 = new("2026-1", new DateOnly(2026, 1, 1), new DateOnly(2026, 6, 30));
    private static readonly PeriodoInstitucional P2 = new("2026-2", new DateOnly(2026, 7, 1), new DateOnly(2026, 12, 31));
    private static readonly Guid ProgramaA = Guid.NewGuid();
    private static readonly Guid ProgramaB = Guid.NewGuid();
    private static readonly Guid Ucv = Guid.NewGuid();
    private static readonly Guid Usb = Guid.NewGuid();
    private static readonly Guid Ingenieria = Guid.NewGuid();
    private static readonly Guid Medicina = Guid.NewGuid();

    private static HechosInstitucionales Hechos() => new(
        new[]
        {
            new HechoDePostulacion(ProgramaA, Ucv, Ingenieria, "Recibida", new DateOnly(2026, 8, 1)),
            new HechoDePostulacion(ProgramaA, Ucv, Ingenieria, "Otorgada", new DateOnly(2026, 8, 2)),
            new HechoDePostulacion(ProgramaA, Usb, Medicina, "Rechazada", new DateOnly(2026, 8, 3)),
            new HechoDePostulacion(ProgramaB, Usb, Medicina, "Recibida", new DateOnly(2026, 2, 1))
        },
        new[]
        {
            new HechoDeBeca(ProgramaA, Ucv, Ingenieria, "Activa", new DateOnly(2026, 3, 1), null),
            new HechoDeBeca(ProgramaA, Usb, Medicina, "Suspendida", new DateOnly(2026, 3, 1), null),
            new HechoDeBeca(ProgramaB, Usb, Medicina, "Finalizada", new DateOnly(2026, 1, 10), new DateOnly(2026, 5, 30))
        },
        new[]
        {
            new HechoDeAporte(ProgramaA, 10_000m, new DateOnly(2026, 7, 15), null),
            new HechoDeAporte(ProgramaB, 4_000m, new DateOnly(2026, 2, 15), null)
        },
        new[]
        {
            new HechoDeDesembolso(ProgramaA, Ucv, Ingenieria, 1_500m, new DateOnly(2026, 9, 1)),
            new HechoDeDesembolso(ProgramaA, Ucv, Ingenieria, -200m, new DateOnly(2026, 9, 20)),
            new HechoDeDesembolso(ProgramaB, Usb, Medicina, 800m, new DateOnly(2026, 3, 1))
        });

    private static FiltrosInstitucionales Filtros(string periodo = "2026-2", Guid? programa = null, Guid? universidad = null,
        Guid? carrera = null, Agrupacion agrupar = Agrupacion.Ninguna) => new(periodo, programa, universidad, carrera, agrupar);

    [Fact]
    public void UnPeriodo_TotalesSinSuspendidasYConDevolucionesRestadas()
    {
        var c = CalculadoraInstitucional.Calcular(Hechos(), Filtros(), P2, new[] { P1, P2 });

        c.Totales.Postulaciones.Should().Be(3);
        c.Totales.PostulacionesPorEstado.Should().BeEquivalentTo(new Dictionary<string, int> { ["Otorgada"] = 1, ["Recibida"] = 1, ["Rechazada"] = 1 });
        c.Totales.BecariosActivos.Should().Be(1, "la suspendida no cuenta y la finalizada terminó en el periodo anterior");
        c.Totales.PresupuestoGestionado.Should().Be(10_000m);
        c.Totales.PresupuestoDesembolsado.Should().Be(1_300m);
        c.Filas.Should().BeEmpty();
    }

    [Fact]
    public void FiltrarPorCarrera_DejaElGestionadoVacio()
    {
        var c = CalculadoraInstitucional.Calcular(Hechos(), Filtros(carrera: Ingenieria), P2, new[] { P1, P2 });

        c.Totales.Postulaciones.Should().Be(2);
        c.Totales.PresupuestoGestionado.Should().BeNull("los aportes son por programa y no se reparten por carrera");
        c.Totales.PresupuestoDesembolsado.Should().Be(1_300m);
    }

    [Fact]
    public void Calcular_AgrupadoPorUniversidad_DevuelveUnaFilaPorUniversidad()
    {
        var c = CalculadoraInstitucional.Calcular(Hechos(), Filtros(agrupar: Agrupacion.Universidad), P2, new[] { P1, P2 });

        c.Filas.Select(f => f.Clave).Should().BeEquivalentTo(new[] { Ucv.ToString(), Usb.ToString() });
        c.Filas.Single(f => f.Clave == Ucv.ToString()).Totales.Postulaciones.Should().Be(2);
        c.Filas.Should().OnlyContain(f => f.Totales.PresupuestoGestionado == null);
    }

    [Fact]
    public void TodosLosPeriodosAgrupadosPorPeriodo_LaBecaCuentaEnCadaPeriodoVigente()
    {
        var c = CalculadoraInstitucional.Calcular(Hechos(), Filtros(periodo: "todos", agrupar: Agrupacion.Periodo), null, new[] { P1, P2 });

        c.Filas.Select(f => f.Clave).Should().Equal("2026-1", "2026-2");
        var p1 = c.Filas[0].Totales;
        (p1.Postulaciones, p1.BecariosActivos, p1.PresupuestoGestionado, p1.PresupuestoDesembolsado).Should().Be((1, 2, 4_000m, 800m));
        c.Filas[1].Totales.BecariosActivos.Should().Be(1);
        c.Totales.PresupuestoGestionado.Should().Be(14_000m);
    }

    [Fact]
    public void FA_2_SinDatos_TodoEnCero()
    {
        var vacio = new HechosInstitucionales(Array.Empty<HechoDePostulacion>(), Array.Empty<HechoDeBeca>(), Array.Empty<HechoDeAporte>(),
            Array.Empty<HechoDeDesembolso>());

        var c = CalculadoraInstitucional.Calcular(vacio, Filtros(programa: ProgramaA), P2, new[] { P2 });

        (c.Totales.Postulaciones, c.Totales.BecariosActivos, c.Totales.PresupuestoGestionado, c.Totales.PresupuestoDesembolsado)
            .Should().Be((0, 0, 0m, 0m));
    }

    [Fact]
    public void Exportacion_SoloSeCompletaUnaVezYQuedaElEvento()
    {
        var exportacion = ExportacionDeReporte.Solicitar(Filtros(periodo: "todos"), FormatoDeReporte.Csv, UsuarioId.Nuevo(), true,
            DateTimeOffset.UtcNow);

        exportacion.Filtros.EsConsultaGrande.Should().BeTrue();
        exportacion.Completar(DateTimeOffset.UtcNow).EsExito.Should().BeTrue();
        exportacion.Completar(DateTimeOffset.UtcNow).Error.Should().Be(InstitucionalErrors.YaTerminada);
        exportacion.Fallar("x", DateTimeOffset.UtcNow).EsFallo.Should().BeTrue();
        exportacion.EventosPendientes.Should().ContainSingle().Which.Should().BeOfType<ReporteInstitucionalExportado>();
        exportacion.NombreDelArchivo.Should().StartWith("consolidado-institucional-todos-").And.EndWith(".csv");
    }

    [Fact]
    public void Calcular_FiltrosInvalidos_SeRechaza()
    {
        FiltrosInstitucionales.Crear(" ", null, null, null, Agrupacion.Ninguna).Error.Should().Be(InstitucionalErrors.FiltrosInvalidos);
        FiltrosInstitucionales.Crear("2026-2", Guid.Empty, null, null, Agrupacion.Ninguna).EsFallo.Should().BeTrue();
    }
}
