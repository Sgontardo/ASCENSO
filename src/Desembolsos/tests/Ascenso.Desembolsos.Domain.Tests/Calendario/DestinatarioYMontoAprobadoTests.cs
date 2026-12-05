using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Domain.Tests.Calendario;

public class DestinatarioYMontoAprobadoTests
{
    [Fact]
    public void ParaBecario_guarda_tipo_e_id()
    {
        var becario = BecarioId.Nuevo();

        var d = Destinatario.ParaBecario(becario);

        d.Tipo.Should().Be(TipoDeDestinatario.Becario);
        d.Id.Should().Be(becario.Valor);
    }

    [Fact]
    public void ParaUniversidad_guarda_tipo_e_id()
    {
        var universidad = UniversidadId.Nuevo();

        var d = Destinatario.ParaUniversidad(universidad);

        d.Tipo.Should().Be(TipoDeDestinatario.UniversidadAliada);
        d.Id.Should().Be(universidad.Valor);
    }

    [Fact]
    public void Igualdad_es_por_tipo_e_id()
    {
        var id = Guid.NewGuid();

        Destinatario.ParaBecario(new BecarioId(id)).Should().Be(Destinatario.ParaBecario(new BecarioId(id)));
        Destinatario.ParaBecario(new BecarioId(id)).Should().NotBe(Destinatario.ParaUniversidad(new UniversidadId(id)));
    }

    [Fact]
    public void MontoAprobado_positivo_es_valido()
    {
        var r = MontoAprobado.Crear(Dinero.Crear(1200m, "USD").Valor, PeriodoAcademico.Crear("2026-1").Valor);

        r.EsExito.Should().BeTrue();
        r.Valor.Monto.Monto.Should().Be(1200m);
    }

    [Fact]
    public void MontoAprobado_cero_falla()
    {
        var r = MontoAprobado.Crear(Dinero.Cero("USD"), PeriodoAcademico.Crear("2026-1").Valor);

        r.EsFallo.Should().BeTrue();
        r.Error.Codigo.Should().Be("MontoAprobado.NoPositivo");
    }
}
