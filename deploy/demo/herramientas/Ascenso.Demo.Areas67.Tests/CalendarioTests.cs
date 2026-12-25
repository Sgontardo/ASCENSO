using Ascenso.Demo.Areas67.Tests.Apoyo;
using Npgsql;

namespace Ascenso.Demo.Areas67.Tests;

public sealed class CalendarioTests
{
    [Fact]
    public async Task Calendario_SinPeriodoActual_CreaActualYFuturoIdempotente()
    {
        // Arrange
        await using var entorno = await EntornoDePrueba.CrearAsync();
        await HerramientaAreas67.MigrarAsync(entorno.Cadenas);
        var contexto = ContextoAreas67.CrearAislado();

        // Act
        await HerramientaAreas67.SembrarCalendarioAsync(entorno.Cadenas, contexto);
        var primera = await LeerPeriodosAsync(entorno.Cadenas.Identidad);
        await HerramientaAreas67.SembrarCalendarioAsync(entorno.Cadenas, contexto);
        var segunda = await LeerPeriodosAsync(entorno.Cadenas.Identidad);

        // Assert
        segunda.Should().BeEquivalentTo(primera);
        segunda.Count(p => p.Estado == "Actual").Should().Be(1);
        segunda.Count(p => p.Estado == "Futuro").Should().Be(1);
        segunda.Should().ContainSingle(p => p.Id == Identificadores.Id(1) && p.Estado == "Actual" &&
                                            p.Codigo == contexto.Manifiesto.Calendario.Actual.Codigo);
        segunda.Should().ContainSingle(p => p.Id == Identificadores.Id(2) && p.Estado == "Futuro" &&
                                            p.Codigo == contexto.Manifiesto.Calendario.Futuro.Codigo);
    }

    [Fact]
    public async Task Calendario_ConPeriodoActualPreexistente_ReutilizaSinDuplicarNiAlterarUsuarios()
    {
        // Arrange
        await using var entorno = await EntornoDePrueba.CrearAsync();
        await HerramientaAreas67.MigrarAsync(entorno.Cadenas);
        var contexto = ContextoAreas67.CrearAislado();
        var calendarId = Guid.Parse("00000000-0000-0000-0000-0000000ca1e0");
        var periodoExistenteId = Guid.NewGuid();
        var usuarioExistenteId = Guid.NewGuid();
        await using (var conexion = new NpgsqlConnection(entorno.Cadenas.Identidad))
        {
            await conexion.OpenAsync();
            await using (var comando = new NpgsqlCommand(
                "INSERT INTO administracion.calendario_academico (id) VALUES (@id)", conexion))
            {
                comando.Parameters.AddWithValue("id", calendarId);
                await comando.ExecuteNonQueryAsync();
            }
            await using (var comando = new NpgsqlCommand(
                """
                INSERT INTO administracion.periodo_academico (id, codigo, fecha_inicio, fecha_fin, estado, calendario_id)
                VALUES (@id, '2025-2', DATE '2025-01-01', DATE '2025-06-30', 'Actual', @calendario)
                """, conexion))
            {
                comando.Parameters.AddWithValue("id", periodoExistenteId);
                comando.Parameters.AddWithValue("calendario", calendarId);
                await comando.ExecuteNonQueryAsync();
            }
            await using (var comando = new NpgsqlCommand(
                """
                INSERT INTO administracion.usuario (id, correo, nombre, clase, tipo, alcance, institucion, estado, creado_en, programas)
                VALUES (@id, 'existente@ascenso.test', 'Usuario Existente', 'Interno', 'Coordinador', 'Todos', NULL, 'Activo', now(), ARRAY[]::uuid[])
                """, conexion))
            {
                comando.Parameters.AddWithValue("id", usuarioExistenteId);
                await comando.ExecuteNonQueryAsync();
            }
        }

        // Act
        await HerramientaAreas67.SembrarCalendarioAsync(entorno.Cadenas, contexto);
        await HerramientaAreas67.SembrarCalendarioAsync(entorno.Cadenas, contexto);
        var periodos = await LeerPeriodosAsync(entorno.Cadenas.Identidad);
        int usuarios;
        string nombreUsuario;
        await using (var conexion = new NpgsqlConnection(entorno.Cadenas.Identidad))
        {
            await conexion.OpenAsync();
            usuarios = Convert.ToInt32(await new NpgsqlCommand("SELECT count(*) FROM administracion.usuario", conexion)
                .ExecuteScalarAsync());
            nombreUsuario = (string)(await new NpgsqlCommand(
                "SELECT nombre FROM administracion.usuario WHERE id = @id", conexion)
            {
                Parameters = { new NpgsqlParameter("id", usuarioExistenteId) }
            }.ExecuteScalarAsync())!;
        }

        // Assert
        periodos.Count(p => p.Estado == "Actual").Should().Be(1);
        var actual = periodos.Single(p => p.Estado == "Actual");
        actual.Id.Should().Be(periodoExistenteId);
        actual.Codigo.Should().Be("2025-2");
        actual.Inicio.Should().Be(new DateOnly(2025, 1, 1));
        actual.Fin.Should().Be(new DateOnly(2025, 6, 30));
        periodos.Count(p => p.Estado == "Futuro").Should().Be(1);
        usuarios.Should().Be(1);
        nombreUsuario.Should().Be("Usuario Existente");
    }

    private static async Task<List<PeriodoFila>> LeerPeriodosAsync(string cadena)
    {
        var filas = new List<PeriodoFila>();
        await using var conexion = new NpgsqlConnection(cadena);
        await conexion.OpenAsync();
        await using var comando = new NpgsqlCommand(
            "SELECT id, codigo, fecha_inicio, fecha_fin, estado FROM administracion.periodo_academico ORDER BY codigo", conexion);
        await using var lector = await comando.ExecuteReaderAsync();
        while (await lector.ReadAsync())
        {
            filas.Add(new PeriodoFila(
                lector.GetGuid(0),
                lector.GetString(1),
                lector.GetFieldValue<DateOnly>(2),
                lector.GetFieldValue<DateOnly>(3),
                lector.GetString(4)));
        }
        return filas;
    }

    private sealed record PeriodoFila(Guid Id, string Codigo, DateOnly Inicio, DateOnly Fin, string Estado);
}
