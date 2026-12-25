using Ascenso.Demo.Areas123;

namespace Ascenso.Demo.Areas123.Tests;

public sealed class LectorDeEnvTests
{
    [Fact]
    public void LectorDeEnv_ClavesDuplicadas_ConservaUltimoValor()
    {
        // Arrange
        var lineas = new[]
        {
            "POSTGRES_PORT=5432",
            "# comentario",
            "POSTGRES_PORT = 6543 ",
            "KEYCLOAK_DEMO_PROGRAMAS=8a2c5d10-3b4e-4f61-8c70-00000000c0a1"
        };

        // Act
        var valores = LectorDeEnv.Parsear(lineas);

        // Assert
        valores["POSTGRES_PORT"].Should().Be("6543");
        valores.Should().ContainKey("KEYCLOAK_DEMO_PROGRAMAS");
    }

    [Fact]
    public void LectorDeEnv_ComillasComentariosYEspacios_DevuelveValoresLimpios()
    {
        // Arrange
        var lineas = new[]
        {
            "  # comentario con = dentro",
            "A = \"valor con espacios\"  ",
            "B='otro valor' # comentario final",
            "C=sin-comillas   # comentario en linea",
            "VACIA=",
            "SIN_IGUAL"
        };

        // Act
        var valores = LectorDeEnv.Parsear(lineas);

        // Assert
        valores["A"].Should().Be("valor con espacios");
        valores["B"].Should().Be("otro valor");
        valores["C"].Should().Be("sin-comillas");
        valores["VACIA"].Should().Be("");
        valores.Should().NotContainKey("SIN_IGUAL");
        valores.Keys.Should().NotContain(k => k.StartsWith("#"));
    }

    [Fact]
    public void LectorDeEnv_ArchivoConClavesDuplicadas_ToleraYUltimaGana()
    {
        // Arrange
        var ruta = Path.Combine(Path.GetTempPath(), $"areas123-env-{Guid.NewGuid():N}.env");
        File.WriteAllLines(ruta, new[] { "POSTGRES_USER=primero", "POSTGRES_USER=segundo" });

        try
        {
            // Act
            var valores = LectorDeEnv.Leer(ruta);

            // Assert
            valores["POSTGRES_USER"].Should().Be("segundo");
        }
        finally
        {
            File.Delete(ruta);
        }
    }
}
