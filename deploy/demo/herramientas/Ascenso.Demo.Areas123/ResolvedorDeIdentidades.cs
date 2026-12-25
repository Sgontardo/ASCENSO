using Microsoft.Extensions.Configuration;
using Npgsql;

namespace Ascenso.Demo.Areas123;

internal static class ResolvedorDeIdentidades
{
    public static async Task<(IdentidadesAreas123 Identidades, PeriodoDemo Periodo)> ResolverDemoLocalAsync(
        IConfiguration configuracion, Guid programaId, CancellationToken ct)
    {
        var puerto = int.TryParse(configuracion["POSTGRES_PORT"], out var valor) ? valor : 5432;
        var usuario = configuracion["POSTGRES_USER"];
        var contrasena = configuracion["POSTGRES_PASSWORD"];
        if (string.IsNullOrWhiteSpace(usuario) || string.IsNullOrWhiteSpace(contrasena))
            throw new InvalidOperationException("Faltan POSTGRES_USER o POSTGRES_PASSWORD en el entorno local.");

        var cadena = new NpgsqlConnectionStringBuilder
        {
            Host = "127.0.0.1",
            Port = puerto,
            Username = usuario,
            Password = contrasena,
            Database = "ascenso_identidad"
        }.ConnectionString;

        await using var conexion = new NpgsqlConnection(cadena);
        await conexion.OpenAsync(ct);

        async Task<Guid> Usuario(string correo, bool exigirPrograma = false)
        {
            var sql = exigirPrograma
                ? "SELECT id FROM administracion.usuario WHERE correo = @correo AND CAST(@programa AS uuid) = ANY(programas)"
                : "SELECT id FROM administracion.usuario WHERE correo = @correo";
            await using var comando = new NpgsqlCommand(sql, conexion);
            comando.Parameters.AddWithValue("correo", correo);
            if (exigirPrograma) comando.Parameters.AddWithValue("programa", programaId);
            var resultado = await comando.ExecuteScalarAsync(ct);
            if (resultado is not Guid id)
                throw new InvalidOperationException(
                    $"No se encontró el usuario {correo} en ascenso_identidad; ejecute primero la semilla del área 7.");
            return id;
        }

        async Task<Guid> Cuenta(string correo)
        {
            await using var comando = new NpgsqlCommand(
                "SELECT id FROM administracion.cuenta WHERE correo = @correo", conexion);
            comando.Parameters.AddWithValue("correo", correo);
            var resultado = await comando.ExecuteScalarAsync(ct);
            if (resultado is not Guid id)
                throw new InvalidOperationException(
                    $"No se encontró la cuenta {correo} en ascenso_identidad; ejecute primero la semilla del área 7.");
            return id;
        }

        var direccion = await Usuario("direccion.demo@ascenso.test");
        var coordinador = await Usuario("coordinador.demo@ascenso.test", exigirPrograma: true);
        var finanzas = await Usuario("finanzas.demo@ascenso.test");
        var evaluador1 = await Usuario("evaluador1.demo@ascenso.test");
        var evaluador2 = await Usuario("evaluador2.demo@ascenso.test");
        var postulante = await Cuenta("postulante.demo@ascenso.test");
        var becario = await Cuenta("becario.demo@ascenso.test");

        await using var periodoComando = new NpgsqlCommand(
            "SELECT id, codigo FROM administracion.periodo_academico WHERE lower(estado) = 'actual'", conexion);
        await using var lector = await periodoComando.ExecuteReaderAsync(ct);
        if (!await lector.ReadAsync(ct))
            throw new InvalidOperationException("El Área 7 debe tener un periodo Actual en ascenso_identidad.");
        var periodo = new PeriodoDemo(lector.GetGuid(0), lector.GetString(1));
        if (await lector.ReadAsync(ct))
            throw new InvalidOperationException("Hay varios periodos actuales en ascenso_identidad; deje uno solo.");

        return (new IdentidadesAreas123(direccion, coordinador, finanzas, evaluador1, evaluador2, postulante, becario), periodo);
    }
}
