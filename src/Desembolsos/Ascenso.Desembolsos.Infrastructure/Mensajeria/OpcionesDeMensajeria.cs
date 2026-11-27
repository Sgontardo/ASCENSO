using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Infrastructure.Mensajeria;

/// <summary>Opciones JSON únicas para bitácora y outbox: camelCase, enums como texto e ids como GUID plano.</summary>
public static class OpcionesDeMensajeria
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(), new IdTipadoJsonConverterFactory() }
    };
}

internal sealed class IdTipadoJsonConverterFactory : JsonConverterFactory
{
    public override bool CanConvert(Type tipo) =>
        tipo.IsValueType
        && tipo.Namespace == typeof(BecarioId).Namespace
        && tipo.Name.EndsWith("Id", StringComparison.Ordinal)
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
