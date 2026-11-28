using System.Text;
using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Universidades;
using Ascenso.Programas.Infrastructure.Adapters;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ascenso.Programas.Integration.Tests.Adaptadores;

/// <summary>
/// HU-30 tarea 4.3: adaptadores simulados de desarrollo. El almacén local guarda y borra documentos; el OTP simulado
/// cumple el contrato del Área 4 (5 minutos, 3 intentos, uso único y ligado a la huella de la operación).
/// </summary>
public class AdaptadoresSimuladosTests : IDisposable
{
    private readonly string _carpeta = Path.Combine(Path.GetTempPath(), "ascenso-almacen-" + Guid.NewGuid().ToString("N"));
    private readonly IReloj _reloj = Substitute.For<IReloj>();
    private static readonly DateTimeOffset Ahora = new(2026, 6, 15, 16, 0, 0, TimeSpan.Zero);
    private static readonly Guid Actor = Guid.NewGuid();
    private const string Proposito = "CambiarDatosBancariosDeLaUniversidad";

    public AdaptadoresSimuladosTests() => _reloj.Ahora.Returns(Ahora);

    public void Dispose()
    {
        if (Directory.Exists(_carpeta)) Directory.Delete(_carpeta, recursive: true);
    }

    private ServicioOtpSimulado Otp() => new(_reloj, NullLogger<ServicioOtpSimulado>.Instance);

    [Fact]
    public async Task AlmacenLocal_GuardaYBorra()
    {
        var almacen = new AlmacenLocalSimulado(_carpeta);
        var contenido = Encoding.ASCII.GetBytes("%PDF-1.7 convenio");

        var referencia = await almacen.GuardarAsync(contenido, "convenios/J000123450/a.pdf", "application/pdf");

        referencia.Ruta.Should().Be("convenios/J000123450/a.pdf");
        referencia.TamanoEnBytes.Should().Be(contenido.Length);
        File.ReadAllBytes(Path.Combine(_carpeta, "convenios", "J000123450", "a.pdf")).Should().Equal(contenido);

        await almacen.EliminarAsync(referencia.Ruta);
        File.Exists(Path.Combine(_carpeta, "convenios", "J000123450", "a.pdf")).Should().BeFalse();
    }

    [Fact]
    public async Task AlmacenLocal_NoEscribeFueraDeSuCarpeta()
    {
        var guardar = () => new AlmacenLocalSimulado(_carpeta).GuardarAsync([1, 2, 3], "../fuera.pdf", "application/pdf");

        await guardar.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task Otp_CodigoCorrecto_DevuelveComprobanteUnaSolaVez()
    {
        var otp = Otp();
        (await otp.EmitirAsync(Actor, Proposito, "huella")).Valor.VenceEn.Should().Be(Ahora.AddMinutes(5));
        var codigo = otp.CodigoPendiente(Actor, Proposito, "huella")!;

        var r = await otp.ValidarAsync(Actor, Proposito, "huella", codigo);

        r.Valor.Proposito.Should().Be(Proposito);
        r.Valor.Huella.Should().Be("huella");
        (await otp.ValidarAsync(Actor, Proposito, "huella", codigo)).Error.Should().Be(OtpErrors.YaUsado);
    }

    [Fact]
    public async Task Otp_OtraHuella_NoSirve()
    {
        var otp = Otp();
        await otp.EmitirAsync(Actor, Proposito, "huella-a");
        var codigo = otp.CodigoPendiente(Actor, Proposito, "huella-a")!;

        (await otp.ValidarAsync(Actor, Proposito, "huella-b", codigo)).Error.Should().Be(OtpErrors.NoSolicitado);
    }

    [Fact]
    public async Task Otp_Vencido()
    {
        var otp = Otp();
        await otp.EmitirAsync(Actor, Proposito, "huella");
        var codigo = otp.CodigoPendiente(Actor, Proposito, "huella")!;
        _reloj.Ahora.Returns(Ahora.AddMinutes(6));

        (await otp.ValidarAsync(Actor, Proposito, "huella", codigo)).Error.Should().Be(OtpErrors.Vencido);
    }

    [Fact]
    public async Task Otp_TresIntentosFallidos_AgotaElCodigo()
    {
        var otp = Otp();
        await otp.EmitirAsync(Actor, Proposito, "huella");
        var codigo = otp.CodigoPendiente(Actor, Proposito, "huella")!;

        (await otp.ValidarAsync(Actor, Proposito, "huella", "xxxxxx")).Error.Should().Be(OtpErrors.Incorrecto);
        (await otp.ValidarAsync(Actor, Proposito, "huella", "xxxxxx")).Error.Should().Be(OtpErrors.Incorrecto);
        (await otp.ValidarAsync(Actor, Proposito, "huella", "xxxxxx")).Error.Should().Be(OtpErrors.IntentosAgotados);
        (await otp.ValidarAsync(Actor, Proposito, "huella", codigo)).Error.Should().Be(OtpErrors.IntentosAgotados);
    }

    [Fact]
    public async Task Otp_UnCodigoNuevo_ReemplazaAlAnterior()
    {
        var otp = Otp();
        await otp.EmitirAsync(Actor, Proposito, "huella");
        var viejo = otp.CodigoPendiente(Actor, Proposito, "huella")!;
        await otp.EmitirAsync(Actor, Proposito, "huella");
        var nuevo = otp.CodigoPendiente(Actor, Proposito, "huella")!;

        if (viejo != nuevo)
            (await otp.ValidarAsync(Actor, Proposito, "huella", viejo)).Error.Should().Be(OtpErrors.Incorrecto);
        (await otp.ValidarAsync(Actor, Proposito, "huella", nuevo)).EsExito.Should().BeTrue();
    }
}
