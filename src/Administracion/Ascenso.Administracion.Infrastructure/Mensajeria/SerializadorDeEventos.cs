using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ascenso.Administracion.Domain.Comun;

namespace Ascenso.Administracion.Infrastructure.Mensajeria;

/// <summary>
/// Convierte eventos de dominio a JSON (para la bitácora y el outbox) y de vuelta, con un esquema estable:
/// los ids tipados como uuid y los enums como texto.
/// </summary>
public sealed class SerializadorDeEventos
{
    private readonly Dictionary<string, Type> _tipos;

    public static readonly JsonSerializerOptions Opciones = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(), new IdTipadoJsonConverterFactory() }
    };

    public SerializadorDeEventos()
    {
        _tipos = typeof(IEventoDeDominio).Assembly.GetTypes()
            .Where(t => !t.IsAbstract && typeof(IEventoDeDominio).IsAssignableFrom(t))
            .ToDictionary(NombreDe);
    }

    /// <summary>Nombre estable del tipo de evento, p. ej. "MiembroAgregadoAlComite".</summary>
    public static string NombreDe(Type tipo) => tipo.Name;

    public string Serializar(IEventoDeDominio evento) =>
        JsonSerializer.Serialize(evento, evento.GetType(), Opciones);

    public IEventoDeDominio Deserializar(string tipo, string contenido)
    {
        if (!_tipos.TryGetValue(tipo, out var clr))
            throw new InvalidOperationException($"Tipo de evento desconocido: {tipo}.");

        return (IEventoDeDominio)JsonSerializer.Deserialize(contenido, clr, Opciones)!;
    }

    /// <summary>El programa al que pertenece el evento, si tiene una propiedad UsuarioId.</summary>
    public static Guid? ProgramaDe(IEventoDeDominio evento) =>
        evento.GetType().GetProperty("UsuarioId")?.GetValue(evento) is UsuarioId programa ? programa.Valor : null;
}

/// <summary>Serializa como uuid los ids tipados (record struct con una única propiedad Guid "Valor").</summary>
internal sealed class IdTipadoJsonConverterFactory : JsonConverterFactory
{
    public override bool CanConvert(Type tipo) =>
        tipo.IsValueType && tipo.Namespace == typeof(UsuarioId).Namespace && tipo.Name.EndsWith("Id")
        && tipo.GetProperty("Valor")?.PropertyType == typeof(Guid);

    public override JsonConverter CreateConverter(Type tipo, JsonSerializerOptions opciones) =>
        (JsonConverter)Activator.CreateInstance(typeof(Convertidor<>).MakeGenericType(tipo))!;

    private sealed class Convertidor<TId> : JsonConverter<TId> where TId : struct
    {
        private static readonly PropertyInfo Valor = typeof(TId).GetProperty("Valor")!;
        private static readonly ConstructorInfo Constructor = typeof(TId).GetConstructor(new[] { typeof(Guid) })!;

        public override TId Read(ref Utf8JsonReader reader, Type tipo, JsonSerializerOptions opciones) =>
            (TId)Constructor.Invoke(new object[] { reader.GetGuid() });

        public override void Write(Utf8JsonWriter writer, TId valor, JsonSerializerOptions opciones) =>
            writer.WriteStringValue((Guid)Valor.GetValue(valor)!);
    }
}
