using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Application.Revisiones;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Domain.Revisiones;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Ascenso.Desembolsos.Integration.Tests.Infraestructura;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;

namespace Ascenso.Desembolsos.Integration.Tests.Api;

[Collection(PostgresCollection.Nombre)]
public sealed class AlertasDeRevisionApiTests(PostgresFixture postgres)
{
    private const string Ruta = "/api/desembolsos/alertas/revision-de-suspension";

    [Fact]
    public async Task AlertasDeRevisionApi_ConAlcanceDeProgramas_FiltraYQuitaAvisoAlCerrar()
    {
        using var api = new ApiDePrueba(postgres);
        var coordinador = UsuarioId.Nuevo();
        var alcance = Substitute.For<IAlcanceDeAlertasDeRevision>();
        var programas = new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };
        alcance.Obtener(coordinador, Arg.Any<CancellationToken>())
            .Returns(Result.Exito<IReadOnlyCollection<Guid>>(programas[..2]));
        using var host = api.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.RemoveAll<IAlcanceDeAlertasDeRevision>();
            s.AddSingleton(alcance);
        }));
        var becario = Guid.NewGuid();
        var becas = new List<Guid>();
        var ahora = new DateTimeOffset(2027, 1, 15, 12, 0, 0, TimeSpan.Zero);
        var hoy = DateOnly.FromDateTime(ahora.DateTime);
        await using (var db = postgres.CrearContexto())
        {
            foreach (var programa in programas)
            {
                var beca = Guid.NewGuid();
                becas.Add(beca);
                var suspension = Guid.NewGuid();
                db.Add(new BecaParaPagosFila
                {
                    BecaId = beca, BecarioId = becario, ProgramaId = programa, Estado = "Suspendida", Periodo = "2027-1",
                    Moneda = "USD", ActualizadaEn = ahora, VersionDeEstado = 3, VersionFinanciera = 3,
                    Suspension = JsonSerializer.Serialize(new SuspensionParaPagos(suspension, "PausaSolicitada", "Motivo", "Revisar", hoy, false))
                });
                db.Add(RevisionDeSuspension.Registrar(suspension, beca, programa, "PausaSolicitada", "Motivo", hoy, ahora, 3).Valor);
                db.Add(new AlertaDeRevisionDto(suspension, beca, programa, coordinador.Valor, "Becario", "Programa", "Motivo",
                    0, 1, hoy, "https://portal.example", null, ahora));
            }
            await db.SaveChangesAsync();
        }

        using var cliente = host.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new("Bearer", ApiDePrueba.Token(coordinador, ["Coordinador"], null));
        var alertas = await cliente.GetFromJsonAsync<AlertaDeRevisionDto[]>(Ruta);
        Assert.Equal(becas.Take(2).Order(), alertas!.Select(a => a.BecaId).Order());

        using var integracion = host.CreateClient();
        integracion.DefaultRequestHeaders.Authorization = new("Bearer", ApiDePrueba.Token(UsuarioId.Nuevo(), ["Integracion"], null));
        var cierre = new { eventoId = Guid.NewGuid(), tipo = "BecaConcluida", origen = "Ascenso.GestionDeBecas",
            ocurridoEn = ahora, contenido = new { becaId = becas[0], becarioId = becario, programaId = programas[0],
                causa = "FinDePeriodo", instante = ahora, versionFinancieraAnterior = 3, versionDeEstado = 4 } };
        Assert.Equal(HttpStatusCode.Accepted, (await integracion.PostAsJsonAsync("/internos/eventos", cierre)).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await integracion.PostAsJsonAsync("/internos/eventos", cierre)).StatusCode);
        alertas = await cliente.GetFromJsonAsync<AlertaDeRevisionDto[]>(Ruta);
        Assert.Equal(becas[1], Assert.Single(alertas!).BecaId);
    }

    [Theory]
    [InlineData(null, false, HttpStatusCode.Unauthorized)]
    [InlineData("Becario", true, HttpStatusCode.Forbidden)]
    [InlineData("Coordinador", false, HttpStatusCode.Forbidden)]
    public async Task AlertasDeRevisionApi_SinCoordinadorConSegundoFactor_DeniegaAcceso(string? rol, bool otp, HttpStatusCode esperado)
    {
        using var api = new ApiDePrueba(postgres);
        using var cliente = rol is null ? api.CreateClient() :
            api.ConToken(ApiDePrueba.Token(UsuarioId.Nuevo(), [rol], null, segundoFactor: otp));
        using var respuesta = await cliente.GetAsync(Ruta);
        Assert.Equal(esperado, respuesta.StatusCode);
    }
}
