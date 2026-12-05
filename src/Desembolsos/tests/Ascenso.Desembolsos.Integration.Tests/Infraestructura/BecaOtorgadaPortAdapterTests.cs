using System.Net;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Infrastructure.Eventos;
using Ascenso.Desembolsos.Infrastructure.Seguimiento;
using Microsoft.Extensions.Configuration;
using NSubstitute;

namespace Ascenso.Desembolsos.Integration.Tests.Infraestructura;

public class BecaOtorgadaPortAdapterTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 2, 20, 15, 0, 0, TimeSpan.Zero);
    private static readonly CancellationToken Ct = CancellationToken.None;

    private static BecaOtorgadaPortAdapter Crear(ManejadorHttpFalso manejador, string? moneda = null)
    {
        var valores = new Dictionary<string, string?>();
        if (moneda is not null)
            valores[BecaEventosAdapter.ClaveMoneda] = moneda;
        var configuracion = new ConfigurationBuilder().AddInMemoryCollection(valores).Build();

        var reloj = Substitute.For<IReloj>();
        reloj.Ahora.Returns(Ahora);

        var http = new HttpClient(manejador) { BaseAddress = new Uri("http://seguimiento.prueba/") };
        return new BecaOtorgadaPortAdapter(http, configuracion, reloj);
    }

    private static object Cuerpo(Guid beca, Guid becario, Guid? universidad = null, string estado = "Activa") => new
    {
        becaId = beca, becarioId = becario, programaId = Guid.NewGuid(), universidadId = universidad,
        estado, periodo = "2026-1", montoAprobadoDelPeriodo = 1200m, compromisoExigido = true,
        compromisoAprobado = true, versionDeEstado = 4
    };

    [Fact]
    public async Task Respuesta_200_se_traduce_a_la_beca_con_moneda_y_hora_locales()
    {
        var beca = BecaId.Nuevo();
        var becario = BecarioId.Nuevo();
        var universidad = Guid.NewGuid();
        var manejador = new ManejadorHttpFalso(_ =>
            ManejadorHttpFalso.Json(HttpStatusCode.OK, Cuerpo(beca.Valor, becario.Valor, universidad)));

        var r = await Crear(manejador).ObtenerAsync(beca, Ct);

        r.Should().NotBeNull();
        r!.BecaId.Should().Be(beca);
        r.BecarioId.Should().Be(becario);
        r.UniversidadId.Should().Be(new UniversidadId(universidad));
        r.Estado.Should().Be(EstadoDeLaBeca.Activa);
        r.Periodo.Codigo.Should().Be("2026-1");
        r.MontoAprobadoDelPeriodo.Should().Be(Dinero.Crear(1200m, "USD").Valor);
        r.CompromisoExigido.Should().BeTrue();
        r.CompromisoAprobado.Should().BeTrue();
        r.VersionDeEstado.Should().Be(4);
        r.ActualizadaEn.Should().Be(Ahora);
        manejador.Rutas.Should().Equal($"/api/seguimiento/becas/{beca.Valor}");
    }

    [Fact]
    public async Task Sin_universidad_aliada_queda_en_null()
    {
        var beca = BecaId.Nuevo();
        var manejador = new ManejadorHttpFalso(_ =>
            ManejadorHttpFalso.Json(HttpStatusCode.OK, Cuerpo(beca.Valor, Guid.NewGuid())));

        (await Crear(manejador).ObtenerAsync(beca, Ct))!.UniversidadId.Should().BeNull();
    }

    [Fact]
    public async Task Respuesta_404_es_null()
    {
        var manejador = new ManejadorHttpFalso(_ => ManejadorHttpFalso.Vacia(HttpStatusCode.NotFound));

        (await Crear(manejador).ObtenerAsync(BecaId.Nuevo(), Ct)).Should().BeNull();
    }

    [Fact]
    public async Task Error_5xx_lanza_HttpRequestException_para_que_salga_como_503()
    {
        var manejador = new ManejadorHttpFalso(_ => ManejadorHttpFalso.Vacia(HttpStatusCode.InternalServerError));

        var accion = () => Crear(manejador).ObtenerAsync(BecaId.Nuevo(), Ct);

        await accion.Should().ThrowAsync<HttpRequestException>();
    }

    [Fact]
    public async Task Estado_desconocido_lanza_en_vez_de_interpretarse()
    {
        var beca = BecaId.Nuevo();
        var manejador = new ManejadorHttpFalso(_ =>
            ManejadorHttpFalso.Json(HttpStatusCode.OK, Cuerpo(beca.Valor, Guid.NewGuid(), estado: "Inventada")));

        var accion = () => Crear(manejador).ObtenerAsync(beca, Ct);

        await accion.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task Cuerpo_sin_becario_lanza()
    {
        var manejador = new ManejadorHttpFalso(_ =>
            ManejadorHttpFalso.Json(HttpStatusCode.OK, new { estado = "Activa", periodo = "2026-1" }));

        var accion = () => Crear(manejador).ObtenerAsync(BecaId.Nuevo(), Ct);

        await accion.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task La_moneda_sale_de_la_configuracion()
    {
        var beca = BecaId.Nuevo();
        var manejador = new ManejadorHttpFalso(_ =>
            ManejadorHttpFalso.Json(HttpStatusCode.OK, Cuerpo(beca.Valor, Guid.NewGuid())));

        (await Crear(manejador, "eur").ObtenerAsync(beca, Ct))!.MontoAprobadoDelPeriodo.Moneda.Should().Be("EUR");
    }
}
