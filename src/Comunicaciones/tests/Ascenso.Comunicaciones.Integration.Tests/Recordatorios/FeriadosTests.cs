using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Ascenso.Comunicaciones.Application.Abstracciones;
using Ascenso.Comunicaciones.Application.Consultas;
using Ascenso.Comunicaciones.Infrastructure.Consultas;
using Ascenso.Comunicaciones.Infrastructure.Mensajeria;
using Ascenso.Comunicaciones.Infrastructure.Persistencia;
using Ascenso.Comunicaciones.Infrastructure.Recordatorios;
using Ascenso.Comunicaciones.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Ascenso.Comunicaciones.Integration.Tests.Recordatorios;

/// <summary>Tarea 1.3 · HU-66: feriados configurables en el cálculo de días hábiles y su validación estricta.</summary>
public sealed class HorarioDeLaFundacionFeriadosTests
{
    private static HorarioDeLaFundacion Crear(Dictionary<string, string?> valores) =>
        new(Substitute.For<IReloj>(), new ConfigurationBuilder().AddInMemoryCollection(valores).Build());

    [Fact]
    public void Feriados_VariableDeEntornoConComaYPuntoYComa_LosLee()
    {
        var horario = Crear(new()
        {
            ["FUNDACION_FERIADOS"] = "2026-12-09; 2026-12-10,2026-12-24"
        });

        horario.Feriados.Should().BeEquivalentTo(new[]
        {
            new DateOnly(2026, 12, 9), new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 24)
        });
    }

    [Fact]
    public void Feriados_SeccionComoArreglo_LosLee()
    {
        var horario = Crear(new()
        {
            ["Fundacion:Feriados:0"] = "2026-12-09",
            ["Fundacion:Feriados:1"] = "2026-12-10"
        });

        horario.Feriados.Should().BeEquivalentTo(new[] { new DateOnly(2026, 12, 9), new DateOnly(2026, 12, 10) });
    }

    [Fact]
    public void Feriados_SeccionComoTexto_LosLee()
    {
        var horario = Crear(new()
        {
            ["Fundacion:Feriados"] = "2026-12-09;2026-12-10"
        });

        horario.Feriados.Should().BeEquivalentTo(new[] { new DateOnly(2026, 12, 9), new DateOnly(2026, 12, 10) });
    }

    [Fact]
    public void SinFeriadosConfigurados_ConjuntoVacio()
    {
        Crear(new()).Feriados.Should().BeEmpty();
    }

    [Theory]
    [InlineData("FUNDACION_FERIADOS", "09-12-2026")]
    [InlineData("FUNDACION_FERIADOS", "2026-02-30")]
    [InlineData("FUNDACION_FERIADOS", "2026-12-09,no-fecha")]
    [InlineData("Fundacion:Feriados", "2026/12/09")]
    [InlineData("Fundacion:Feriados:0", "2026-13-01")]
    public void FechaMalformada_LanzaInvalidOperationExceptionAlConstruir(string clave, string valor)
    {
        Action crear = () => Crear(new() { [clave] = valor });

        crear.Should().Throw<InvalidOperationException>().WithMessage($"*{clave}*");
    }
}

/// <summary>Variante de la API con un feriado fijo y reloj controlado para probar la detección sin respuesta.</summary>
public sealed class ApiDePruebaConFeriados : ApiDePrueba
{
    public static readonly DateOnly Feriado = new(2026, 12, 9);
    public static readonly DateTimeOffset Ahora = new(2026, 12, 14, 16, 0, 0, TimeSpan.Zero);

    protected override void ConfigurarAjustes(IWebHostBuilder builder) =>
        builder.UseSetting("FUNDACION_FERIADOS", "2026-12-09");
}

public sealed class ConsultasSinRespuestaConFeriadosTests : IClassFixture<ApiDePruebaConFeriados>
{
    private const string Bandeja = "api/comunicaciones/consultas/bandeja";
    private readonly ApiDePruebaConFeriados _api;

    public ConsultasSinRespuestaConFeriadosTests(ApiDePruebaConFeriados api)
    {
        _api = api;
        _api.Reloj.Fijo = ApiDePruebaConFeriados.Ahora;
    }

    [Fact]
    public async Task BandejaYDeteccion_FeriadoEntreSemana_LoExcluyen()
    {
        var cuenta = Guid.NewGuid();
        var postulacion = Guid.NewGuid();
        var sobre = new
        {
            eventoId = Guid.NewGuid(), nombre = "PostulacionRecibida", version = 1, origen = "Ascenso.Postulaciones",
            ocurridoEn = ApiDePruebaConFeriados.Ahora, actor = cuenta, programaId = ApiDePrueba.ProgramaConCoordinador,
            personaId = cuenta, datos = new { postulacionId = postulacion }
        };
        (await _api.ClienteDeServicio().PostAsJsonAsync("internos/eventos", sobre)).StatusCode.Should().Be(HttpStatusCode.OK);
        await _api.Services.GetRequiredService<ProcesadorDeEventosRecibidos>().ProcesarPendientes();

        var postulante = _api.ClienteDe("Postulante", sujeto: cuenta);
        var formulario = new MultipartFormDataContent
        {
            { new StringContent("Postulacion"), "tipoDeExpediente" },
            { new StringContent(postulacion.ToString()), "expedienteId" },
            { new StringContent("Consulta con feriado"), "asunto" },
            { new StringContent("¿Cuándo responden?"), "texto" }
        };
        var abierta = await postulante.PostAsync("api/comunicaciones/consultas", formulario);
        abierta.StatusCode.Should().Be(HttpStatusCode.Created, await abierta.Content.ReadAsStringAsync());
        var consulta = (await abierta.Content.ReadFromJsonAsync<ConsultaDto>(ApiJson.Opciones))!;

        var esperandoDesde = new DateTimeOffset(2026, 12, 8, 16, 0, 0, TimeSpan.Zero);
        await using (var alcance = _api.Services.CreateAsyncScope())
            await alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>().Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE comunicaciones.consulta SET esperando_desde = {esperandoDesde} WHERE id = {consulta.Id}");

        var coordinador = _api.ClienteDe("Coordinador", sujeto: ApiDePrueba.CoordinadorDelPrograma);
        var respuestaBandeja = await coordinador.GetAsync(Bandeja);
        respuestaBandeja.StatusCode.Should().Be(HttpStatusCode.OK, await respuestaBandeja.Content.ReadAsStringAsync());
        var fila = (await respuestaBandeja.Content.ReadFromJsonAsync<List<ResumenDeConsultaDto>>(ApiJson.Opciones))!
            .Should().ContainSingle(c => c.Id == consulta.Id).Subject;
        fila.DiasHabilesSinRespuesta.Should().Be(3);
        fila.Resaltada.Should().BeTrue();

        var trabajo = _api.Services.GetRequiredService<TrabajoConsultasSinRespuesta>();
        (await trabajo.Ejecutar()).Should().BeGreaterThanOrEqualTo(1);
        (await trabajo.Ejecutar()).Should().Be(0);

        await _api.Services.GetRequiredService<DespachadorDeOutbox>().ProcesarPendientesAsync();
        await using var lectura = _api.Services.CreateAsyncScope();
        var db = lectura.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
        var avisos = (await db.Notificaciones.AsNoTracking()
                .Where(n => n.Tipo == "ConsultaSinRespuesta").ToListAsync())
            .Where(n => n.Destinatario.CuentaId.Valor == ApiDePrueba.CoordinadorDelPrograma)
            .ToList();
        avisos.Should().ContainSingle(a => a.Contenido.Enlace == $"/consultas/{consulta.Id}")
            .Which.Contenido.QueOcurrio.Should().Contain("3 días hábiles");
    }
}
