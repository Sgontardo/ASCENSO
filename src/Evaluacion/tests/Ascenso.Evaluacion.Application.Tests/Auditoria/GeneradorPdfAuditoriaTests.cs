using System.Text;
using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.Auditoria;

namespace Ascenso.Evaluacion.Application.Tests.Auditoria;

/// <summary>
/// Generador PDF de documentos de auditoría (Tarea 5.3): PDF 1.4 puro, determinista, con escape y sin datos
/// sensibles (RD-25).
/// </summary>
public class GeneradorPdfAuditoriaTests
{
    private static readonly DateTimeOffset Momento = new(2026, 12, 20, 15, 0, 0, TimeSpan.Zero);

    private static ActaDelComite Acta() => new(
        CicloId: Guid.Parse("8a2c5d10-3b4e-4f61-8c70-0000000026a1"),
        ProgramaId: Guid.Parse("8a2c5d10-3b4e-4f61-8c70-00000000c0a1"),
        ConsolidadoEn: Momento,
        EmitidoEn: Momento.AddHours(1),
        CupoDelCiclo: 2,
        PresupuestoDisponible: 5000m,
        UltimaPosicionDentro: 1,
        CupoUsado: 1,
        PresupuestoUsado: 1000m,
        Posiciones:
        [
            new PosicionDelActa(1, Guid.Parse("8a2c5d10-3b4e-4f61-8c70-0000000026b1"), 90.50m, "DentroDelCorte")
        ],
        DiscrepanciasResueltas: 1,
        CasosLimiteResueltos: 1);

    private static CasoLimiteDelComite CasoLimite(string justificacion = "Seleccion por trayectoria") => new(
        CasoLimiteId: Guid.Parse("8a2c5d10-3b4e-4f61-8c70-0000000026c1"),
        CicloId: Guid.Parse("8a2c5d10-3b4e-4f61-8c70-0000000026a1"),
        ProgramaId: Guid.Parse("8a2c5d10-3b4e-4f61-8c70-00000000c0a1"),
        Tipo: "Empate",
        CuposEnDisputa: 1,
        PresupuestoRestante: 4000m,
        DecisorId: Guid.Parse("8a2c5d10-3b4e-4f61-8c70-00000000d0a1"),
        Rol: "Coordinador",
        ResueltoEn: Momento,
        Seleccionadas: [Guid.Parse("8a2c5d10-3b4e-4f61-8c70-0000000026b1")],
        JustificacionGeneral: "Decision del comite",
        Justificaciones:
        [
            new JustificacionDeCasoLimite(Guid.Parse("8a2c5d10-3b4e-4f61-8c70-0000000026b1"), justificacion)
        ]);

    [Fact]
    public void Acta_GeneraPdf14ConLosDatosDelRankingEmitido_SinDatosSensibles()
    {
        var bytes = new GeneradorPdfAuditoria().GenerarActa(Acta());
        var texto = Encoding.Latin1.GetString(bytes);

        texto.Should().StartWith("%PDF-1.4").And.EndWith("%%EOF\n");
        texto.Should().Contain("xref").And.Contain("startxref");
        texto.Should().Contain("8a2c5d10-3b4e-4f61-8c70-0000000026a1")
            .And.Contain("8a2c5d10-3b4e-4f61-8c70-00000000c0a1")
            .And.Contain("8a2c5d10-3b4e-4f61-8c70-0000000026b1")
            .And.Contain("90.50")
            .And.Contain("DentroDelCorte");
        texto.ToLowerInvariant().Should().NotContain("identificacion")
            .And.NotContain("ingresofamiliar")
            .And.NotContain("composicionfamiliar");
    }

    [Fact]
    public void CasoLimite_GeneraPdf14ConLaDecisionYJustificaciones_SinDatosSensibles()
    {
        var bytes = new GeneradorPdfAuditoria().GenerarCasoLimite(CasoLimite());
        var texto = Encoding.Latin1.GetString(bytes);

        texto.Should().StartWith("%PDF-1.4").And.EndWith("%%EOF\n");
        texto.Should().Contain("8a2c5d10-3b4e-4f61-8c70-0000000026c1")
            .And.Contain("Empate")
            .And.Contain("Seleccion por trayectoria")
            .And.Contain("Decision del comite");
        texto.ToLowerInvariant().Should().NotContain("identificacion")
            .And.NotContain("ingresofamiliar")
            .And.NotContain("composicionfamiliar");
    }

    [Fact]
    public void TextoConParentesisYBarras_SeEscapaEnElPdf()
    {
        var bytes = new GeneradorPdfAuditoria().GenerarCasoLimite(CasoLimite(@"Motivo (urgente) \ acta"));
        var texto = Encoding.Latin1.GetString(bytes);

        texto.Should().Contain(@"Motivo \(urgente\) \\ acta");
    }
}
