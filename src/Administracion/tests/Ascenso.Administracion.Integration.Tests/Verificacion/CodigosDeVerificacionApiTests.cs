using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Administracion.Infrastructure.Persistencia;
using Ascenso.Administracion.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Administracion.Integration.Tests.Verificacion;

/// <summary>
/// Contrato con Desembolsos (ServicioOtpIdentidad): POST api/identidad/otp/emitir → {venceEn};
/// POST api/identidad/otp/validar → {validadoEn}; errores con {codigo, intentosRestantes}.
/// </summary>
public sealed class CodigosDeVerificacionApiTests : IClassFixture<ApiDePrueba>
{
    private const string Operacion = "ConfirmarDesembolso";
    private readonly ApiDePrueba _api;

    public CodigosDeVerificacionApiTests(ApiDePrueba api) => _api = api;

    [Fact]
    public async Task EmitirYValidar_ElCodigoSirveUnaSolaVez()
    {
        var actor = Guid.NewGuid();
        var cliente = _api.ClienteDe("Integracion", conSegundoFactor: false);

        var emision = await cliente.PostAsJsonAsync("api/identidad/otp/emitir", new { actorId = actor, operacion = Operacion, huella = "h1" });
        emision.StatusCode.Should().Be(HttpStatusCode.OK);
        (await Json(emision)).GetProperty("venceEn").GetDateTimeOffset().Should().BeAfter(DateTimeOffset.UtcNow);
        var codigo = _api.Codigos.UltimoPara($"{actor}@ascenso.local");

        var validacion = await Validar(cliente, actor, "h1", codigo);
        validacion.StatusCode.Should().Be(HttpStatusCode.OK);
        (await Json(validacion)).GetProperty("validadoEn").GetDateTimeOffset().Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(1));

        var repetida = await Validar(cliente, actor, "h1", codigo);
        repetida.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Json(repetida)).GetProperty("codigo").GetString().Should().Be("Otp.YaUsado");

        await using var alcance = _api.Services.CreateAsyncScope();
        var bitacora = await alcance.ServiceProvider.GetRequiredService<AdministracionDbContext>().Bitacora.AsNoTracking()
            .Where(b => b.Evento.Contains("CodigoDeVerificacion")).ToListAsync();
        bitacora.Where(b => b.Datos.Contains(actor.ToString())).Should().HaveCount(2)
            .And.OnlyContain(b => !b.Datos.Contains(codigo));
    }

    [Fact]
    public async Task UnIntentoFallidoQuedaGuardadoYAlTerceroSeBloquea()
    {
        var actor = Guid.NewGuid();
        var cliente = _api.ClienteDe("Integracion", conSegundoFactor: false);
        await cliente.PostAsJsonAsync("api/identidad/otp/emitir", new { actorId = actor, operacion = Operacion, huella = "h2" });
        var codigo = _api.Codigos.UltimoPara($"{actor}@ascenso.local");
        var incorrecto = codigo == "000000" ? "000001" : "000000";

        var primero = await Json(await Validar(cliente, actor, "h2", incorrecto));
        primero.GetProperty("codigo").GetString().Should().Be("Otp.Incorrecto");
        primero.GetProperty("intentosRestantes").GetInt32().Should().Be(2);
        (await Json(await Validar(cliente, actor, "h2", incorrecto))).GetProperty("intentosRestantes").GetInt32().Should().Be(1);
        (await Json(await Validar(cliente, actor, "h2", incorrecto))).GetProperty("codigo").GetString().Should().Be("Otp.IntentosAgotados");

        (await Json(await Validar(cliente, actor, "h2", codigo))).GetProperty("codigo").GetString().Should().Be("Otp.IntentosAgotados");
    }

    [Fact]
    public async Task ElCodigoNoSirveParaOtraHuellaYUnoNuevoReemplazaAlAnterior()
    {
        var actor = Guid.NewGuid();
        var cliente = _api.ClienteDe("Integracion", conSegundoFactor: false);
        await cliente.PostAsJsonAsync("api/identidad/otp/emitir", new { actorId = actor, operacion = Operacion, huella = "h3" });
        var primero = _api.Codigos.UltimoPara($"{actor}@ascenso.local");

        (await Json(await Validar(cliente, actor, "otra-huella", primero))).GetProperty("codigo").GetString().Should().Be("Otp.NoSolicitado");

        await cliente.PostAsJsonAsync("api/identidad/otp/emitir", new { actorId = actor, operacion = Operacion, huella = "h3" });
        var segundo = _api.Codigos.UltimoPara($"{actor}@ascenso.local");
        if (segundo != primero)
            (await Validar(cliente, actor, "h3", primero)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Validar(cliente, actor, "h3", segundo)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task DemasiadasSolicitudesSeguidasResponden429YDatosIncompletos400()
    {
        var actor = Guid.NewGuid();
        var cliente = _api.ClienteDe("Integracion", conSegundoFactor: false);
        for (var i = 0; i < 5; i++)
            (await cliente.PostAsJsonAsync("api/identidad/otp/emitir", new { actorId = actor, operacion = Operacion, huella = $"h{i}" }))
                .StatusCode.Should().Be(HttpStatusCode.OK);

        var sexta = await cliente.PostAsJsonAsync("api/identidad/otp/emitir", new { actorId = actor, operacion = Operacion, huella = "h9" });
        sexta.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        (await Json(sexta)).GetProperty("codigo").GetString().Should().Be("Otp.DemasiadasSolicitudes");

        var incompleta = await cliente.PostAsJsonAsync("api/identidad/otp/emitir", new { actorId = actor, operacion = "" });
        incompleta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Json(incompleta)).GetProperty("codigo").GetString().Should().StartWith("Validacion.");
    }

    private static Task<HttpResponseMessage> Validar(HttpClient cliente, Guid actor, string huella, string codigo) =>
        cliente.PostAsJsonAsync("api/identidad/otp/validar", new { actorId = actor, operacion = Operacion, huella, codigo });

    private static async Task<JsonElement> Json(HttpResponseMessage respuesta) =>
        JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync()).RootElement;
}
