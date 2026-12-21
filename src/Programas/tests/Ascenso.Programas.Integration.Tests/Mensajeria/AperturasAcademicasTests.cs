using System.Text.Json;
using Ascenso.Programas.Application.Aperturas;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Shared;
using Ascenso.Programas.Infrastructure;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Infrastructure.Persistence.Entities;
using Ascenso.Programas.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Programas.Integration.Tests.Mensajeria;

/// <summary>§2.2: emisión real en PostgreSQL con idempotencia y eventoId determinista.</summary>
[Collection(ColeccionPostgreSql.Nombre)]
public sealed class AperturasAcademicasTests
{
    private readonly BaseDeDatosFixture _bd;

    public AperturasAcademicasTests(BaseDeDatosFixture bd) => _bd = bd;

    private sealed class CalendarioFijo(PeriodoActualParaAperturas? periodo) : ICalendarioParaAperturas
    {
        public Task<PeriodoActualParaAperturas?> ObtenerPeriodoActualAsync(CancellationToken ct = default)
            => Task.FromResult(periodo);
    }

    private ServiceProvider Servicios(PeriodoActualParaAperturas? periodo)
    {
        var configuracion = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Programas"] = _bd.CadenaDeConexion,
            ["PROGRAMAS_CLAVE_CIFRADO"] = BaseDeDatosFixture.ClaveDeCifrado,
            ["Hangfire:Habilitado"] = "false"
        }).Build();
        var servicios = new ServiceCollection();
        servicios.AddInfrastructure(configuracion);
        servicios.AddSingleton<ICalendarioParaAperturas>(new CalendarioFijo(periodo));
        return servicios.BuildServiceProvider();
    }

    [Fact]
    public async Task EmiteEnOutboxUnaSolaVez_ConEventoIdDeterminista()
    {
        await _bd.LimpiarAsync();
        var periodo = new PeriodoActualParaAperturas(Guid.NewGuid(), "2026-2",
            new DateOnly(2026, 9, 1), new DateOnly(2027, 1, 26));
        var configuracionPrograma = ConfiguracionDelPrograma.Crear(new BorradorDeConfiguracion(
            [], [], ReglasDeRenovacion.Crear(14m, 30, false).Valor,
            PlazosDelPrograma.Crear(10, 5, 60, 20, 3).Valor, null), true).Valor;
        var programa = ProgramaDeBeca.Registrar(NombrePrograma.Crear("Beca Aperturas DB").Valor, null, Guid.NewGuid(),
            Cobertura.Total(), Cupo.Crear(5).Valor, DuracionEnPeriodos.Crear(4).Valor, false, false, Guid.NewGuid(),
            [new NuevoAporte(Guid.NewGuid(), Dinero.Crear(10_000m).Valor)], DateTimeOffset.UtcNow).Valor;
        typeof(ProgramaDeBeca).GetProperty(nameof(ProgramaDeBeca.Estado))!.SetValue(programa, EstadoPrograma.Vigente);
        typeof(ProgramaDeBeca).GetProperty(nameof(ProgramaDeBeca.Configuracion))!.SetValue(programa, configuracionPrograma);
        await using (var proveedor = Servicios(periodo))
        await using (var alcance = proveedor.CreateAsyncScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<BecasDbContext>();
            db.Programas.Add(programa);
            await db.SaveChangesAsync();
        }

        await using var servicios = Servicios(periodo);
        await using (var alcance = servicios.CreateAsyncScope())
        {
            var emision = alcance.ServiceProvider.GetRequiredService<EmisionDeAperturasAcademicas>();
            (await emision.EmitirAsync()).Should().Be(2);
            (await emision.EmitirAsync()).Should().Be(0);
        }

        await using var consulta = servicios.CreateAsyncScope();
        var dbConsulta = consulta.ServiceProvider.GetRequiredService<BecasDbContext>();
        var mensajes = await dbConsulta.Outbox.AsNoTracking().OrderBy(m => m.Tipo).ToListAsync();
        mensajes.Should().HaveCount(2);
        var reporte = mensajes.Single(m => m.Tipo == "PeriodoDeReporteAbierto");
        reporte.Id.Should().Be(EmisionDeAperturasAcademicas.EventoIdDePeriodo(programa.Id, periodo.Id));
        using (var json = JsonDocument.Parse(reporte.Contenido))
        {
            json.RootElement.GetProperty("periodo").GetString().Should().Be("2026-2");
            json.RootElement.GetProperty("fechaLimiteDeEntrega").GetString().Should().Be("2027-02-15");
        }

        var ventana = mensajes.Single(m => m.Tipo == "VentanaDeRenovacionAbierta");
        ventana.Id.Should().Be(EmisionDeAperturasAcademicas.EventoIdDeVentana(programa.Id, periodo.Id));
    }
}
