using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Verificacion;

namespace Ascenso.Administracion.Domain.Tests.Verificacion;

public class CodigoDeVerificacionTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 6, 15, 0, 0, TimeSpan.Zero);
    private static readonly UsuarioId Becario = UsuarioId.Nuevo();

    private static (CodigoDeVerificacion Codigo, string EnClaro) Emitir() =>
        CodigoDeVerificacion.Emitir(Becario, "ModificarDatosDePago", "huella-1", Ahora).Valor;

    private static string Otro(string codigo) => codigo == "000000" ? "000001" : "000000";

    [Fact]
    public void Emitir_SeisDigitosVigenteCincoMinutosSinGuardarElCodigoEnClaro()
    {
        var (codigo, enClaro) = Emitir();

        enClaro.Should().MatchRegex("^[0-9]{6}$");
        codigo.VenceEn.Should().Be(Ahora.AddMinutes(5));
        codigo.Estado.Should().Be(EstadoDeCodigo.Vigente);
        codigo.Hash.Should().NotBeEquivalentTo(System.Text.Encoding.UTF8.GetBytes(enClaro));
        codigo.EventosPendientes.Should().ContainSingle(e => e is CodigoDeVerificacionEmitido);
    }

    [Theory]
    [InlineData("", "huella")]
    [InlineData("operacion", "")]
    [InlineData(null, "huella")]
    public void Emitir_SinOperacionOHuella_EsInvalido(string? operacion, string? huella)
    {
        CodigoDeVerificacion.Emitir(Becario, operacion, huella, Ahora).Error.Codigo.Should().StartWith("Validacion.");
    }

    [Fact]
    public void Emitir_SinActor_EsInvalido()
    {
        CodigoDeVerificacion.Emitir(default, "op", "h", Ahora).Error.Should().Be(VerificacionErrors.ActorRequerido);
    }

    [Fact]
    public void Verificar_CodigoCorrecto_LoUsaUnaSolaVez()
    {
        var (codigo, enClaro) = Emitir();

        codigo.Verificar(enClaro, Ahora.AddMinutes(1)).Should().Be(ResultadoDeVerificacion.Valido(Ahora.AddMinutes(1)));
        codigo.Estado.Should().Be(EstadoDeCodigo.Usado);
        codigo.EventosPendientes.Should().Contain(e => e is CodigoDeVerificacionUsado);
        codigo.Verificar(enClaro, Ahora.AddMinutes(2)).CodigoDeError.Should().Be(VerificacionErrors.CodigoYaUsado);
    }

    [Fact]
    public void Verificar_TresIntentosFallidos_LoBloqueaAunqueDespuesLlegueElCorrecto()
    {
        var (codigo, enClaro) = Emitir();

        codigo.Verificar(Otro(enClaro), Ahora).Should().Be(ResultadoDeVerificacion.Rechazado(VerificacionErrors.CodigoIncorrecto, 2));
        codigo.Verificar(Otro(enClaro), Ahora).Should().Be(ResultadoDeVerificacion.Rechazado(VerificacionErrors.CodigoIncorrecto, 1));
        codigo.Verificar(Otro(enClaro), Ahora).CodigoDeError.Should().Be(VerificacionErrors.CodigoIntentosAgotados);

        codigo.Estado.Should().Be(EstadoDeCodigo.Bloqueado);
        codigo.EventosPendientes.Should().Contain(e => e is CodigoDeVerificacionBloqueado);
        codigo.Verificar(enClaro, Ahora).CodigoDeError.Should().Be(VerificacionErrors.CodigoIntentosAgotados);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("12345")]
    [InlineData("1234567")]
    public void Verificar_FormatoInvalido_CuentaComoIntentoFallido(string? ingresado)
    {
        var (codigo, _) = Emitir();

        codigo.Verificar(ingresado, Ahora).CodigoDeError.Should().Be(VerificacionErrors.CodigoIncorrecto);
        codigo.IntentosFallidos.Should().Be(1);
    }

    [Fact]
    public void Verificar_DespuesDeCincoMinutos_EstaVencido()
    {
        var (codigo, enClaro) = Emitir();

        codigo.Verificar(enClaro, Ahora.AddMinutes(5)).CodigoDeError.Should().Be(VerificacionErrors.CodigoVencido);
        codigo.Estado.Should().Be(EstadoDeCodigo.Vigente);
    }

    [Fact]
    public void Reemplazar_DejaSinEfectoAlCodigoVigente()
    {
        var (codigo, enClaro) = Emitir();

        codigo.Reemplazar();

        codigo.Verificar(enClaro, Ahora).CodigoDeError.Should().Be(VerificacionErrors.CodigoNoSolicitado);
    }
}
