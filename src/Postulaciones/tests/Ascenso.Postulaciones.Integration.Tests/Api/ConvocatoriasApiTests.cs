using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Domain.Ciclos;
using Ascenso.Postulaciones.Infrastructure.Adaptadores;
using Ascenso.Postulaciones.Infrastructure.Persistencia;
using Ascenso.Postulaciones.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Postulaciones.Integration.Tests.Api;

[Collection(ColeccionBaseDeDatos.Nombre)]
public sealed class ConvocatoriasApiTests(BaseDeDatosFixture bd)
{
    [Fact]
    public async Task ConsultarConvocatoria_AnonimaYPersonalizada_UsaMismaVentana()
    {
        var reloj = new RelojDePrueba { AhoraUtc = new(2040, 6, 3, 12, 0, 0, TimeSpan.Zero) };
        var elegible = new UniversidadDelCiclo(ConveniosSimuladoAdapter.UniversidadDemoId,
            [ConveniosSimuladoAdapter.CarreraDemoId], "Universidad de prueba",
            [new(ConveniosSimuladoAdapter.CarreraDemoId, "Informática")]);
        var abreAhora = CrearCiclo(reloj.AhoraUtc, reloj.AhoraUtc.AddHours(1), EstadoCiclo.Programado, elegible);
        var otro = CrearCiclo(reloj.AhoraUtc.AddDays(-1), reloj.AhoraUtc.AddHours(2), EstadoCiclo.Abierto, elegible);
        var vencido = CrearCiclo(reloj.AhoraUtc.AddDays(-1), reloj.AhoraUtc, EstadoCiclo.Abierto, elegible);
        var cerrado = CrearCiclo(reloj.AhoraUtc.AddDays(-2), reloj.AhoraUtc.AddDays(-1), EstadoCiclo.Cerrado, elegible);
        var siguiente = CrearCiclo(reloj.AhoraUtc.AddDays(1), reloj.AhoraUtc.AddDays(2), EstadoCiclo.Programado, elegible);
        var otroProximo = CrearCiclo(reloj.AhoraUtc.AddDays(2), reloj.AhoraUtc.AddDays(3), EstadoCiclo.Programado, elegible);
        await using var servicios = bd.CrearServicios(s => s.AddSingleton<IReloj>(reloj));
        await using var scope = servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        // Este programa admite la misma carrera en otra universidad, pero no en la del perfil.
        var noElegible = CrearCiclo(reloj.AhoraUtc, reloj.AhoraUtc.AddHours(3), EstadoCiclo.Abierto,
            elegible with { CarreraIds = [] }, elegible with { UniversidadId = Guid.NewGuid() });
        db.Ciclos.AddRange(abreAhora, otro, vencido, cerrado, otroProximo, siguiente, noElegible);
        await db.SaveChangesAsync();

        using var api = new ApiDePrueba(bd);
        using var servidor = api.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<IReloj>(reloj)));
        using var publico = servidor.CreateClient();
        using var postulante = servidor.CreateClient();
        var cuenta = Guid.NewGuid().ToString();
        postulante.DefaultRequestHeaders.Authorization = new("Bearer", ApiDePrueba.Token(cuenta, ["Postulante"]));

        var listado = await publico.GetAsync("/convocatorias");
        listado.EnsureSuccessStatusCode();
        Assert.True(listado.Headers.CacheControl!.NoStore);
        Assert.Contains("Authorization", listado.Headers.Vary);
        var datos = await listado.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(new[] { abreAhora.Id, otro.Id, noElegible.Id }, Ids(datos, "abiertas"));
        Assert.Empty(Ids(datos, "proximas"));
        Assert.Equal(JsonValueKind.Null, datos.GetProperty("abiertas")[0].GetProperty("puedePostular").ValueKind);

        var ruta = $"/convocatorias/{abreAhora.Id}";
        var sinPerfil = await postulante.GetFromJsonAsync<JsonElement>(ruta);
        Assert.True(sinPerfil.GetProperty("requierePerfil").GetBoolean());
        Assert.False(sinPerfil.GetProperty("puedePostular").GetBoolean());
        var perfil = await postulante.PostAsJsonAsync("/perfil", new
        {
            tipoIdentificacion = "V", numeroIdentificacion = "87261952", correo = "hu04@correo.com",
            telefono = "04121234567", direccion = "Dirección de prueba", universidadId = elegible.UniversidadId,
            carreraId = elegible.CarreraIds[0], condicionAcademica = "Matriculado", ingresoFamiliar = 10000, integrantes = 2
        });
        Assert.Equal(HttpStatusCode.Created, perfil.StatusCode);

        var detalle = await postulante.GetFromJsonAsync<JsonElement>(ruta);
        Assert.True(detalle.GetProperty("puedePostular").GetBoolean());
        Assert.Equal("Elegible", detalle.GetProperty("elegibilidad").GetString());
        Assert.Equal("Beca de prueba", detalle.GetProperty("programa").GetString());
        Assert.Equal(75, detalle.GetProperty("porcentajeCobertura").GetInt32());
        Assert.Equal(15, detalle.GetProperty("promedioMinimo").GetInt32());
        Assert.Equal(10, detalle.GetProperty("cupo").GetInt32());
        Assert.Equal(abreAhora.LimiteSubsanacion, detalle.GetProperty("limiteSubsanacion").GetDateTimeOffset());
        Assert.Equal(3, detalle.GetProperty("documentos").GetArrayLength());
        Assert.False(detalle.GetProperty("documentos")[2].GetProperty("obligatorio").GetBoolean());
        Assert.DoesNotContain("hu04@correo.com", detalle.GetRawText());
        using var coordinador = servidor.CreateClient();
        coordinador.DefaultRequestHeaders.Authorization = new("Bearer", ApiDePrueba.Token(cuenta, ["Coordinador de programa"]));
        var comoCoordinador = await coordinador.GetFromJsonAsync<JsonElement>(ruta);
        Assert.Equal(JsonValueKind.Null, comoCoordinador.GetProperty("elegibilidad").ValueKind);
        Assert.False(comoCoordinador.GetProperty("requierePerfil").GetBoolean());
        var inelegible = await postulante.GetFromJsonAsync<JsonElement>($"/convocatorias/{noElegible.Id}");
        Assert.False(inelegible.GetProperty("puedePostular").GetBoolean());
        Assert.Equal("Tu carrera no es elegible en este programa", inelegible.GetProperty("mensajeElegibilidad").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await publico.GetAsync($"/convocatorias/{vencido.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await publico.GetAsync($"/convocatorias/{cerrado.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await publico.GetAsync($"/convocatorias/{siguiente.Id}")).StatusCode);
        var lector = scope.ServiceProvider.GetRequiredService<ICiclosLectura>();
        Assert.True((await lector.ObtenerCicloAsync(abreAhora.Id))!.Abierto);

        reloj.AhoraUtc = noElegible.Cierre;
        Assert.False((await lector.ObtenerCicloAsync(abreAhora.Id))!.Abierto);
        Assert.Equal(HttpStatusCode.NotFound, (await publico.GetAsync(ruta)).StatusCode);
        var sinAbiertas = await publico.GetFromJsonAsync<JsonElement>("/convocatorias");
        Assert.Empty(Ids(sinAbiertas, "abiertas"));
        Assert.Equal(new[] { siguiente.Id, otroProximo.Id }, Ids(sinAbiertas, "proximas"));
    }

    private static Guid[] Ids(JsonElement datos, string campo) =>
        datos.GetProperty(campo).EnumerateArray().Select(c => c.GetProperty("id").GetGuid()).ToArray();

    private static CicloRegistro CrearCiclo(DateTimeOffset apertura, DateTimeOffset cierre,
        EstadoCiclo estado, params UniversidadDelCiclo[] universidades)
    {
        var json = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        return new CicloRegistro
        {
            Id = Guid.NewGuid(), ProgramaId = Guid.NewGuid(), PeriodoAcademicoId = Guid.NewGuid(), PeriodoAcademico = "2040-1",
            Apertura = apertura, Cierre = cierre, LimiteSubsanacion = cierre.AddDays(1), Cupo = 10,
            Estado = estado, PromedioMinimo = 15, UmbralIngreso = 50,
            Documentos = JsonSerializer.Serialize<DocumentoRequerido[]>(
                [new("ConstanciaAcademica", true), new("Identificación", true), new("Referencia", false)], json),
            Elegibilidad = JsonSerializer.Serialize(new ElegibilidadHeredada(universidades.Select(u => u.UniversidadId).ToArray(),
                universidades.SelectMany(u => u.CarreraIds).ToArray(), "Parcial", "4 periodos", universidades,
                PorcentajeCobertura: 75, NombrePrograma: "Beca de prueba"), json)
        };
    }

    private sealed class RelojDePrueba : IReloj
    {
        public DateTimeOffset AhoraUtc { get; set; }
    }
}
