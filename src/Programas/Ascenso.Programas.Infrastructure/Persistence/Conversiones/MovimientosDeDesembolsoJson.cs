using System.Text.Json;
using Ascenso.Programas.Domain.Programas.Reservas;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Ascenso.Programas.Infrastructure.Persistence.Conversiones;

internal static class MovimientosDeDesembolsoJson
{
    private static readonly JsonSerializerOptions Opciones = new(JsonSerializerDefaults.Web);

    public static readonly ValueConverter<List<MovimientoDeDesembolso>, string> Convertidor = new(
        movimientos => JsonSerializer.Serialize(movimientos, Opciones),
        json => JsonSerializer.Deserialize<List<MovimientoDeDesembolso>>(json, Opciones)!);

    public static readonly ValueComparer<List<MovimientoDeDesembolso>> Comparador = new(
        (a, b) => a == b || a != null && b != null && a.SequenceEqual(b),
        movimientos => movimientos.Aggregate(0, (hash, movimiento) => HashCode.Combine(hash, movimiento)),
        movimientos => movimientos.ToList());
}
