using Ascenso.Desembolsos.Domain.Calendario;
using static Ascenso.Desembolsos.Domain.Tests.Calendario.DatosDePrueba;

namespace Ascenso.Desembolsos.Domain.Tests.Calendario;

public class PlanificadorDeCalendarioTests
{
    private static PlanificadorDeCalendario Completo() => new(new IEstrategiaDeCalendario[]
    {
        new EstrategiaMensual(), new EstrategiaPorSemestre(), new EstrategiaPagoDirectoALaUniversidad()
    });

    [Fact]
    public void Elige_la_estrategia_mensual()
    {
        var r = Completo().Proponer(ModalidadDePago.Mensual, Aprobado(1200m), PeriodoDeCuatroMeses(), Destinos());

        r.Valor.Should().HaveCount(4);
    }

    [Fact]
    public void Elige_la_estrategia_por_semestre()
    {
        var r = Completo().Proponer(ModalidadDePago.PorSemestre, Aprobado(1200m), PeriodoDeCuatroMeses(), Destinos());

        r.Valor.Should().ContainSingle();
    }

    [Fact]
    public void Elige_la_estrategia_de_pago_directo()
    {
        var r = Completo().Proponer(
            ModalidadDePago.PagoDirectoALaUniversidad, Aprobado(1200m), PeriodoDeCuatroMeses(), Destinos());

        r.Valor.Single().Destinatario.Should().Be(Destinatario.ParaUniversidad(Universidad));
    }

    [Fact]
    public void Modalidad_sin_estrategia_registrada_falla()
    {
        var planificador = new PlanificadorDeCalendario(new IEstrategiaDeCalendario[] { new EstrategiaMensual() });

        var r = planificador.Proponer(ModalidadDePago.PorSemestre, Aprobado(1200m), PeriodoDeCuatroMeses(), Destinos());

        r.EsFallo.Should().BeTrue();
        r.Error.Codigo.Should().Be("Planificacion.ModalidadNoSoportada");
    }

    [Fact]
    public void Dos_estrategias_para_la_misma_modalidad_son_un_error_de_configuracion()
    {
        var accion = () => new PlanificadorDeCalendario(new IEstrategiaDeCalendario[]
        {
            new EstrategiaMensual(), new EstrategiaMensual()
        });

        accion.Should().Throw<ArgumentException>();
    }
}
