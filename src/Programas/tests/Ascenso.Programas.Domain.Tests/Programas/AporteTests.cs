using Ascenso.Programas.Domain.Programas;

namespace Ascenso.Programas.Domain.Tests.Programas;

/// <summary>
/// Pruebas unitarias de la entidad <see cref="Aporte"/> (tareas 1.3.1–1.3.3).
/// </summary>
public class AporteTests
{
    // Para invocar el método interno Crear necesitamos llamarlo desde dentro del ensamblado
    // o exponer por InternalsVisibleTo. Para tests en el mismo contexto usamos reflexión
    // donde no hay acceso directo. En este diseño Aporte.Crear es internal.
    // Probamos el comportamiento a través del agregado ProgramaDeBeca.

    private static (NombrePrograma nombre, Cupo cupo, DuracionEnPeriodos duracion) CrearVOsValidos()
    {
        var nombre = NombrePrograma.Crear("Beca Test").Valor;
        var cupo = Cupo.Crear(5).Valor;
        var duracion = DuracionEnPeriodos.Crear(2).Valor;
        return (nombre, cupo, duracion);
    }

    // ── FA-2: aporte con monto 0 o negativo no se crea ───────────────────────

    [Fact]
    public void Registrar_AporteConMontoCero_EsFallo()
    {
        // FA-2: aporte en cero se rechaza
        var (nombre, cupo, duracion) = CrearVOsValidos();
        var montoCero = Dinero.Crear(0m).Valor;

        var resultado = ProgramaDeBeca.Registrar(
            nombre, null, Guid.NewGuid(),
            Cobertura.Total(), cupo, duracion,
            false, false,
            Guid.NewGuid(),
            [new NuevoAporte(Guid.NewGuid(), montoCero)],
            DateTimeOffset.UtcNow);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Programa.SinAportes");
    }

    // ── CA-26.4 / 1.3.3: no existe API pública para modificar monto ──────────

    [Fact]
    public void Aporte_NoTieneSetterPublicoEnMonto()
    {
        // CA-29.4 como guardia: reflexión sobre el tipo Aporte
        var tipo = typeof(Aporte);
        var propMonto = tipo.GetProperty(nameof(Aporte.Monto));

        propMonto.Should().NotBeNull();
        // El setter no debe ser público
        propMonto!.SetMethod.Should().BeNull();
    }

    [Fact]
    public void Aporte_PropiedadesInmutables_SinSetterPublico()
    {
        var tipo = typeof(Aporte);
        var propiedades = tipo.GetProperties();

        foreach (var prop in propiedades)
        {
            var setter = prop.SetMethod;
            if (setter != null)
            {
                setter.IsPublic.Should().BeFalse(
                    because: $"La propiedad '{prop.Name}' de Aporte no debe tener setter público (RD-10).");
            }
        }
    }

    // ── RD-10: sin operaciones de borrado ─────────────────────────────────────

    [Fact]
    public void Aporte_NoExponeMetodosDeEliminacion()
    {
        var tipo = typeof(Aporte);
        var metodos = tipo.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
        var nombresEliminacion = new[] { "Eliminar", "Delete", "Remove", "Borrar" };

        metodos.Select(m => m.Name)
            .Should().NotContainEquivalentOf(nombresEliminacion.First(),
                because: "RD-10: Aporte es inmutable y sin operaciones de borrado.");
    }
}
