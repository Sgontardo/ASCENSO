using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Programas.Integration.Tests.Apoyo;

namespace Ascenso.Programas.Integration.Tests.Api;

[Collection(ColeccionPostgreSql.Nombre)]
public sealed class ApiCondicionesParaCiclosTests(ApiDePrueba api) : IClassFixture<ApiDePrueba>
{
    [Fact]
    public async Task ConsultarResponsable_SegunRol_SoloAutorizaIntegracion()
    {
        var programa = await api.RegistrarProgramaVigenteAsync();
        var ruta = $"/internos/programas/{programa.Id}/responsable";
        using var direccion = api.Cliente("Direccion");
        using var integracion = api.Cliente("Integracion", con2FA: false);
        Assert.Equal(HttpStatusCode.Forbidden, (await direccion.GetAsync(ruta)).StatusCode);
        var datos = await integracion.GetFromJsonAsync<JsonElement>(ruta);
        Assert.Equal(programa.CoordinadorId, datos.GetProperty("coordinadorId").GetGuid());
        Assert.StartsWith("Beca Vigente", datos.GetProperty("nombre").GetString());
    }

    [Fact]
    public async Task ConsultarCondiciones_DesdePostulaciones_DevuelveConfiguracionAprobadaYCupo()
    {
        var universidad = await api.RegistrarUniversidadAsync();
        var programa = await api.RegistrarProgramaVigenteAsync(cupo: 3, universidadElegible: universidad);
        using var integracion = api.Cliente("Integracion", con2FA: false);
        using var direccion = api.Cliente("Direccion");
        var ruta = $"/api/programas/{programa.Id}/condiciones-para-ciclo";
        Assert.Equal(HttpStatusCode.Forbidden, (await direccion.GetAsync(ruta)).StatusCode);

        var reserva = await integracion.PostAsJsonAsync($"/api/programas/{programa.Id}/reservas", new
        {
            Origen = "Oferta", OrigenId = Guid.NewGuid(), PeriodoAcademicoId = Guid.NewGuid(),
            Monto = 1_000m, OperacionId = Guid.NewGuid()
        });
        Assert.Equal(HttpStatusCode.Created, reserva.StatusCode);

        var datos = await integracion.GetFromJsonAsync<JsonElement>(ruta);
        Assert.Equal("Vigente", datos.GetProperty("estado").GetString());
        Assert.Equal(programa.CoordinadorId, datos.GetProperty("coordinadorId").GetGuid());
        Assert.Equal(3, datos.GetProperty("cupoTotal").GetInt32());
        Assert.Equal(2, datos.GetProperty("cupoDisponible").GetInt32());
        Assert.Equal(1, datos.GetProperty("ofertasVigentes").GetInt32());
        Assert.Equal(0, datos.GetProperty("becasVigentes").GetInt32());
        var elegibilidad = datos.GetProperty("elegibilidad");
        Assert.StartsWith("Beca Vigente", elegibilidad.GetProperty("nombrePrograma").GetString());
        Assert.Equal(universidad.Id, elegibilidad.GetProperty("universidadesIds")[0].GetGuid());
        Assert.Equal(elegibilidad.GetProperty("carrerasIds")[0].GetGuid(),
            elegibilidad.GetProperty("universidades")[0].GetProperty("carreraIds")[0].GetGuid());
        Assert.Contains(elegibilidad.GetProperty("carrerasIds")[0].GetGuid(), universidad.Carreras.Values);
        Assert.Equal("Ingeniería Informática",
            elegibilidad.GetProperty("universidades")[0].GetProperty("carreras")[0].GetProperty("nombre").GetString());
        Assert.Equal(15m, elegibilidad.GetProperty("condiciones")[0].GetProperty("minimo").GetDecimal());
    }
}
