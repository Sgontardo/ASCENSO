using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Programas.Application.Periodos;
using Ascenso.Programas.Domain.Ofertas;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Programas.Reservas;
using Ascenso.Programas.Domain.Shared;
using Ascenso.Programas.Domain.Universidades;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Ascenso.Programas.Integration.Tests.Api;

/// <summary>
/// GET /internos/periodos/{codigo}/en-uso (CA-78.6, §8.1).
/// </summary>
[Collection(ColeccionPostgreSql.Nombre)]
public sealed class PeriodosEnUsoApiTests : IClassFixture<ApiDePrueba>
{
    private readonly ApiDePrueba _api;

    public PeriodosEnUsoApiTests(ApiDePrueba api) => _api = api;

    private sealed class ResolutorFijo(Guid? id, bool falla = false) : IResolutorDePeriodoPorCodigo
    {
        public Task<Guid?> ResolverAsync(string codigo, CancellationToken ct = default)
            => falla ? throw new HttpRequestException("Calendario caído") : Task.FromResult(id);
    }

    private HttpClient ConResolver(Guid? id, bool falla = false, string rol = "Integracion")
    {
        var fabrica = _api.WithWebHostBuilder(builder => builder.ConfigureTestServices(servicios =>
        {
            servicios.RemoveAll<IResolutorDePeriodoPorCodigo>();
            servicios.AddSingleton<IResolutorDePeriodoPorCodigo>(new ResolutorFijo(id, falla));
        }));
        var cliente = fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", ApiDePrueba.Token(rol, con2FA: false));
        return cliente;
    }

    private async Task SembrarProgramaAsync(Guid periodoId, bool enPeriodoInicio = true)
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<BecasDbContext>();
        var programa = ProgramaDeBeca.Registrar(
            NombrePrograma.Crear("Beca Periodo " + Guid.NewGuid().ToString("N")[..8]).Valor, null,
            enPeriodoInicio ? periodoId : Guid.NewGuid(), Cobertura.Total(), Cupo.Crear(2).Valor,
            DuracionEnPeriodos.Crear(4).Valor, false, false, Guid.NewGuid(),
            [new NuevoAporte(Guid.NewGuid(), Dinero.Crear(1_000m).Valor, enPeriodoInicio ? null : periodoId)],
            DateTimeOffset.UtcNow).Valor;
        db.Programas.Add(programa);
        await db.SaveChangesAsync();
    }

    private async Task SembrarReservaAsync(Guid periodoId)
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<BecasDbContext>();
        var programa = ProgramaDeBeca.Registrar(
            NombrePrograma.Crear("Beca Reserva " + Guid.NewGuid().ToString("N")[..8]).Valor, null,
            Guid.NewGuid(), Cobertura.Total(), Cupo.Crear(2).Valor, DuracionEnPeriodos.Crear(4).Valor,
            false, false, Guid.NewGuid(), [new NuevoAporte(Guid.NewGuid(), Dinero.Crear(1_000m).Valor)],
            DateTimeOffset.UtcNow).Valor;
        typeof(ProgramaDeBeca).GetProperty(nameof(ProgramaDeBeca.Estado))!.SetValue(programa, EstadoPrograma.Vigente);
        programa.Reservar(new SolicitudDeReserva(OrigenDeReserva.Oferta, Guid.NewGuid(), periodoId, 100m, Guid.NewGuid()),
            DateTimeOffset.UtcNow).EsExito.Should().BeTrue();
        db.Programas.Add(programa);
        await db.SaveChangesAsync();
    }

    private async Task SembrarOfertaAsync(Guid periodoId)
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<BecasDbContext>();
        var oferta = OfertaDeBeca.Emitir(Guid.NewGuid(),
            new DatosDeOferta(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
                Guid.NewGuid(), periodoId, OrigenDeOferta.Ranking), TipoCobertura.Total, 1_000m,
            Dinero.Crear(1_000m).Valor, 2, [], false, 10,
            ReferenciaDeArchivo.Crear("cartas/test.pdf", "application/pdf", 100).Valor, Guid.NewGuid(),
            DateTimeOffset.UtcNow).Valor;
        db.Ofertas.Add(oferta);
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task PeriodoEnUsoPorPrograma_AporteReservaUOferta_DevuelveTrue()
    {
        var periodo = Guid.NewGuid();
        await SembrarProgramaAsync(periodo);
        using (var cli = ConResolver(periodo))
        {
            var datos = await cli.GetFromJsonAsync<JsonElement>("/internos/periodos/2026-1/en-uso");
            datos.GetProperty("codigo").GetString().Should().Be("2026-1");
            datos.GetProperty("enUso").GetBoolean().Should().BeTrue();
            datos.GetProperty("motivo").GetString().Should().NotBeNullOrWhiteSpace();
        }

        var periodoAporte = Guid.NewGuid();
        await SembrarProgramaAsync(periodoAporte, enPeriodoInicio: false);
        using (var cli = ConResolver(periodoAporte))
        {
            var datos = await cli.GetFromJsonAsync<JsonElement>("/internos/periodos/2026-2/en-uso");
            datos.GetProperty("enUso").GetBoolean().Should().BeTrue();
        }

        var periodoReserva = Guid.NewGuid();
        await SembrarReservaAsync(periodoReserva);
        using (var cli = ConResolver(periodoReserva))
        {
            (await cli.GetFromJsonAsync<JsonElement>("/internos/periodos/2026-3/en-uso"))
                .GetProperty("enUso").GetBoolean().Should().BeTrue();
        }

        var periodoOferta = Guid.NewGuid();
        await SembrarOfertaAsync(periodoOferta);
        using (var cli = ConResolver(periodoOferta))
        {
            (await cli.GetFromJsonAsync<JsonElement>("/internos/periodos/2026-4/en-uso"))
                .GetProperty("enUso").GetBoolean().Should().BeTrue();
        }
    }

    [Fact]
    public async Task PeriodoSinDatos_DevuelveFalse_YRolServicioInternoPermitido()
    {
        using var cli = ConResolver(Guid.NewGuid(), rol: "ServicioInterno");

        var respuesta = await cli.GetAsync("/internos/periodos/2026-5/en-uso");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var datos = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        datos.GetProperty("codigo").GetString().Should().Be("2026-5");
        datos.GetProperty("enUso").GetBoolean().Should().BeFalse();
        datos.GetProperty("motivo").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("2026-0")]
    [InlineData("2026")]
    public async Task FormatoInvalido_400(string codigo)
    {
        using var cli = ConResolver(Guid.NewGuid());

        (await cli.GetAsync($"/internos/periodos/{codigo}/en-uso")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CalendarioCaido_503()
    {
        using var cli = ConResolver(null, falla: true);

        (await cli.GetAsync("/internos/periodos/2026-1/en-uso"))
            .StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
    }

    [Fact]
    public async Task SinJwt_401()
    {
        using var anonimo = _api.CreateClient();

        (await anonimo.GetAsync("/internos/periodos/2026-1/en-uso"))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
