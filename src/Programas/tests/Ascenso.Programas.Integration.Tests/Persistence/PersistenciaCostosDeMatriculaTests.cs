using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Universidades;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Infrastructure.Persistence.Entities;
using Ascenso.Programas.Infrastructure.Persistence.Repositories;
using Ascenso.Programas.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Ascenso.Programas.Integration.Tests.Persistence;

/// <summary>HU-31 tarea 4.1: costos y correcciones persistidos, índice único por carrera y periodo, y usos de costos.</summary>
[Collection(ColeccionPostgreSql.Nombre)]
public class PersistenciaCostosDeMatriculaTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Ahora = new(2026, 6, 15, 16, 0, 0, TimeSpan.Zero);
    private readonly BaseDeDatosFixture _bd;

    public PersistenciaCostosDeMatriculaTests(BaseDeDatosFixture bd) => _bd = bd;

    public Task InitializeAsync() => _bd.LimpiarAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private BecasDbContext Contexto() => new(_bd.Opciones);

    private async Task<(Guid U, Guid Derecho)> GuardarUniversidadAsync()
    {
        var u = PersistenciaUniversidadesTests.Universidad();
        await using var ctx = Contexto();
        await new UniversidadAliadaRepository(ctx).AgregarAsync(u);
        await ctx.SaveChangesAsync();
        return (u.Id, u.CarrerasActivas.Single(c => c.Nombre.Valor == "Derecho").Id);
    }

    [Fact]
    public async Task CostosYCorrecciones_SeGuardanYRecuperan()
    {
        var (id, derecho) = await GuardarUniversidadAsync();
        var periodo = Guid.NewGuid();
        await using (var ctx = Contexto())
        {
            var u = (await new UniversidadAliadaRepository(ctx).ObtenerPorIdAsync(id))!;
            u.RegistrarCostos(periodo, [new CostoNuevo(derecho, Dinero.Crear(1_350m).Valor)], Guid.NewGuid(), Ahora).EsExito.Should().BeTrue();
            await ctx.SaveChangesAsync();
        }
        await using (var ctx = Contexto())
        {
            var u = (await new UniversidadAliadaRepository(ctx).ObtenerPorIdAsync(id))!;
            u.CorregirCosto(derecho, periodo, Dinero.Crear(1_400m).Valor, Justificacion.Crear("Error de transcripción").Valor, false, Guid.NewGuid(), Ahora)
                .EsExito.Should().BeTrue();
            await ctx.SaveChangesAsync();
        }

        await using var lectura = Contexto();
        var costo = (await new UniversidadAliadaRepository(lectura).ObtenerPorIdAsync(id))!.ObtenerCosto(derecho, periodo)!;
        costo.Monto.Valor.Should().Be(1_400m);
        var correccion = costo.Correcciones.Should().ContainSingle().Subject;
        (correccion.MontoAnterior.Valor, correccion.Justificacion.Valor).Should().Be((1_350m, "Error de transcripción"));
    }

    [Fact]
    public async Task IndiceUnico_CostoPorCarreraYPeriodo()
    {
        var (id, derecho) = await GuardarUniversidadAsync();
        await using var ctx = Contexto();
        var periodo = await ctx.Universidades.Where(u => u.Id == id).SelectMany(u => u.Costos)
            .Where(c => c.CarreraId == derecho).Select(c => c.PeriodoAcademicoId).SingleAsync();

        var insertar = () => ctx.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO programas.costos_de_matricula (id, universidad_id, carrera_id, periodo_academico_id, monto, registrado_en) VALUES ({Guid.NewGuid()}, {id}, {derecho}, {periodo}, {1m}, {DateTimeOffset.UtcNow})");

        (await insertar.Should().ThrowAsync<PostgresException>()).Which.SqlState.Should().Be("23505");
    }

    [Fact]
    public async Task UsoDeCostos_RespondeSoloPorEsaCarreraYPeriodo()
    {
        var (id, derecho) = await GuardarUniversidadAsync();
        var periodo = Guid.NewGuid();
        await using (var ctx = Contexto())
        {
            ctx.UsosDeCostos.Add(new UsoDeCosto
            {
                Id = Guid.NewGuid(), UniversidadId = id, CarreraId = derecho, PeriodoAcademicoId = periodo,
                Origen = "Desembolso", OrigenId = Guid.NewGuid(), RegistradoEn = Ahora
            });
            await ctx.SaveChangesAsync();
        }

        await using var lectura = Contexto();
        var usos = new UsoDeCostosDeMatriculaReader(lectura);
        (await usos.SeUsoAsync(id, derecho, periodo)).Should().BeTrue();
        (await usos.SeUsoAsync(id, derecho, Guid.NewGuid())).Should().BeFalse();
        (await usos.SeUsoAsync(id, Guid.NewGuid(), periodo)).Should().BeFalse();
    }
}
