using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Integration.Tests.Infraestructura;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Desembolsos.Integration.Tests.Api;

[Collection(PostgresCollection.Nombre)]
public sealed class DatosDePagoApiTests : IDisposable
{
    private const string Ruta = "/api/desembolsos/mi-beca/datos-de-pago";
    private const string Cuenta = "01020000001234567891";

    private readonly PostgresFixture _pg;
    private readonly ApiDePrueba _api;
    private readonly BecarioId _becario = BecarioId.Nuevo();
    private readonly BecaId _beca = BecaId.Nuevo();

    public DatosDePagoApiTests(PostgresFixture pg)
    {
        _pg = pg;
        _api = new ApiDePrueba(pg);
        _api.Seguimiento.Registrar(_beca, _becario, EstadoDeLaBeca.Activa);
    }

    public void Dispose() => _api.Dispose();

    private HttpClient Cliente(BecarioId? becario = null, UsuarioId? sujeto = null) =>
        _api.ConToken(ApiDePrueba.Token(sujeto ?? UsuarioId.Nuevo(), new[] { "Becario" }, becario ?? _becario));

    private object Cuerpo(
        string banco = "Banco Uno", string tipo = "Ahorro", string numero = Cuenta,
        string idTitular = "V-12345678", bool confirma = false, BecaId? beca = null) => new
        {
            becaId = (beca ?? _beca).Valor,
            banco,
            tipoDeCuenta = tipo,
            numeroDeCuenta = numero,
            titular = new { nombre = "Ana Pérez", identificacion = idTitular },
            confirmaTitularTercero = confirma
        };

    /// <summary>Toda respuesta de esta API debe estar libre del número completo (CA-40.4).</summary>
    private static async Task<(HttpStatusCode Estado, JsonElement Json)> Leer(HttpResponseMessage r)
    {
        var texto = await r.Content.ReadAsStringAsync();
        texto.Should().NotContain(Cuenta);
        return (r.StatusCode, string.IsNullOrWhiteSpace(texto) ? default : JsonDocument.Parse(texto).RootElement);
    }

    private static string Titulo(JsonElement json) => json.GetProperty("title").GetString()!;

    private async Task<(HttpStatusCode Estado, JsonElement Json)> Registrar(object cuerpo, HttpClient? cliente = null) =>
        await Leer(await (cliente ?? Cliente()).PostAsJsonAsync(Ruta, cuerpo));

    [Fact]
    public async Task CA_40_1_Registro_valido_responde_201_enmascarado_y_deja_bitacora_y_outbox()
    {
        var sujeto = UsuarioId.Nuevo();

        var (estado, json) = await Registrar(Cuerpo(), Cliente(sujeto: sujeto));

        estado.Should().Be(HttpStatusCode.Created);
        json.GetProperty("numeroEnmascarado").GetString().Should().Be("•••• 7891");
        json.GetProperty("banco").GetString().Should().Be("Banco Uno");

        await using var db = _pg.CrearContexto();
        var fila = await db.DatosDePago.AsNoTracking().SingleAsync(x => x.BecarioId == _becario.Valor);
        fila.NumeroCifrado.Should().NotContain(Cuenta);
        fila.UltimosCuatro.Should().Be("7891");

        var bitacora = await db.Bitacora.AsNoTracking().SingleAsync(x => x.BecarioId == _becario.Valor);
        bitacora.Evento.Should().Be("DatosDePagoRegistrados");
        bitacora.ActorId.Should().Be(sujeto.Valor);
        bitacora.ActorRol.Should().Be("Becario");
        bitacora.DatosJson.Should().Contain("7891").And.NotContain(Cuenta);
        (await db.Outbox.AnyAsync(x => x.Id == bitacora.Id)).Should().BeTrue();
    }

    [Fact]
    public async Task El_Becario_ve_solo_la_mascara_al_consultar()
    {
        await Registrar(Cuerpo());

        var (estado, json) = await Leer(await Cliente().GetAsync(Ruta));

        estado.Should().Be(HttpStatusCode.OK);
        json.GetProperty("numeroEnmascarado").GetString().Should().Be("•••• 7891");
        json.GetProperty("titularNombre").GetString().Should().Be("Ana Pérez");
    }

    [Fact]
    public async Task Consultar_sin_haber_registrado_responde_404() =>
        (await Leer(await Cliente().GetAsync(Ruta))).Estado.Should().Be(HttpStatusCode.NotFound);

    [Fact]
    public async Task FA_1_Datos_incompletos_responde_400_y_senala_el_campo()
    {
        var (estado, json) = await Registrar(Cuerpo(banco: ""));

        estado.Should().Be(HttpStatusCode.BadRequest);
        Titulo(json).Should().Be("Validacion.Datos");
        json.GetProperty("detail").GetString().Should().Contain("banco");
    }

    [Fact]
    public async Task CA_40_2_Formato_invalido_responde_422_y_no_guarda()
    {
        int outboxAntes;
        await using (var previo = _pg.CrearContexto())
            outboxAntes = await previo.Outbox.CountAsync();

        var (estado, json) = await Registrar(Cuerpo(numero: "010200000012345"));

        estado.Should().Be(HttpStatusCode.UnprocessableEntity);
        Titulo(json).Should().Be("DatosDePago.FormatoDeCuentaInvalido");
        await using var db = _pg.CrearContexto();
        (await db.DatosDePago.AnyAsync(x => x.BecarioId == _becario.Valor)).Should().BeFalse();
        (await db.Bitacora.AnyAsync(x => x.BecarioId == _becario.Valor)).Should().BeFalse();
        (await db.Outbox.CountAsync()).Should().Be(outboxAntes);
    }

    [Fact]
    public async Task Banco_sin_regla_responde_400()
    {
        var (estado, json) = await Registrar(Cuerpo(banco: "Banco Fantasma"));

        estado.Should().Be(HttpStatusCode.BadRequest);
        Titulo(json).Should().Be("Validacion.Datos");
    }

    [Fact]
    public async Task FA_2_Titular_distinto_sin_confirmar_responde_422()
    {
        var (estado, json) = await Registrar(Cuerpo(idTitular: "V-99999999"));

        estado.Should().Be(HttpStatusCode.UnprocessableEntity);
        Titulo(json).Should().Be("DatosDePago.TitularTerceroSinConfirmar");
    }

    [Fact]
    public async Task FA_2_Titular_distinto_confirmado_responde_201_con_la_confirmacion()
    {
        var (estado, json) = await Registrar(Cuerpo(idTitular: "V-99999999", confirma: true));

        estado.Should().Be(HttpStatusCode.Created);
        json.GetProperty("titularTerceroConfirmado").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task CA_40_3_Segundo_registro_responde_409_YaRegistrados()
    {
        (await Registrar(Cuerpo())).Estado.Should().Be(HttpStatusCode.Created);

        var (estado, json) = await Registrar(Cuerpo());

        estado.Should().Be(HttpStatusCode.Conflict);
        Titulo(json).Should().Be("DatosDePago.YaRegistrados");
        json.GetProperty("detail").GetString().Should().Contain("modificación");
    }

    [Fact]
    public async Task Registros_simultaneos_guardan_uno_y_rechazan_el_otro_con_409()
    {
        var a = Cliente();
        var b = Cliente();

        var resultados = await Task.WhenAll(
            Task.Run(() => Registrar(Cuerpo(), a)),
            Task.Run(() => Registrar(Cuerpo(), b)));

        resultados.Select(r => r.Estado).Should()
            .BeEquivalentTo(new[] { HttpStatusCode.Created, HttpStatusCode.Conflict });
        await using var db = _pg.CrearContexto();
        (await db.DatosDePago.CountAsync(x => x.BecarioId == _becario.Valor)).Should().Be(1);
        (await db.Bitacora.CountAsync(x => x.BecarioId == _becario.Valor)).Should().Be(1);
    }

    [Fact]
    public async Task Beca_de_otro_becario_responde_403()
    {
        var ajena = BecaId.Nuevo();
        _api.Seguimiento.Registrar(ajena, BecarioId.Nuevo(), EstadoDeLaBeca.Activa);

        (await Registrar(Cuerpo(beca: ajena))).Estado.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Beca_inexistente_responde_404() =>
        (await Registrar(Cuerpo(beca: BecaId.Nuevo()))).Estado.Should().Be(HttpStatusCode.NotFound);

    [Theory]
    [InlineData(EstadoDeLaBeca.Suspendida)]
    [InlineData(EstadoDeLaBeca.Concluida)]
    [InlineData(EstadoDeLaBeca.Revocada)]
    public async Task Beca_que_no_permite_registrar_responde_422_con_el_estado(EstadoDeLaBeca estadoBeca)
    {
        _api.Seguimiento.Registrar(_beca, _becario, estadoBeca);

        var (estado, json) = await Registrar(Cuerpo());

        estado.Should().Be(HttpStatusCode.UnprocessableEntity);
        Titulo(json).Should().Be("DatosDePago.BecaNoPermiteRegistro");
        json.GetProperty("detail").GetString().Should().Contain(estadoBeca.ToString());
    }

    [Fact]
    public async Task Un_Becario_no_ve_los_datos_de_otro()
    {
        await Registrar(Cuerpo());

        var (estado, _) = await Leer(await Cliente(becario: BecarioId.Nuevo()).GetAsync(Ruta));

        estado.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Seguimiento_caido_responde_503_y_no_guarda()
    {
        _api.Seguimiento.Falla = new HttpRequestException("Seguimiento caído");

        var (estado, _) = await Registrar(Cuerpo());

        estado.Should().Be(HttpStatusCode.ServiceUnavailable);
        await using var db = _pg.CrearContexto();
        (await db.DatosDePago.AnyAsync(x => x.BecarioId == _becario.Valor)).Should().BeFalse();
    }

    [Fact]
    public async Task Cuerpo_malformado_responde_400()
    {
        var respuesta = await Cliente().PostAsync(
            Ruta, new StringContent("{ no es json", Encoding.UTF8, "application/json"));

        (await Leer(respuesta)).Estado.Should().Be(HttpStatusCode.BadRequest);
    }
}
