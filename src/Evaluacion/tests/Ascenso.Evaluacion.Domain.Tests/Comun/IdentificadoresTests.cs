using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Domain.Tests.Comun;

public class IdentificadoresTests
{
    [Fact]
    public void DosIds_ConElMismoGuid_SonIguales()
    {
        var guid = Guid.NewGuid();

        new ProgramaId(guid).Should().Be(new ProgramaId(guid));
    }

    [Fact]
    public void DosIds_ConDistintoGuid_SonDistintos()
    {
        ProgramaId.Nuevo().Should().NotBe(ProgramaId.Nuevo());
    }

    [Fact]
    public void IdsDeDistintoTipo_NoSeConfunden()
    {
        var guid = Guid.NewGuid();
        object programa = new ProgramaId(guid);
        object usuario = new UsuarioId(guid);

        programa.Equals(usuario).Should().BeFalse();
    }

    [Fact]
    public void TodosLosIds_ExponenSuValor()
    {
        var guid = Guid.NewGuid();

        new UsuarioId(guid).Valor.Should().Be(guid);
        new CicloId(guid).Valor.Should().Be(guid);
        new PostulacionId(guid).Valor.Should().Be(guid);
        new EvaluacionId(guid).Valor.Should().Be(guid);
    }
}
