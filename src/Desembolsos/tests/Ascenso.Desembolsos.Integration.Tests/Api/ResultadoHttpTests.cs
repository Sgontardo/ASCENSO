using Ascenso.Desembolsos.Api.Http;
using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Integration.Tests.Api;

public class ResultadoHttpTests
{
    [Theory]
    [InlineData("General.AccesoDenegado", 403)]
    [InlineData("General.NoEncontrado", 404)]
    [InlineData("Concurrencia.Conflicto", 409)]
    [InlineData("DatosDePago.YaRegistrados", 409)]
    [InlineData("Calendario.YaProgramado", 409)]
    [InlineData("Calendario.TopeExcedido", 422)]
    [InlineData("Calendario.BecaNoActiva", 422)]
    [InlineData("Calendario.CompromisoNoAprobado", 422)]
    [InlineData("Calendario.SinDatosDePago", 422)]
    [InlineData("Calendario.FechaFueraDelPeriodo", 422)]
    [InlineData("Validacion.Datos", 400)]
    [InlineData("DatosDePago.FormatoDeCuentaInvalido", 422)]
    [InlineData("DatosDePago.BecaNoPermiteRegistro", 422)]
    [InlineData("DatosDePago.SinCambios", 422)]
    [InlineData("DatosDePago.OtpRequerido", 422)]
    [InlineData("DatosDePago.NoEncontrado", 404)]
    [InlineData("Otp.DemasiadasSolicitudes", 429)]
    [InlineData("Otp.SinCorreo", 422)]
    [InlineData("Otp.Incorrecto", 422)]
    [InlineData("Otp.Vencido", 422)]
    [InlineData("Otp.IntentosAgotados", 422)]
    [InlineData("Otp.YaUsado", 422)]
    [InlineData("Otp.NoSolicitado", 422)]
    [InlineData("Otp.ServicioNoDisponible", 503)]
    [InlineData("Desembolso.YaProcesado", 409)]
    [InlineData("Calendario.EstadoDeBecaNoVerificable", 503)]
    [InlineData("Convenio.ServicioNoDisponible", 503)]
    [InlineData("Calendario.BecaNoHabilitada", 422)]
    [InlineData("Desembolso.MontoSuperaLoProgramado", 422)]
    [InlineData("Desembolso.FechaDePagoFutura", 422)]
    [InlineData("Desembolso.PagoParcialSinConfirmar", 422)]
    public void Traduce_el_codigo_del_error_al_estado_http(string codigo, int esperado) =>
        ResultadoHttp.EstadoPara(new Error(codigo, "m")).Should().Be(esperado);
}
