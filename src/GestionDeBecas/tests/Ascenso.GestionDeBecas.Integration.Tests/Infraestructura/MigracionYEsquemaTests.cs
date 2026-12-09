using Ascenso.GestionDeBecas.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Ascenso.GestionDeBecas.Integration.Tests.Infraestructura;

[Collection(ColeccionPostgres.Nombre)]
public class MigracionYEsquemaTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Migracion_inicial_crea_las_cuatro_tablas_y_el_indice_unico_de_oferta()
    {
        await using var baseDatos = await postgres.CrearBaseMigradaAsync();
        await using var conn = new NpgsqlConnection(baseDatos.CadenaDeConexion);
        await conn.OpenAsync();

        var tablas = new List<string>();
        await using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                SELECT table_name
                FROM information_schema.tables
                WHERE table_schema = 'public'
                  AND table_name IN ('becas', 'bitacora', 'outbox_mensajes', 'eventos_procesados');
                """;
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                tablas.Add(reader.GetString(0));
        }

        tablas.Should().BeEquivalentTo(["becas", "bitacora", "outbox_mensajes", "eventos_procesados"]);

        await using var cmdIndice = conn.CreateCommand();
        cmdIndice.CommandText = """
            SELECT COUNT(*)
            FROM pg_indexes
            WHERE schemaname = 'public'
              AND tablename = 'becas'
              AND indexdef ILIKE '%UNIQUE%'
              AND indexdef ILIKE '%oferta_id%';
            """;
        var conteoIndice = (long)(await cmdIndice.ExecuteScalarAsync())!;
        conteoIndice.Should().Be(1);
    }

    [Fact]
    public async Task Disparador_de_bitacora_impide_UPDATE_y_DELETE_pero_permite_INSERT()
    {
        await using var baseDatos = await postgres.CrearBaseMigradaAsync();
        var entradaId = Guid.NewGuid();

        await using (var scope = baseDatos.CrearScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
            db.Bitacora.Add(new BitacoraFila
            {
                Id = entradaId,
                EventoId = Guid.NewGuid(),
                AgregadoId = Guid.NewGuid(),
                TipoDeEvento = "BecaOtorgada",
                ActorId = Guid.NewGuid(),
                ActorRol = "Integracion",
                Justificacion = "Oferta aceptada",
                OcurridoEn = DateTimeOffset.UtcNow,
                RegistradoEn = DateTimeOffset.UtcNow,
                Datos = """{"becaId":"00000000-0000-0000-0000-000000000001"}"""
            });
            await db.SaveChangesAsync();
        }

        await using var conn = new NpgsqlConnection(baseDatos.CadenaDeConexion);
        await conn.OpenAsync();

        var intentarUpdate = async () =>
        {
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "UPDATE bitacora SET justificacion = 'Alterada' WHERE id = @id;";
            cmd.Parameters.AddWithValue("id", entradaId);
            await cmd.ExecuteNonQueryAsync();
        };

        var intentarDelete = async () =>
        {
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM bitacora WHERE id = @id;";
            cmd.Parameters.AddWithValue("id", entradaId);
            await cmd.ExecuteNonQueryAsync();
        };

        await intentarUpdate.Should().ThrowAsync<PostgresException>()
            .WithMessage("*inmutable*");
        await intentarDelete.Should().ThrowAsync<PostgresException>()
            .WithMessage("*inmutable*");
    }

    [Fact]
    public async Task Concurrencia_optimista_con_xmin_detecta_modificaciones_simultaneas_en_becas()
    {
        await using var baseDatos = await postgres.CrearBaseMigradaAsync();
        var becaId = Guid.NewGuid();

        await using (var scope = baseDatos.CrearScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
            db.Becas.Add(new BecaFila
            {
                Id = becaId,
                OfertaId = Guid.NewGuid(),
                BecarioId = Guid.NewGuid(),
                PersonaId = Guid.NewGuid(),
                ProgramaId = Guid.NewGuid(),
                UniversidadId = Guid.NewGuid(),
                PeriodoActual = "2026-1",
                PeriodoAcademicoId = Guid.NewGuid(),
                MontoAprobadoDelPeriodo = 1500m,
                Moneda = "USD",
                DuracionEnPeriodos = 8,
                CompromisoExigido = true,
                CompromisoAprobado = false,
                Estado = "Otorgada",
                PeriodosCubiertos = 0,
                VersionDeEstado = 1,
            });
            await db.SaveChangesAsync();
        }

        await using var scope1 = baseDatos.CrearScope();
        await using var scope2 = baseDatos.CrearScope();
        var db1 = scope1.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
        var db2 = scope2.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();

        var fila1 = await db1.Becas.SingleAsync(x => x.Id == becaId);
        var fila2 = await db2.Becas.SingleAsync(x => x.Id == becaId);

        fila1.Estado = "Activa";
        fila1.VersionDeEstado = 2;
        await db1.SaveChangesAsync();

        fila2.Estado = "Revocada";
        fila2.VersionDeEstado = 2;
        var guardarDesactualizada = () => db2.SaveChangesAsync();

        await guardarDesactualizada.Should().ThrowAsync<DbUpdateConcurrencyException>();
    }
}
