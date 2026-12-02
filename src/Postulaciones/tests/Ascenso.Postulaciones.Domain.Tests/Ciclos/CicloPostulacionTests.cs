using Ascenso.Postulaciones.Domain.Ciclos;

namespace Ascenso.Postulaciones.Domain.Tests.Ciclos;

public sealed class CicloPostulacionTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 3, 1, 12, 0, 0, TimeSpan.Zero);

    private static VentanaCiclo VentanaValida() =>
        VentanaCiclo.Crear(Ahora.AddDays(1), Ahora.AddDays(10), Ahora.AddDays(15), Ahora).Valor;

    private static ElegibilidadHeredada ElegibilidadDemo() =>
        new(new[] { Guid.NewGuid() }, new[] { Guid.NewGuid() }, "Completa", "4 semestres");

    private static IReadOnlyList<DocumentoRequerido> DocsValidos() =>
        new[] { new DocumentoRequerido("Constancia de inscripción o admisión", true) };

    [Fact]
    public void Publicar_en_programa_vigente_crea_ciclo_Programado_CA03_1()
    {
        var resultado = CicloPostulacion.Publicar(
            Guid.NewGuid(), "Vigente", "2026-1", VentanaValida(),
            Cupo.Crear(10, 20).Valor, CriteriosAdicionales.Crear(15m, 500m).Valor,
            DocsValidos(), ElegibilidadDemo(), Ahora);

        resultado.EsExitoso.Should().BeTrue();
        resultado.Valor.Estado.Should().Be(EstadoCiclo.Programado);
        resultado.Valor.Eventos.Should().ContainSingle().Which.Should().BeOfType<CicloDePostulacionPublicado>();
    }

    [Fact]
    public void Publicar_con_apertura_inmediata_crea_ciclo_Abierto_RD109()
    {
        var ventana = VentanaCiclo.Crear(Ahora, Ahora.AddDays(10), Ahora.AddDays(15), Ahora, aperturaInmediata: true).Valor;
        var resultado = CicloPostulacion.Publicar(
            Guid.NewGuid(), "Vigente", "2026-1", ventana,
            Cupo.Crear(10, 20).Valor, CriteriosAdicionales.Crear(null, null).Valor,
            DocsValidos(), ElegibilidadDemo(), Ahora, aperturaInmediata: true);

        resultado.EsExitoso.Should().BeTrue();
        resultado.Valor.Estado.Should().Be(EstadoCiclo.Abierto);
        resultado.Valor.AdmiteEnvio(Ahora).Should().BeTrue();
    }

    [Fact]
    public void Abrir_y_Cerrar_son_idempotentes_CA03_2()
    {
        var ciclo = CicloPostulacion.Publicar(
            Guid.NewGuid(), "Vigente", "2026-1", VentanaValida(),
            Cupo.Crear(10, 20).Valor, CriteriosAdicionales.Crear(null, null).Valor,
            DocsValidos(), ElegibilidadDemo(), Ahora).Valor;
        ciclo.ExtraerEventos();

        ciclo.Abrir(Ahora.AddDays(1));
        ciclo.Abrir(Ahora.AddDays(1));
        ciclo.Eventos.Should().ContainSingle().Which.Should().BeOfType<CicloDePostulacionAbierto>();

        ciclo.ExtraerEventos();
        ciclo.Cerrar(Ahora.AddDays(10));
        ciclo.Cerrar(Ahora.AddDays(10));
        ciclo.Eventos.Should().ContainSingle().Which.Should().BeOfType<CicloDePostulacionCerrado>();
    }

    [Fact]
    public void No_permite_editar_en_Abierto_CA03_6()
    {
        var ciclo = CicloPostulacion.Publicar(
            Guid.NewGuid(), "Vigente", "2026-1", VentanaValida(),
            Cupo.Crear(10, 20).Valor, CriteriosAdicionales.Crear(null, null).Valor,
            DocsValidos(), ElegibilidadDemo(), Ahora).Valor;
        ciclo.Abrir(Ahora.AddDays(1));

        var mod = ciclo.Modificar(VentanaValida(), Cupo.Crear(5, 20).Valor, CriteriosAdicionales.Crear(null, null).Valor, DocsValidos(), Ahora);

        mod.EsFallido.Should().BeTrue();
        mod.Error.Codigo.Should().Be("Ciclo.NoEditable");
    }

    [Fact]
    public void PoliticaVentanaSinSuperposicion_detecta_solapamiento_RD110()
    {
        var v1 = VentanaCiclo.Crear(Ahora.AddDays(1), Ahora.AddDays(10), Ahora.AddDays(15), Ahora).Valor;
        var v2 = VentanaCiclo.Crear(Ahora.AddDays(5), Ahora.AddDays(12), Ahora.AddDays(16), Ahora).Valor;

        var res = PoliticaVentanaSinSuperposicion.Validar(v2, new[] { (Guid.NewGuid(), v1) });

        res.EsFallido.Should().BeTrue();
        res.Error.Codigo.Should().Be("Ciclo.VentanaSuperpuesta");
    }
}
