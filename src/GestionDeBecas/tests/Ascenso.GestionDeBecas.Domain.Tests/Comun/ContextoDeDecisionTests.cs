using Ascenso.GestionDeBecas.Domain.Comun;

namespace Ascenso.GestionDeBecas.Domain.Tests.Comun;

public class ContextoDeDecisionTests
{
    private static readonly Guid Actor = Guid.NewGuid();
    private static readonly DateTimeOffset Ahora = new(2026, 12, 7, 15, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Crear_con_datos_validos()
    {
        var c = ContextoDeDecision.Crear(Actor, " Coordinador ", Ahora, " Compromiso aprobado ").Valor;

        c.ActorId.Should().Be(Actor);
        c.Rol.Should().Be("Coordinador");
        c.Instante.Should().Be(Ahora);
        c.Justificacion.Should().Be("Compromiso aprobado");
    }

    [Theory]
    [InlineData("Sistema")]
    [InlineData("Integracion")]
    [InlineData("coordinador-programa")]
    public void Rol_admite_cualquier_texto_no_vacio(string rol)
        => ContextoDeDecision.Crear(Actor, rol, Ahora, "motivo").EsExito.Should().BeTrue();

    [Fact]
    public void Actor_vacio_falla()
        => ContextoDeDecision.Crear(Guid.Empty, "Sistema", Ahora, "motivo").Error
            .Should().Be(ContextoDeDecisionErrors.ActorRequerido);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Rol_vacio_falla(string? rol)
        => ContextoDeDecision.Crear(Actor, rol, Ahora, "motivo").Error
            .Should().Be(ContextoDeDecisionErrors.RolRequerido);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Justificacion_vacia_falla(string? justificacion)
        => ContextoDeDecision.Crear(Actor, "Sistema", Ahora, justificacion).Error
            .Should().Be(ContextoDeDecisionErrors.JustificacionRequerida);

    [Fact]
    public void Instante_por_defecto_falla()
        => ContextoDeDecision.Crear(Actor, "Sistema", default, "motivo").Error
            .Should().Be(ContextoDeDecisionErrors.InstanteRequerido);

    [Fact]
    public void Es_un_value_object()
        => ContextoDeDecision.Crear(Actor, "Sistema", Ahora, "motivo").Valor
            .Should().Be(ContextoDeDecision.Crear(Actor, "Sistema", Ahora, "motivo").Valor);
}
