using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Ascenso.Programas.Application.Universidades;
using Ascenso.Programas.Domain.Universidades;
using Ascenso.Programas.Infrastructure.Adapters;
using Ascenso.Programas.Integration.Tests.Apoyo;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Programas.Integration.Tests.Api;

/// <summary>
/// HU-30 tarea 5.1: universidades aliadas de extremo a extremo (CA-30.1 a CA-30.5, FA-1 a FA-4, RN-11, RN-12) y
/// rutas de convenios del Área 1.
/// </summary>
[Collection(ColeccionPostgreSql.Nombre)]
public class ApiUniversidadesAliadasTests : IClassFixture<ApiDePrueba>
{
    private const string Ruta = "/api/programas/universidades";
    private readonly ApiDePrueba _api;

    public ApiUniversidadesAliadasTests(ApiDePrueba api) => _api = api;

    private static async Task<JsonElement> Json(HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>();

    private Task<HttpResponseMessage> RegistrarAsync(object datos, byte[]? documento = null, string rol = "Direccion", bool con2FA = true)
        => _api.Cliente(rol, con2FA).PostAsync(Ruta, ApiDePrueba.Multipart(datos, documento));

    [Fact]
    public async Task CA301_CA305_Registro_201_ConvenioVigenteYDocumentoGuardado()
    {
        var r = await RegistrarAsync(ApiDePrueba.DatosDeUniversidad());

        r.StatusCode.Should().Be(HttpStatusCode.Created);
        r.Headers.Location.Should().NotBeNull();
        var u = await Json(r);
        u.GetProperty("disponible").GetBoolean().Should().BeTrue();
        u.GetProperty("carreras").GetArrayLength().Should().Be(2);
        u.GetProperty("datosBancarios").GetProperty("cuentaEnmascarada").GetString().Should().Be("****1234");
        u.GetRawText().Should().NotContain("01050123450000001234");
        var documento = u.GetProperty("convenios")[0].GetProperty("documento").GetString()!;
        File.Exists(Path.Combine(Path.GetTempPath(), "ascenso-pruebas-documentos", documento)).Should().BeTrue();
    }

    [Fact]
    public async Task CA302_FA1_RifRepetido_409ConLaExistente()
    {
        var rif = ApiDePrueba.RifNuevo();
        var existente = (await Json(await RegistrarAsync(ApiDePrueba.DatosDeUniversidad(rif)))).GetProperty("id").GetGuid();

        var r = await RegistrarAsync(ApiDePrueba.DatosDeUniversidad(rif.ToLowerInvariant().Replace("-", "")));

        r.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await Json(r)).GetProperty("universidadExistenteId").GetGuid().Should().Be(existente);
    }

    [Fact]
    public async Task CA303_SinCarreras_422()
    {
        var r = await RegistrarAsync(ApiDePrueba.DatosDeUniversidad(carreras: []));

        r.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Json(r)).GetProperty("title").GetString().Should().Be("Convenio.SinCarreras");
    }

    [Fact]
    public async Task FA2_FechasInvalidas_400()
    {
        var r = await RegistrarAsync(ApiDePrueba.DatosDeUniversidad(inicio: "2028-12-31", fin: "2026-01-01"));

        r.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Json(r)).GetProperty("title").GetString().Should().Be("Convenio.FechasInvalidas");
    }

    [Fact]
    public async Task ArchivoQueNoEsPdf_400()
    {
        (await RegistrarAsync(ApiDePrueba.DatosDeUniversidad(), Encoding.ASCII.GetBytes("no es un pdf")))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task FA3_RenovarYFA4_AgregarYRetirarCarrera()
    {
        var universidad = await _api.RegistrarUniversidadAsync();
        var cliente = _api.Cliente("Direccion");

        var renovado = await cliente.PostAsync($"{Ruta}/{universidad.Id}/convenios", ApiDePrueba.Multipart(
            new { Resumen = "Convenio renovado 2027", Inicio = "2026-06-01", Fin = "2030-12-31" }));
        renovado.StatusCode.Should().Be(HttpStatusCode.Created);
        (await Json(renovado)).GetProperty("convenios").GetArrayLength().Should().Be(2);

        var agregada = await cliente.PostAsJsonAsync($"{Ruta}/{universidad.Id}/carreras",
            new { Nombre = "Ingeniería Civil", PeriodoAcademicoId = Guid.NewGuid(), Costo = 1_500m });
        agregada.StatusCode.Should().Be(HttpStatusCode.Created);

        var retirada = await cliente.PostAsync($"{Ruta}/{universidad.Id}/carreras/{universidad.Carreras["Derecho"]}/retiro", null);
        retirada.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var carreras = await _api.Cliente("Integracion", con2FA: false)
            .GetFromJsonAsync<JsonElement>($"/api/programas/convenios/universidades/{universidad.Id}/carreras");
        carreras.EnumerateArray().Select(c => c.GetProperty("nombre").GetString())
            .Should().BeEquivalentTo("Ingeniería Informática", "Ingeniería Civil");
    }

    [Fact]
    public async Task DocumentoDelConvenio_LeeVigenteYVencido_SoloDireccionOCoordinadorConSegundoFactor()
    {
        var universidad = await _api.RegistrarUniversidadAsync();
        var otra = await _api.RegistrarUniversidadAsync();
        using var direccion = _api.Cliente("Direccion");
        var pdfNuevo = Encoding.ASCII.GetBytes("%PDF-1.4 convenio renovado");
        using var renovacion = await direccion.PostAsync($"{Ruta}/{universidad.Id}/convenios", ApiDePrueba.Multipart(
            new { Resumen = "Convenio renovado", Inicio = "2026-06-01", Fin = "2030-12-31" }, pdfNuevo));
        renovacion.StatusCode.Should().Be(HttpStatusCode.Created);
        var convenios = (await Json(renovacion)).GetProperty("convenios").EnumerateArray().ToArray();
        var vencido = convenios.Single(c => c.GetProperty("estado").GetString() == "Vencido").GetProperty("id").GetGuid();
        var vigente = convenios.Single(c => c.GetProperty("estado").GetString() == "Vigente").GetProperty("id").GetGuid();
        var rutaVencido = $"{Ruta}/{universidad.Id}/convenios/{vencido}/documento";
        var rutaVigente = $"{Ruta}/{universidad.Id}/convenios/{vigente}/documento";

        using var coordinador = _api.Cliente("Coordinador");
        using var anterior = await coordinador.GetAsync(rutaVencido);
        anterior.StatusCode.Should().Be(HttpStatusCode.OK);
        anterior.Content.Headers.ContentType!.MediaType.Should().Be("application/pdf");
        anterior.Headers.CacheControl!.NoStore.Should().BeTrue();
        (await anterior.Content.ReadAsByteArrayAsync()).Should().Equal(ApiDePrueba.PdfDePrueba);

        using var actual = await direccion.GetAsync(rutaVigente);
        actual.StatusCode.Should().Be(HttpStatusCode.OK);
        (await actual.Content.ReadAsByteArrayAsync()).Should().Equal(pdfNuevo);

        (await coordinador.GetAsync($"{Ruta}/{otra.Id}/convenios/{vencido}/documento")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        using var finanzas = _api.Cliente("AdministradorFinanciero");
        (await finanzas.GetAsync(rutaVigente)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        using var postulante = _api.Cliente("Postulante");
        (await postulante.GetAsync(rutaVencido)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        using var sinSegundoFactor = _api.Cliente("Coordinador", con2FA: false);
        (await sinSegundoFactor.GetAsync(rutaVencido)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        using var sinSesion = _api.CreateClient();
        (await sinSesion.GetAsync(rutaVigente)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task RN11_DatosBancarios_SolicitudYConfirmacionConElCodigo()
    {
        var universidad = await _api.RegistrarUniversidadAsync();
        var usuario = Guid.NewGuid();
        var cliente = _api.Cliente("Direccion", usuarioId: usuario);
        var nuevos = new { Banco = "Banesco", TipoDeCuenta = 2, NumeroDeCuenta = "01340000000000009876", Titular = "UCAB" };

        var solicitud = await cliente.PostAsJsonAsync($"{Ruta}/{universidad.Id}/datos-bancarios/solicitud", nuevos);
        solicitud.StatusCode.Should().Be(HttpStatusCode.Accepted);

        var huella = HuellaDeDatosBancarios.De(universidad.Id, new DatosBancariosDto("Banesco", TipoDeCuenta.Ahorro, "01340000000000009876", "UCAB"));
        var codigo = _api.Services.GetRequiredService<ServicioOtpSimulado>()
            .CodigoPendiente(usuario, UniversidadAliada.PropositoCambioDeDatosBancarios, huella)!;

        var incorrecto = await cliente.PutAsJsonAsync($"{Ruta}/{universidad.Id}/datos-bancarios", new { DatosBancarios = nuevos, Codigo = "000000" == codigo ? "111111" : "000000" });
        incorrecto.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        var confirmado = await cliente.PutAsJsonAsync($"{Ruta}/{universidad.Id}/datos-bancarios", new { DatosBancarios = nuevos, Codigo = codigo });
        confirmado.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var detalle = await cliente.GetFromJsonAsync<JsonElement>($"{Ruta}/{universidad.Id}");
        detalle.GetProperty("datosBancarios").GetProperty("cuentaEnmascarada").GetString().Should().Be("****9876");
    }

    [Fact]
    public async Task Area1_UniversidadesVigentes_ConElRolDeIntegracion()
    {
        var universidad = await _api.RegistrarUniversidadAsync();

        var vigentes = await _api.Cliente("Integracion", con2FA: false)
            .GetFromJsonAsync<JsonElement>("/api/programas/convenios/universidades-vigentes");

        var u = vigentes.EnumerateArray().Single(x => x.GetProperty("id").GetGuid() == universidad.Id);
        u.GetProperty("estadoConvenio").GetString().Should().Be("Vigente");
        (await _api.Cliente("Integracion", con2FA: false).GetAsync($"/api/programas/convenios/universidades/{Guid.NewGuid()}/carreras"))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Buscar_PorRif_DevuelveUniversidadYDetalle()
    {
        var universidad = await _api.RegistrarUniversidadAsync();
        var cliente = _api.Cliente("Direccion");

        (await cliente.GetFromJsonAsync<JsonElement>($"{Ruta}?buscar={universidad.Rif}"))
            .EnumerateArray().Should().ContainSingle(u => u.GetProperty("id").GetGuid() == universidad.Id);
        (await cliente.GetAsync($"{Ruta}/{Guid.NewGuid()}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task RN12_CoordinadorYDireccionSin2FA_403()
    {
        (await RegistrarAsync(ApiDePrueba.DatosDeUniversidad(), rol: "Coordinador")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await RegistrarAsync(ApiDePrueba.DatosDeUniversidad(), con2FA: false)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await _api.Cliente("AdministradorFinanciero").GetAsync("/api/programas/convenios/universidades-vigentes"))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
