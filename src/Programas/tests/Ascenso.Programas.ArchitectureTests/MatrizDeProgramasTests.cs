using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;

namespace Ascenso.Programas.ArchitectureTests;

public class MatrizDeProgramasTests
{
    [Fact]
    public void MatrizDeRoles_AccionesDeProgramas_CoincidenMetodoYRuta()
    {
        var filas = File.ReadLines(Path.Combine(AppContext.BaseDirectory, "matriz-roles.md"))
            .SkipWhile(linea => !linea.StartsWith("### 3.3 Área 3"))
            .Skip(1).TakeWhile(linea => !linea.StartsWith("### "))
            .Where(linea => linea.StartsWith("| `") && linea.Contains("Controller."))
            .Select(linea => linea.Split('|').Skip(1).Take(3).Select(c => c.Trim().Trim('`')).ToArray())
            .Select(c => (Accion: c[0], Verbo: c[1], Ruta: c[2])).ToList();

        var acciones = new List<(string Accion, string Verbo, string Ruta)>();
        foreach (var tipo in typeof(Program).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(ControllerBase))))
        {
            var prefijo = tipo.GetCustomAttribute<RouteAttribute>()?.Template;
            foreach (var metodo in tipo.GetMethods())
            foreach (var atributo in metodo.GetCustomAttributes<HttpMethodAttribute>())
            {
                var ruta = atributo.Template ?? "";
                if (!ruta.StartsWith("~/") && !ruta.StartsWith('/')) ruta = $"{prefijo}/{ruta}";
                foreach (var verbo in atributo.HttpMethods)
                    acciones.Add(($"{tipo.Name}.{metodo.Name}", verbo, "/" + ruta.Trim('~', '/')));
            }
        }
        filas.Should().BeEquivalentTo(acciones);
    }
}
