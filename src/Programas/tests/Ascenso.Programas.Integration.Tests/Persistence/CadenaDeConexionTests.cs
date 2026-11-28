using Ascenso.Programas.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace Ascenso.Programas.Integration.Tests.Persistence;

/// <summary>
/// Cambio técnico (tarea 2.1, design decisión 2): la cadena de conexión sale de ConnectionStrings:Programas
/// o de las variables POSTGRES_* de la base común, nunca de un valor escrito en el código.
/// </summary>
public class CadenaDeConexionTests
{
    private static IConfiguration Config(params (string Clave, string Valor)[] valores)
        => new ConfigurationBuilder()
            .AddInMemoryCollection(valores.ToDictionary(v => v.Clave, v => (string?)v.Valor))
            .Build();

    [Fact]
    public void CadenaExplicita_TienePrioridad()
    {
        var cadena = CadenaDeConexion.Desde(Config(
            ("ConnectionStrings:Programas", "Host=explicito;Database=pruebas"),
            ("POSTGRES_HOST", "otro")));

        cadena.Should().Be("Host=explicito;Database=pruebas");
    }

    [Fact]
    public void DesdeVariablesPostgres_ArmaLaCadena()
    {
        var cadena = new NpgsqlConnectionStringBuilder(CadenaDeConexion.Desde(Config(
            ("POSTGRES_HOST", "postgres"),
            ("POSTGRES_PORT", "5433"),
            ("POSTGRES_DB", "ascenso_programas"),
            ("POSTGRES_USER", "usuario"),
            ("POSTGRES_PASSWORD", "clave"))));

        cadena.Host.Should().Be("postgres");
        cadena.Port.Should().Be(5433);
        cadena.Database.Should().Be("ascenso_programas");
        cadena.Username.Should().Be("usuario");
        cadena.Password.Should().Be("clave");
    }

    [Fact]
    public void SinPuerto_UsaElPuertoPorDefecto()
    {
        new NpgsqlConnectionStringBuilder(CadenaDeConexion.Desde(Config(("POSTGRES_HOST", "postgres"))))
            .Port.Should().Be(5432);
    }

    [Fact]
    public void SinConfiguracion_FallaConUnMensajeQueNombraLasVariables()
    {
        var crear = () => CadenaDeConexion.Desde(Config());

        crear.Should().Throw<InvalidOperationException>().WithMessage("*POSTGRES_HOST*ConnectionStrings:Programas*");
    }
}
