using Ascenso.Desembolsos.Domain.Revisiones;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using Ascenso.Desembolsos.Application.Revisiones;
using Ascenso.Desembolsos.Infrastructure.Eventos;
using Microsoft.Extensions.Configuration;
using Ascenso.Desembolsos.Infrastructure.Revisiones;

namespace Ascenso.Desembolsos.Integration.Tests.Infraestructura;

public sealed class ModeloDeRevisionDeSuspensionTests
{
    [Fact]
    public void ProgramacionDeRevisiones_PorDefectoYConfigurada_UsaCaracasALasOchoYPermiteCambio()
    {
        var defecto = ConfiguracionDeRevisiones.Leer(new ConfigurationBuilder().Build());
        Assert.Equal("0 8 * * *", defecto.Cron);
        Assert.Equal("America/Caracas", defecto.Zona.Id);
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            { ["AVISOS_HORA"] = "09:30", ["ENLACE_BECA_PLANTILLA"] = "{FRONTEND_URL}/becas/{becaId}",
                ["FRONTEND_URL"] = "https://portal.example/" }).Build();
        var ajustes = ConfiguracionDeRevisiones.Leer(config);
        Assert.Equal("30 9 * * *", ajustes.Cron);
        Assert.Equal("https://portal.example/becas/{becaId}", ajustes.EnlacePlantilla);
    }

    [Theory]
    [InlineData("FechaDeRevisionModificada", typeof(AplicarFechaDeRevisionModificada))]
    [InlineData("BecaReactivada", typeof(ResolverRevisionesPorEstadoDeBeca))]
    [InlineData("BecaRevocada", typeof(Ascenso.Desembolsos.Application.Calendario.AplicarRevocacionDeBeca))]
    [InlineData("BecaConcluida", typeof(Ascenso.Desembolsos.Application.Calendario.AplicarConclusionDeBeca))]
    public void TraductorDeEventos_DesdeSeguimiento_TraduceEventosDeRevision(string tipo, Type comando)
    {
        var sobre = new SobreDeEvento(Guid.NewGuid(), tipo, "Ascenso.GestionDeBecas", DateTimeOffset.UtcNow, null,
            JsonSerializer.SerializeToElement(new { becaId = Guid.NewGuid(), suspensionId = Guid.NewGuid(),
                programaId = Guid.NewGuid(), becarioId = Guid.NewGuid(), instante = DateTimeOffset.UtcNow,
                causa = "Otra", versionFinancieraAnterior = 3, versionDeEstado = 4, nuevaFecha = new DateOnly(2027, 1, 15) }));
        var adaptador = new BecaEventosAdapter(new ConfigurationBuilder().Build());
        Assert.IsType(comando, adaptador.TraducirRevisionOCierre(sobre).Valor);
        Assert.True(adaptador.TraducirRevisionOCierre(sobre with { Origen = "Otro" }).EsFallo);
    }

    [Fact]
    public void ModeloDeRevision_AlPersistir_RegistraHistorialDiarioYConcurrenciaOptimista()
    {
        using var db = new DesembolsosDbContext(new DbContextOptionsBuilder<DesembolsosDbContext>()
            .UseNpgsql().Options);
        var revision = db.Model.FindEntityType(typeof(RevisionDeSuspension));
        Assert.NotNull(revision);
        Assert.Equal("revisiones_de_suspension", revision.GetTableName());
        Assert.True(revision.FindProperty("xmin")?.IsConcurrencyToken);
        Assert.NotNull(revision.FindProperty(nameof(RevisionDeSuspension.UltimoAvisoHistoricoEn)));
    }
}
