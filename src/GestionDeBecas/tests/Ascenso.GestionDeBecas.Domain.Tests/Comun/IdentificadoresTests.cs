using Ascenso.GestionDeBecas.Domain.Comun;

namespace Ascenso.GestionDeBecas.Domain.Tests.Comun;

public class IdentificadoresTests
{
    public static IEnumerable<object[]> ConstructoresConGuidVacio() => new[]
    {
        new object[] { (Action)(() => _ = new BecaId(Guid.Empty)) },
        new object[] { (Action)(() => _ = new BecarioId(Guid.Empty)) },
        new object[] { (Action)(() => _ = new PersonaId(Guid.Empty)) },
        new object[] { (Action)(() => _ = new ProgramaId(Guid.Empty)) },
        new object[] { (Action)(() => _ = new OfertaId(Guid.Empty)) },
        new object[] { (Action)(() => _ = new UniversidadId(Guid.Empty)) },
    };

    [Theory]
    [MemberData(nameof(ConstructoresConGuidVacio))]
    public void Un_identificador_no_admite_guid_vacio(Action crear)
        => crear.Should().Throw<ArgumentException>();

    [Fact]
    public void Dos_identificadores_con_el_mismo_guid_son_iguales()
    {
        var guid = Guid.NewGuid();

        new BecaId(guid).Should().Be(new BecaId(guid));
        new BecaId(guid).Valor.Should().Be(guid);
        new BecaId(guid).ToString().Should().Be(guid.ToString());
    }

    [Fact]
    public void Nuevo_genera_identificadores_distintos()
        => BecaId.Nuevo().Should().NotBe(BecaId.Nuevo());
}
