using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Desembolsos.Application.Tests.Calendario;

public class RegistroDelPlanificadorTests
{
    [Theory]
    [InlineData(ModalidadDePago.Mensual)]
    [InlineData(ModalidadDePago.PorSemestre)]
    [InlineData(ModalidadDePago.PagoDirectoALaUniversidad)]
    public void AgregarAplicacion_registra_un_planificador_con_las_tres_modalidades(ModalidadDePago modalidad)
    {
        using var proveedor = new ServiceCollection().AgregarAplicacion().BuildServiceProvider();
        var planificador = proveedor.GetRequiredService<PlanificadorDeCalendario>();

        var aprobado = MontoAprobado.Crear(
            Dinero.Crear(1200m, "USD").Valor, PeriodoAcademico.Crear("2026-1").Valor).Valor;
        var periodo = PeriodoDelCalendario.Crear(
            aprobado.Periodo, new DateOnly(2026, 3, 1), new DateOnly(2026, 6, 30)).Valor;

        var r = planificador.Proponer(modalidad, aprobado, periodo,
            new DestinosDePago(BecarioId.Nuevo(), UniversidadId.Nuevo()));

        r.EsExito.Should().BeTrue();
    }
}
