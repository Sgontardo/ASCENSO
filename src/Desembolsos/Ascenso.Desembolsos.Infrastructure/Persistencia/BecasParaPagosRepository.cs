using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Desembolsos.Infrastructure.Persistencia;

/// <summary>Réplica local de las becas del Área 5. No emite eventos: no es un agregado de este servicio.</summary>
public sealed class BecasParaPagosRepository : IBecasParaPagosRepository
{
    private readonly DesembolsosDbContext _db;

    public BecasParaPagosRepository(DesembolsosDbContext db) => _db = db;

    public async Task<BecaParaPagos?> ObtenerAsync(BecaId becaId, CancellationToken ct)
    {
        var f = _db.BecasParaPagos.Local.FirstOrDefault(x => x.BecaId == becaId.Valor)
            ?? await _db.BecasParaPagos.SingleOrDefaultAsync(x => x.BecaId == becaId.Valor, ct);
        return f is null ? null : new BecaParaPagos(
            new BecaId(f.BecaId),
            new BecarioId(f.BecarioId),
            f.ProgramaId,
            f.UniversidadId is { } u ? new UniversidadId(u) : null,
            Enum.Parse<EstadoDeLaBeca>(f.Estado),
            Dinero.Crear(f.MontoAprobadoDelPeriodo, f.Moneda).Valor,
            PeriodoAcademico.Crear(f.Periodo).Valor,
            f.CompromisoExigido,
            f.CompromisoAprobado,
            f.VersionDeEstado,
            f.ActualizadaEn, f.VersionFinanciera, f.Suspension is null ? null :
                System.Text.Json.JsonSerializer.Deserialize<SuspensionParaPagos>(f.Suspension));
    }

    public Task AgregarAsync(BecaParaPagos beca, CancellationToken ct)
    {
        _db.BecasParaPagos.Add(Copiar(new BecaParaPagosFila(), beca));
        return Task.CompletedTask;
    }

    public async Task ActualizarAsync(BecaParaPagos beca, CancellationToken ct)
    {
        var fila = _db.BecasParaPagos.Local.FirstOrDefault(x => x.BecaId == beca.BecaId.Valor)
            ?? await _db.BecasParaPagos.SingleOrDefaultAsync(x => x.BecaId == beca.BecaId.Valor, ct)
            ?? throw new InvalidOperationException("La beca no existe en la réplica: use AgregarAsync.");
        Copiar(fila, beca);
    }

    private static BecaParaPagosFila Copiar(BecaParaPagosFila f, BecaParaPagos b)
    {
        f.BecaId = b.BecaId.Valor;
        f.BecarioId = b.BecarioId.Valor;
        f.ProgramaId = b.ProgramaId;
        f.UniversidadId = b.UniversidadId?.Valor;
        f.Estado = b.Estado.ToString();
        f.MontoAprobadoDelPeriodo = b.MontoAprobadoDelPeriodo.Monto;
        f.Moneda = b.MontoAprobadoDelPeriodo.Moneda;
        f.Periodo = b.Periodo.Codigo;
        f.PeriodoAnio = b.Periodo.Anio;
        f.PeriodoNumero = b.Periodo.Numero;
        f.CompromisoExigido = b.CompromisoExigido;
        f.CompromisoAprobado = b.CompromisoAprobado;
        f.VersionDeEstado = b.VersionDeEstado;
        f.ActualizadaEn = b.ActualizadaEn.ToUniversalTime();
        f.VersionFinanciera = b.VersionFinanciera;
        f.Suspension = b.Suspension is null ? null : System.Text.Json.JsonSerializer.Serialize(b.Suspension);
        return f;
    }
}
