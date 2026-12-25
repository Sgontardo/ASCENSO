using System.Reflection;

namespace Ascenso.Demo.Areas123;

internal static class ReflexionDeEntidades
{
    public static void FijarId(object entidad, Guid id) => Fijar(entidad, "Id", id);

    public static void Fijar(object entidad, string propiedad, object? valor)
    {
        var tipo = entidad.GetType();
        var info = tipo.GetProperty(propiedad, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (info?.SetMethod is not null)
        {
            info.SetValue(entidad, valor);
            return;
        }

        var campo = tipo.GetField($"<{propiedad}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)
                    ?? tipo.GetField(propiedad, BindingFlags.Instance | BindingFlags.NonPublic);
        if (campo is null)
            throw new InvalidOperationException($"No se pudo fijar {propiedad} en {tipo.Name}.");
        campo.SetValue(entidad, valor);
    }
}
