using Ascenso.GestionDeBecas.Domain.Comun;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas.Eventos;
using FluentAssertions;

namespace Ascenso.GestionDeBecas.Domain.Tests.CicloDeVida.Becas;

public sealed class BecaRevocarTests
{
    [Theory]
    [InlineData(EstadoBeca.Revocada)]
    [InlineData(EstadoBeca.Concluida)]
    public void Revocar_DesdeEstadoFinal_RechazaOperacion(EstadoBeca estado)
    {
        var b = Beca.Reconstituir(BecaDePrueba.Datos(), estado, 4, 2, true, versionFinanciera: 4);
        Assert.True(b.Revocar(CausaDeRevocacion.Otra, "Motivo", Otp(), "h", BecaDePrueba.Decision()).EsFallo);
        Assert.Equal(estado, b.Estado);
        Assert.Empty(b.EventosPendientes);
    }

    [Fact]
    public void Revocar_ConComprobanteAjenoODeOtraOperacion_RechazaOperacion()
    {
        var b = BecaDePrueba.Otorgada();
        foreach (var otp in new[] {
            new ComprobanteOtp("RevocarBeca", Guid.NewGuid(), "h", BecaDePrueba.Ahora),
            new ComprobanteOtp("ConfirmarDesembolso", BecaDePrueba.Coordinador, "h", BecaDePrueba.Ahora) })
            Assert.True(b.Revocar(CausaDeRevocacion.Otra, "Motivo", otp, "h", BecaDePrueba.Decision()).EsFallo);
        Assert.Empty(b.EventosPendientes);
    }

    private static ComprobanteOtp Otp(string huella = "h") =>
        new("RevocarBeca", BecaDePrueba.Coordinador, huella, BecaDePrueba.Ahora);

    [Theory]
    [InlineData(EstadoBeca.Otorgada)]
    [InlineData(EstadoBeca.Activa)]
    [InlineData(EstadoBeca.Suspendida)]
    [InlineData(EstadoBeca.Renovada)]
    public void Revocar_ConComprobanteValido_RevocaUnaSolaVez(EstadoBeca estado)
    {
        var b = estado == EstadoBeca.Renovada
            ? Beca.Reconstituir(BecaDePrueba.Datos(), estado, 4, 2, true, versionFinanciera: 4)
            : BecaDePrueba.Otorgada(estado == EstadoBeca.Otorgada);
        var decision = BecaDePrueba.Decision("Motivo");
        if (estado == EstadoBeca.Suspendida)
            b.Suspender(TipoDeSuspension.PorIncumplimientoORevision, "Motivo", "Acción", null, true, decision);
        var anterior = b.VersionFinanciera;
        if (estado == EstadoBeca.Otorgada) Assert.Equal(1L, anterior);
        var suspension = b.SuspensionVigente?.Id;
        Assert.True(b.Revocar(CausaDeRevocacion.Otra, "Motivo", Otp(), "h", decision).EsExito);
        Assert.Equal(EstadoBeca.Revocada, b.Estado);
        Assert.Null(b.SuspensionVigente);
        Assert.Equal(b.VersionDeEstado, b.VersionFinanciera);
        Assert.True(b.Revocar(CausaDeRevocacion.Otra, "Motivo", Otp(), "h", decision).EsFallo);
        var e = Assert.Single(b.EventosPendientes.OfType<BecaRevocada>());
        Assert.Equal(anterior, e.VersionFinancieraAnterior);
        Assert.Equal(suspension, e.SuspensionId);
        Assert.Equal(estado, e.EstadoAnterior);
    }

    [Theory]
    [InlineData(0, "Motivo", "h")]
    [InlineData(99, "Motivo", "h")]
    [InlineData(5, " ", "h")]
    [InlineData(5, "Motivo", "otra")]
    public void Revocar_CuandoFallaValidacion_NoMutaEstado(int causa, string motivo, string huella)
    {
        var b = BecaDePrueba.Otorgada();
        Assert.True(b.Revocar((CausaDeRevocacion)causa, motivo, Otp(huella), "h", BecaDePrueba.Decision("Motivo")).EsFallo);
        Assert.Empty(b.EventosPendientes);
        Assert.Equal(EstadoBeca.Otorgada, b.Estado);
    }
}
