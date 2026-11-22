using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using static Ascenso.Evaluacion.Domain.Tests.Ciclos.CicloDePrueba;

namespace Ascenso.Evaluacion.Domain.Tests.Ciclos;

/// <summary>
/// Alerta de fecha límite de revisión vencida (HU-19 FA-3, RF-26, RD-78).
/// </summary>
public class RegistrarVencimientoDeLaRevisionTests
{
    private static readonly DateTimeOffset DespuesDelLimite = Limite.Valor.AddMinutes(5);

    [Fact]
    public void FA_3_AbiertoVencidoYConPendientes_RegistraEventoYMarcaVencimientoSinCerrar()
    {
        var ciclo = ConRubricaCongelada();

        var resultado = ciclo.RegistrarVencimientoDeLaRevision(pendientes: 2, DespuesDelLimite);

        resultado.EsExito.Should().BeTrue();
        ciclo.Periodo.EstaAbierto.Should().BeTrue();
        ciclo.VencimientoNotificadoEn.Should().Be(DespuesDelLimite);
        var evento = ciclo.EventosPendientes.Should().ContainSingle()
            .Which.Should().BeOfType<FechaLimiteDeRevisionVencida>().Subject;
        evento.CicloId.Should().Be(ciclo.Id);
        evento.ProgramaId.Should().Be(ciclo.ProgramaId);
        evento.FechaLimite.Should().Be(Limite.Valor);
        evento.Pendientes.Should().Be(2);
        evento.OcurridoEn.Should().Be(DespuesDelLimite);
    }

    [Fact]
    public void RD_78_SegundaVez_NoRegistraOtroEvento()
    {
        var ciclo = ConRubricaCongelada();
        ciclo.RegistrarVencimientoDeLaRevision(pendientes: 2, DespuesDelLimite).EsExito.Should().BeTrue();
        ciclo.LimpiarEventos();

        var resultado = ciclo.RegistrarVencimientoDeLaRevision(pendientes: 2, DespuesDelLimite.AddHours(1));

        resultado.EsExito.Should().BeTrue();
        ciclo.VencimientoNotificadoEn.Should().Be(DespuesDelLimite);
        ciclo.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void SinPendientes_NoRegistraEvento()
    {
        var ciclo = ConRubricaCongelada();

        var resultado = ciclo.RegistrarVencimientoDeLaRevision(pendientes: 0, DespuesDelLimite);

        resultado.EsExito.Should().BeTrue();
        ciclo.VencimientoNotificadoEn.Should().BeNull();
        ciclo.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void NoVencido_NoRegistraEvento()
    {
        var ciclo = ConRubricaCongelada();

        var resultado = ciclo.RegistrarVencimientoDeLaRevision(pendientes: 2, Limite.Valor.AddMinutes(-1));

        resultado.EsExito.Should().BeTrue();
        ciclo.VencimientoNotificadoEn.Should().BeNull();
        ciclo.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void Cerrado_NoRegistraEvento()
    {
        var ciclo = ConRubricaCongelada();
        ciclo.CerrarPeriodoDeRevision(AvanceDeRevision.Vacio, UsuarioId.Nuevo(), Ahora.AddDays(1)).EsExito.Should().BeTrue();
        ciclo.LimpiarEventos();

        var resultado = ciclo.RegistrarVencimientoDeLaRevision(pendientes: 2, DespuesDelLimite);

        resultado.EsExito.Should().BeTrue();
        ciclo.VencimientoNotificadoEn.Should().BeNull();
        ciclo.EventosPendientes.Should().BeEmpty();
    }
}
