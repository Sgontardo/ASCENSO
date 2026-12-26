using Ascenso.Postulaciones.Domain.DobleBeneficio;

namespace Ascenso.Postulaciones.Domain.Tests.DobleBeneficio;

public sealed class PoliticaDobleBeneficioTests
{
    private static readonly Guid ProgramaDestinoId = Guid.NewGuid();

    private static DestinoDePostulacion Destino(
        string periodo = "2026-1",
        TipoCobertura cobertura = TipoCobertura.Parcial,
        bool permiteAcumulacion = false) =>
        new(ProgramaDestinoId, periodo, cobertura, permiteAcumulacion);

    private static BecaExistente Beca(
        EstadoBeca estado = EstadoBeca.Activa,
        TipoCobertura cobertura = TipoCobertura.Parcial,
        string periodo = "2026-1",
        string nombrePrograma = "Talento UCAB") =>
        new(Guid.NewGuid(), Guid.NewGuid(), nombrePrograma, periodo, cobertura, estado);

    [Fact]
    public void ReglaAComparaElIdDelPeriodoYUsaElCodigoDelCicloEnElMensaje()
    {
        var periodoId = Guid.NewGuid();
        var beca = Beca(periodo: periodoId.ToString()) with { PeriodoAcademicoId = periodoId };
        var destino = Destino() with { PeriodoAcademicoId = periodoId };

        var resultado = PoliticaDobleBeneficio.Evaluar([beca], destino);

        resultado.ReglaBloqueo.Should().Be(ReglaDobleBeneficio.A);
        resultado.MensajeBloqueo.Should().Contain("2026-1");
    }

    [Fact]
    public void Sin_becas_vigentes_permite_postular_CA02_1()
    {
        var resultado = PoliticaDobleBeneficio.Evaluar(Array.Empty<BecaExistente>(), Destino());

        resultado.Permitido.Should().BeTrue();
        resultado.ConAcumulacion.Should().BeFalse();
        resultado.ReglaBloqueo.Should().BeNull();
    }

    [Theory]
    [InlineData(EstadoBeca.Concluida)]
    [InlineData(EstadoBeca.Revocada)]
    public void Becas_concluidas_o_revocadas_no_cuentan_CA02_5(EstadoBeca estado)
    {
        var becas = new[] { Beca(estado: estado, cobertura: TipoCobertura.Completa, periodo: "2026-1") };

        var resultado = PoliticaDobleBeneficio.Evaluar(becas, Destino(cobertura: TipoCobertura.Completa));

        resultado.Permitido.Should().BeTrue();
    }

    [Fact]
    public void Beca_suspendida_si_cuenta_y_bloquea_CA02_6()
    {
        var beca = Beca(estado: EstadoBeca.Suspendida, periodo: "2026-1");

        var resultado = PoliticaDobleBeneficio.Evaluar(new[] { beca }, Destino(periodo: "2026-1", permiteAcumulacion: false));

        resultado.Permitido.Should().BeFalse();
        resultado.ReglaBloqueo.Should().Be(ReglaDobleBeneficio.A);
        resultado.BecaCausanteId.Should().Be(beca.BecaId);
    }

    [Fact]
    public void Regla_A_mismo_periodo_sin_acumulacion_bloquea_con_mensaje_CA02_2()
    {
        var beca = Beca(estado: EstadoBeca.Activa, periodo: "2026-1", nombrePrograma: "Talento UCAB");

        var resultado = PoliticaDobleBeneficio.Evaluar(new[] { beca }, Destino(periodo: "2026-1", permiteAcumulacion: false));

        resultado.Permitido.Should().BeFalse();
        resultado.ReglaBloqueo.Should().Be(ReglaDobleBeneficio.A);
        resultado.MensajeBloqueo.Should().Contain("2026-1").And.Contain("Talento UCAB");
    }

    [Fact]
    public void Regla_A_otro_periodo_no_bloquea()
    {
        var beca = Beca(estado: EstadoBeca.Activa, cobertura: TipoCobertura.Parcial, periodo: "2025-2");

        var resultado = PoliticaDobleBeneficio.Evaluar(new[] { beca }, Destino(periodo: "2026-1", cobertura: TipoCobertura.Parcial, permiteAcumulacion: false));

        resultado.Permitido.Should().BeTrue();
    }

    [Fact]
    public void Acumulacion_permitida_marca_beca_acumulada_CA02_3()
    {
        var beca = Beca(estado: EstadoBeca.Activa, cobertura: TipoCobertura.Parcial, periodo: "2026-1");

        var resultado = PoliticaDobleBeneficio.Evaluar(new[] { beca }, Destino(periodo: "2026-1", cobertura: TipoCobertura.Parcial, permiteAcumulacion: true));

        resultado.Permitido.Should().BeTrue();
        resultado.ConAcumulacion.Should().BeTrue();
        resultado.BecaCausanteId.Should().Be(beca.BecaId);
    }

    [Fact]
    public void Regla_B_dos_coberturas_completas_en_otro_periodo_bloquea_CA02_4_RD106()
    {
        var beca = Beca(estado: EstadoBeca.Renovada, cobertura: TipoCobertura.Completa, periodo: "2025-2");

        var resultado = PoliticaDobleBeneficio.Evaluar(new[] { beca }, Destino(periodo: "2026-1", cobertura: TipoCobertura.Completa, permiteAcumulacion: true));

        resultado.Permitido.Should().BeFalse();
        resultado.ReglaBloqueo.Should().Be(ReglaDobleBeneficio.B);
        resultado.BecaCausanteId.Should().Be(beca.BecaId);
    }

    [Fact]
    public void Si_se_violan_ambas_reglas_informa_Regla_B_RD108()
    {
        var beca = Beca(estado: EstadoBeca.Activa, cobertura: TipoCobertura.Completa, periodo: "2026-1");

        var resultado = PoliticaDobleBeneficio.Evaluar(new[] { beca }, Destino(periodo: "2026-1", cobertura: TipoCobertura.Completa, permiteAcumulacion: false));

        resultado.Permitido.Should().BeFalse();
        resultado.ReglaBloqueo.Should().Be(ReglaDobleBeneficio.B);
    }
}
