using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Domain.Tests.Comun;

public class IdentificadoresTests
{
    [Fact]
    public void DosIds_ConElMismoGuid_SonIguales()
    {
        var guid = Guid.NewGuid();

        new BecarioId(guid).Should().Be(new BecarioId(guid));
        new BecaId(guid).Should().Be(new BecaId(guid));
        new UsuarioId(guid).Should().Be(new UsuarioId(guid));
    }

    [Fact]
    public void DosIds_ConDistintoGuid_SonDistintos()
    {
        BecarioId.Nuevo().Should().NotBe(BecarioId.Nuevo());
        BecaId.Nuevo().Should().NotBe(BecaId.Nuevo());
        UsuarioId.Nuevo().Should().NotBe(UsuarioId.Nuevo());
    }

    [Fact]
    public void Identificadores_DeDistintoTipo_NoSeConfunden()
    {
        var guid = Guid.NewGuid();
        object becario = new BecarioId(guid);
        object beca = new BecaId(guid);
        object usuario = new UsuarioId(guid);

        becario.Equals(beca).Should().BeFalse();
        becario.Equals(usuario).Should().BeFalse();
        beca.Equals(usuario).Should().BeFalse();
    }

    [Fact]
    public void Identificadores_AlCrearse_ExponenSuValor()
    {
        var guid = Guid.NewGuid();

        new BecarioId(guid).Valor.Should().Be(guid);
        new BecaId(guid).Valor.Should().Be(guid);
        new UsuarioId(guid).Valor.Should().Be(guid);
    }

    [Fact]
    public void Ids_ConGuidVacio_LanzanExcepcion()
    {
        var crearBecario = () => new BecarioId(Guid.Empty);
        var crearBeca = () => new BecaId(Guid.Empty);
        var crearUsuario = () => new UsuarioId(Guid.Empty);

        crearBecario.Should().Throw<ArgumentException>();
        crearBeca.Should().Throw<ArgumentException>();
        crearUsuario.Should().Throw<ArgumentException>();
    }
}
