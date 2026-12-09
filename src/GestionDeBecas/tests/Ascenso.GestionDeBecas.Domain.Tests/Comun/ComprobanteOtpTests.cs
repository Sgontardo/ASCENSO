using Ascenso.GestionDeBecas.Domain.Comun;

namespace Ascenso.GestionDeBecas.Domain.Tests.Comun;

/// <summary>Misma firma que Ascenso.Desembolsos.Domain.Comun.ComprobanteOtp (Shared Kernel, decisión 10).</summary>
public class ComprobanteOtpTests
{
    private static readonly Guid Actor = Guid.NewGuid();
    private const string Op = "RevocarBeca";
    private static readonly DateTimeOffset Ahora = new(2026, 12, 7, 10, 0, 0, TimeSpan.Zero);

    private static ComprobanteOtp Crear(string op = Op, Guid? actor = null, string huella = "abc")
        => new(op, actor ?? Actor, huella, Ahora);

    [Fact]
    public void Expone_los_datos_del_comprobante()
    {
        var c = Crear();

        c.Operacion.Should().Be(Op);
        c.ActorId.Should().Be(Actor);
        c.Huella.Should().Be("abc");
        c.ValidadoEn.Should().Be(Ahora);
    }

    [Fact]
    public void Exigir_coincidente_es_exito()
        => Crear().Exigir(Op, Actor, "abc").EsExito.Should().BeTrue();

    [Fact]
    public void Exigir_otra_operacion_falla()
    {
        var r = Crear(op: "OtraOperacion").Exigir(Op, Actor, "abc");

        r.EsFallo.Should().BeTrue();
        r.Error.Should().Be(ComprobanteOtpErrors.OtpRequerido);
    }

    [Fact]
    public void Exigir_otro_actor_falla()
        => Crear(actor: Guid.NewGuid()).Exigir(Op, Actor, "abc").EsFallo.Should().BeTrue();

    [Fact]
    public void Exigir_otra_huella_falla()
        => Crear(huella: "xyz").Exigir(Op, Actor, "abc").EsFallo.Should().BeTrue();

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Exigir_con_huella_esperada_vacia_falla(string vacia)
        => Crear(huella: vacia).Exigir(Op, Actor, vacia).EsFallo.Should().BeTrue();

    [Fact]
    public void Exigir_con_actor_vacio_falla_aunque_coincida()
        => Crear(actor: Guid.Empty).Exigir(Op, Guid.Empty, "abc").EsFallo.Should().BeTrue();

    [Fact]
    public void El_constructor_no_es_publico()
        => typeof(ComprobanteOtp).GetConstructors().Should().BeEmpty();
}
