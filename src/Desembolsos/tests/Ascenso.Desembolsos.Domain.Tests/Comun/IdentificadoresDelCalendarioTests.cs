using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Domain.Tests.Comun;

public class IdentificadoresDelCalendarioTests
{
    [Fact]
    public void Los_ids_rechazan_guid_vacio()
    {
        ((Action)(() => new CalendarioId(Guid.Empty))).Should().Throw<ArgumentException>();
        ((Action)(() => new DesembolsoId(Guid.Empty))).Should().Throw<ArgumentException>();
        ((Action)(() => new UniversidadId(Guid.Empty))).Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Nuevo_genera_ids_distintos_y_validos()
    {
        CalendarioId.Nuevo().Should().NotBe(CalendarioId.Nuevo());
        DesembolsoId.Nuevo().Valor.Should().NotBe(Guid.Empty);
        UniversidadId.Nuevo().Valor.Should().NotBe(Guid.Empty);
    }
}
