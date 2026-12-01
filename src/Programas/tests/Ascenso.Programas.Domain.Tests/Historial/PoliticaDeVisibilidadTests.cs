using Ascenso.Programas.Domain.Historial;

namespace Ascenso.Programas.Domain.Tests.Historial;

/// <summary>HU-39 tarea 2.1: visibilidad del historial (FA-2, FA-4, CA-39.4, CA-39.5) y becas vigentes (CA-39.3).</summary>
public class PoliticaDeVisibilidadTests
{
    private static readonly Guid ProgramaA = Guid.NewGuid();
    private static readonly Guid ProgramaB = Guid.NewGuid();

    [Theory]
    [InlineData("Direccion")]
    [InlineData("AdministradorFinanciero")]
    public void DireccionYFinanzas_VenTodoCompleto(string rol)
    {
        var politica = PoliticaDeVisibilidadDelHistorial.Para(rol, []);

        politica.PuedeConsultar.Should().BeTrue();
        politica.VisibilidadDe(ProgramaB).Should().Be(VisibilidadDelHistorial.Completa);
    }

    [Fact]
    public void CA394_Coordinador_CompletoEnLosSuyos_LimitadoEnLosDemas()
    {
        var politica = PoliticaDeVisibilidadDelHistorial.Para("Coordinador", [ProgramaA]);

        politica.PuedeConsultar.Should().BeTrue();
        politica.VisibilidadDe(ProgramaA).Should().Be(VisibilidadDelHistorial.Completa);
        politica.VisibilidadDe(ProgramaB).Should().Be(VisibilidadDelHistorial.Limitada);
    }

    [Theory]
    [InlineData("MiembroDelComite")]
    [InlineData("Postulante")]
    [InlineData(null)]
    public void CA395_OtrosRoles_Denegados(string? rol)
    {
        var politica = PoliticaDeVisibilidadDelHistorial.Para(rol, [ProgramaA]);

        politica.PuedeConsultar.Should().BeFalse();
        politica.VisibilidadDe(ProgramaA).Should().Be(VisibilidadDelHistorial.Denegada);
    }

    [Theory]
    [InlineData("Otorgada", true)]
    [InlineData("Activa", true)]
    [InlineData("Suspendida", true)]
    [InlineData("Renovada", true)]
    [InlineData("Concluida", false)]
    [InlineData("Revocada", false)]
    public void CA393_BecasVigentes(string estado, bool vigente)
        => EstadosDeBeca.EsVigente(estado).Should().Be(vigente);
}
