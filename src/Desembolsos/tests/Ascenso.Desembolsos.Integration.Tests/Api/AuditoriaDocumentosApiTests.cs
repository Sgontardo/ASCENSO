using System.Net;
using System.Text;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Ascenso.Desembolsos.Integration.Tests.Infraestructura;
using UglyToad.PdfPig;

namespace Ascenso.Desembolsos.Integration.Tests.Api;

[Collection(PostgresCollection.Nombre)]
public sealed class AuditoriaDocumentosApiTests(PostgresFixture postgres)
{
    private const string Ruta = "/internos/auditoria/documentos";
    private static readonly DateTimeOffset ConfirmadoEn = new(2026, 3, 1, 15, 30, 0, TimeSpan.Zero);
    private static readonly DateOnly FechaDePago = new(2026, 3, 1);

    private sealed record Escenario(Guid DesembolsoId, Guid BecaId, Guid ProgramaId, BecarioId Becario);

    private async Task<Escenario> SembrarAsync(
        string estado = "Pagado",
        bool confirmado = true,
        string? cuentaEnmascarada = "**** 7391",
        bool conDevolucion = false)
    {
        var becaId = Guid.NewGuid();
        var becario = BecarioId.Nuevo();
        var programaId = Guid.NewGuid();
        var calendarioId = Guid.NewGuid();
        var desembolsoId = Guid.NewGuid();

        await using var db = postgres.CrearContexto();
        db.BecasParaPagos.Add(new BecaParaPagosFila
        {
            BecaId = becaId,
            BecarioId = becario.Valor,
            ProgramaId = programaId,
            Estado = "Activa",
            MontoAprobadoDelPeriodo = 1200m,
            Moneda = "USD",
            Periodo = "2026-1",
            PeriodoAnio = 2026,
            PeriodoNumero = 1,
            VersionDeEstado = 1,
            ActualizadaEn = ConfirmadoEn
        });
        db.Calendarios.Add(new CalendarioFila
        {
            CalendarioId = calendarioId,
            BecaId = becaId,
            BecarioId = becario.Valor,
            Periodo = "2026-1",
            PeriodoAnio = 2026,
            PeriodoNumero = 1,
            Modalidad = ModalidadDePago.Mensual.ToString(),
            MontoAprobado = 1200m,
            Moneda = "USD",
            CreadoEn = ConfirmadoEn,
            ActualizadoEn = ConfirmadoEn
        });
        db.Desembolsos.Add(new DesembolsoFila
        {
            DesembolsoId = desembolsoId,
            CalendarioId = calendarioId,
            Monto = 300m,
            FechaProgramada = FechaDePago,
            DestinatarioTipo = TipoDeDestinatario.Becario.ToString(),
            DestinatarioId = becario.Valor,
            Estado = estado,
            ConfirmadoEn = confirmado ? ConfirmadoEn : null,
            PagoFecha = confirmado ? FechaDePago : null,
            PagoMonto = confirmado ? 300m : null,
            PagoMoneda = confirmado ? "USD" : null,
            PagoMetodo = confirmado ? "Transferencia" : null,
            PagoReferencia = confirmado ? "REF-PAGO-001" : null,
            PagoDestinatarioTipo = confirmado ? TipoDeDestinatario.Becario.ToString() : null,
            PagoDestinatarioId = confirmado ? becario.Valor : null,
            PagoCuentaDestinoEnmascarada = confirmado ? cuentaEnmascarada : null,
            DevolucionFecha = conDevolucion ? new DateOnly(2026, 3, 5) : null,
            DevolucionMonto = conDevolucion ? 150m : null,
            DevolucionMoneda = conDevolucion ? "USD" : null,
            DevolucionMotivo = conDevolucion ? "Cuenta incorrecta" : null,
            DevolucionReferencia = conDevolucion ? "REF-DEV-001" : null,
            DevueltoEn = conDevolucion ? new DateTimeOffset(2026, 3, 5, 12, 0, 0, TimeSpan.Zero) : null
        });
        db.DatosDePago.Add(new DatosDePagoFila
        {
            BecarioId = becario.Valor,
            Banco = "Banco Uno",
            TipoDeCuenta = "Ahorro",
            NumeroCifrado = "NUMERO-CIFRADO-SENSIBLE-01020000000000007391",
            UltimosCuatro = "7391",
            TitularNombre = "Titular Sensible",
            TitularIdentificacion = "TITULAR-ID-SENSIBLE",
            TitularTerceroConfirmado = false,
            RegistradoEn = ConfirmadoEn,
            ActualizadoEn = ConfirmadoEn
        });
        db.Bitacora.Add(new BitacoraFila
        {
            Id = Guid.NewGuid(),
            Evento = "CodigoDeVerificacionEnviado",
            ActorId = Guid.NewGuid(),
            ActorRol = "AdministradorFinanciero",
            BecarioId = becario.Valor,
            DatosJson = "{\"codigoOtp\":\"987654\",\"huellaOtp\":\"HUELLA-OTP-SENSIBLE\"}",
            OcurridoEn = ConfirmadoEn,
            CorrelacionId = desembolsoId.ToString("D")
        });
        await db.SaveChangesAsync();
        return new Escenario(desembolsoId, becaId, programaId, becario);
    }

    private static HttpClient ClienteIntegracion(ApiDePrueba api, string? azp = null) =>
        api.ConToken(ApiDePrueba.Token(UsuarioId.Nuevo(), new[] { "Integracion" }, null, azp: azp));

    private static string TextoPdf(byte[] bytes)
    {
        using var pdf = PdfDocument.Open(bytes);
        return string.Concat(pdf.GetPages().Select(p => p.Text));
    }

    [Fact]
    public async Task Get_SinJwt_Responde401()
    {
        using var api = new ApiDePrueba(postgres);
        var esc = await SembrarAsync();

        using var respuesta = await api.CreateClient().GetAsync($"{Ruta}/{esc.DesembolsoId}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("Becario")]
    [InlineData("AdministradorFinanciero")]
    [InlineData("Coordinador")]
    public async Task Get_RolDistinto_Responde403(string rol)
    {
        using var api = new ApiDePrueba(postgres);
        var esc = await SembrarAsync();
        using var cliente = api.ConToken(ApiDePrueba.Token(UsuarioId.Nuevo(), new[] { rol }, null));

        using var respuesta = await cliente.GetAsync($"{Ruta}/{esc.DesembolsoId}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Get_AzpDistinto_Responde403()
    {
        using var api = new ApiDePrueba(postgres, new Dictionary<string, string?>
        {
            ["DESEMBOLSOS_AUDITORIA_CLIENT_ID"] = "reporteria-auditoria"
        });
        var esc = await SembrarAsync();
        using var cliente = ClienteIntegracion(api, azp: "otro-cliente");

        using var respuesta = await cliente.GetAsync($"{Ruta}/{esc.DesembolsoId}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Get_AzpCoincidente_Responde200()
    {
        using var api = new ApiDePrueba(postgres, new Dictionary<string, string?>
        {
            ["DESEMBOLSOS_AUDITORIA_CLIENT_ID"] = "reporteria-auditoria"
        });
        var esc = await SembrarAsync();
        using var cliente = ClienteIntegracion(api, azp: "reporteria-auditoria");

        using var respuesta = await cliente.GetAsync($"{Ruta}/{esc.DesembolsoId}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Get_DocumentoIdVacio_Responde400()
    {
        using var api = new ApiDePrueba(postgres);
        using var cliente = ClienteIntegracion(api);

        using var respuesta = await cliente.GetAsync($"{Ruta}/{Guid.Empty}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await respuesta.Content.ReadAsStringAsync()).Should().Contain("Validacion.DocumentoId");
    }

    [Fact]
    public async Task Get_DesembolsoInexistente_Responde404()
    {
        using var api = new ApiDePrueba(postgres);
        using var cliente = ClienteIntegracion(api);

        using var respuesta = await cliente.GetAsync($"{Ruta}/{Guid.NewGuid()}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("Programado")]
    [InlineData("Fallido")]
    [InlineData("Detenido")]
    public async Task Get_DesembolsoNoConfirmado_Responde404(string estado)
    {
        using var api = new ApiDePrueba(postgres);
        var esc = await SembrarAsync(estado: estado, confirmado: false);
        using var cliente = ClienteIntegracion(api);

        using var respuesta = await cliente.GetAsync($"{Ruta}/{esc.DesembolsoId}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Get_DesembolsoPagado_Responde200PdfSeguro()
    {
        using var api = new ApiDePrueba(postgres);
        var esc = await SembrarAsync();
        using var cliente = ClienteIntegracion(api);

        using var respuesta = await cliente.GetAsync($"{Ruta}/{esc.DesembolsoId}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        respuesta.Content.Headers.ContentType?.MediaType.Should().Be("application/pdf");
        respuesta.Content.Headers.ContentDisposition?.DispositionType.Should().Be("attachment");
        respuesta.Content.Headers.ContentDisposition?.FileName?.Trim('"').Should()
            .Be($"comprobante-desembolso-{esc.DesembolsoId:D}.pdf");
        var bytes = await respuesta.Content.ReadAsByteArrayAsync();
        Encoding.ASCII.GetString(bytes, 0, 4).Should().Be("%PDF");
        var texto = TextoPdf(bytes);
        texto.Should().Contain("**** 7391");
        texto.Should().Contain(esc.DesembolsoId.ToString("D"));
        texto.Should().Contain("REF-PAGO-001");
        texto.Should().NotContain("01020000000000007391");
        texto.Should().NotContain("TITULAR-ID-SENSIBLE");
        texto.Should().NotContain("987654");
        texto.Should().NotContain("HUELLA-OTP-SENSIBLE");
    }

    [Fact]
    public async Task Get_DesembolsoDevuelto_Responde200PdfConDevolucion()
    {
        using var api = new ApiDePrueba(postgres);
        var esc = await SembrarAsync(estado: "Devuelto", conDevolucion: true);
        using var cliente = ClienteIntegracion(api);

        using var respuesta = await cliente.GetAsync($"{Ruta}/{esc.DesembolsoId}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var texto = TextoPdf(await respuesta.Content.ReadAsByteArrayAsync());
        texto.Should().Contain("REF-DEV-001");
        texto.Should().Contain("Cuenta incorrecta");
        texto.Should().Contain("NetoPagado");
        texto.Should().Contain("150.00");
        texto.Should().NotContain("01020000000000007391");
        texto.Should().NotContain("TITULAR-ID-SENSIBLE");
    }

    [Fact]
    public async Task Get_CuentaDestinoNula_Responde200PdfConNoRegistrada()
    {
        using var api = new ApiDePrueba(postgres);
        var esc = await SembrarAsync(cuentaEnmascarada: null);
        using var cliente = ClienteIntegracion(api);

        using var respuesta = await cliente.GetAsync($"{Ruta}/{esc.DesembolsoId}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        TextoPdf(await respuesta.Content.ReadAsByteArrayAsync()).Should().Contain("No registrada");
    }
}
