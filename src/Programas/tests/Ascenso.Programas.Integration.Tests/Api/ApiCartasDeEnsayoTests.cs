using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Ascenso.Programas.Application.Ofertas;
using Ascenso.Programas.Application.Universidades;
using Ascenso.Programas.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Programas.Integration.Tests.Api;

[Collection(ColeccionPostgreSql.Nombre)]
public sealed class ApiCartasDeEnsayoTests(ApiDePrueba api) : IClassFixture<ApiDePrueba>
{
    [Fact]
    public async Task Guardar_EnsayoAutorizado_PermiteRepetirLaCompensacion()
    {
        using var host = api.WithWebHostBuilder(builder => builder
            .UseSetting("Otorgamiento:EnsayoHabilitado", "true")
            .UseSetting("GESTION_BECAS_PRESUPUESTO_CLIENT_ID", "gestion-ensayo"));
        using var cliente = host.CreateClient();
        var ruta = $"/internos/ensayo/programas/{Guid.NewGuid()}/cartas/{Guid.NewGuid()}";
        var datos = new DatosDeLaCarta("Persona de prueba", "V-12345678", "Beca de ensayo", "Universidad",
            "Ingeniería", "Monto fijo", 900m, 2, ["Mantener el promedio"], false, DateTimeOffset.UtcNow.AddDays(3));

        cliente.DefaultRequestHeaders.Authorization = new("Bearer", ApiDePrueba.Token("Integracion", cliente: "otro"));
        using var denegada = await cliente.PutAsJsonAsync(ruta, datos);
        denegada.StatusCode.Should().Be(HttpStatusCode.NotFound);

        cliente.DefaultRequestHeaders.Authorization = new("Bearer", ApiDePrueba.Token("Integracion", cliente: "gestion-ensayo"));
        using var creada = await cliente.PutAsJsonAsync(ruta, datos);
        creada.EnsureSuccessStatusCode();
        var referencia = (await creada.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("ruta").GetString()!;
        using var repetida = await cliente.PutAsJsonAsync(ruta, datos);
        repetida.EnsureSuccessStatusCode();
        (await repetida.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("ruta").GetString().Should().Be(referencia);

        using var alcance = host.Services.CreateScope();
        var almacen = alcance.ServiceProvider.GetRequiredService<IAlmacenDeDocumentos>();
        var pdf = await almacen.LeerAsync(referencia);
        Encoding.Latin1.GetString(pdf!).Should().StartWith("%PDF-1.4").And.Contain("Mantener el promedio");
        using var eliminada = await cliente.DeleteAsync(ruta);
        eliminada.StatusCode.Should().Be(HttpStatusCode.NoContent);
        using var eliminadaOtraVez = await cliente.DeleteAsync(ruta);
        eliminadaOtraVez.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await almacen.LeerAsync(referencia)).Should().BeNull();
    }

    [Theory]
    [InlineData(false, "gestion", HttpStatusCode.NotFound)]
    [InlineData(true, "otro", HttpStatusCode.NotFound)]
    [InlineData(true, "gestion", HttpStatusCode.OK)]
    public async Task Guardar_SinEnsayo_SoloGestionConProgramasPausadoPuedeEscribir(
        bool pausada, string clienteId, HttpStatusCode esperado)
    {
        using var host = api.WithWebHostBuilder(builder => builder
            .UseSetting("Otorgamiento:EnsayoHabilitado", "false")
            .UseSetting("Otorgamiento:EscrituraPausada", pausada.ToString())
            .UseSetting("GESTION_BECAS_PRESUPUESTO_CLIENT_ID", "gestion"));
        using var cliente = host.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new("Bearer", ApiDePrueba.Token("Integracion", cliente: clienteId));
        var programa = Guid.NewGuid();
        var oferta = Guid.NewGuid();
        var ruta = $"/internos/otorgamiento/programas/{programa}/cartas/{oferta}/gestion";
        var datos = new DatosDeLaCarta("Persona", "V-12345678", "Beca", "Universidad",
            "Ingeniería", "Monto fijo", 900m, 2, ["Mantener el promedio"], false, DateTimeOffset.UtcNow.AddDays(3));
        using var creada = await cliente.PutAsJsonAsync(ruta, datos);
        creada.StatusCode.Should().Be(esperado);
        if (esperado != HttpStatusCode.OK)
        {
            (await cliente.DeleteAsync(ruta)).StatusCode.Should().Be(HttpStatusCode.NotFound);
            return;
        }

        var referencia = (await creada.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("ruta").GetString();
        referencia.Should().Be($"cartas/gestion/{programa}/{oferta}.pdf");
        using var alcance = host.Services.CreateScope();
        var almacen = alcance.ServiceProvider.GetRequiredService<IAlmacenDeDocumentos>();
        var historica = $"cartas/{programa}/{oferta}.pdf";
        await almacen.GuardarAsync([1, 2, 3], historica, "application/pdf", default);
        Encoding.Latin1.GetString(await cliente.GetByteArrayAsync(ruta)).Should().StartWith("%PDF-");
        (await cliente.DeleteAsync(ruta)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await cliente.DeleteAsync(ruta)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await cliente.GetAsync(ruta)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await almacen.LeerAsync(historica)).Should().Equal(1, 2, 3);
    }
}
