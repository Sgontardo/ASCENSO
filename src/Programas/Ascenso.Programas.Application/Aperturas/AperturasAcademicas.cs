using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Universidades;

namespace Ascenso.Programas.Application.Aperturas;

/// <summary>Periodo actual informado por el Calendario Académico del Área 7.</summary>
public sealed record PeriodoActualParaAperturas(Guid Id, string Codigo, DateOnly FechaInicio, DateOnly FechaFin);

/// <summary>Puerto hacia Calendario para emitir las aperturas académicas (§2.2).</summary>
public interface ICalendarioParaAperturas
{
    Task<PeriodoActualParaAperturas?> ObtenerPeriodoActualAsync(CancellationToken ct = default);
}

/// <summary>Mensaje de outbox de una apertura académica con eventoId determinista.</summary>
public sealed record MensajeDeApertura(
    Guid EventoId,
    string Tipo,
    DateTimeOffset OcurridoEn,
    string Correlacion,
    string ContenidoJson);

/// <summary>Persistencia de las aperturas en el outbox del servicio.</summary>
public interface IRepositorioDeAperturasAcademicas
{
    Task<IReadOnlyList<ProgramaDeBeca>> ObtenerProgramasVigentesAsync(CancellationToken ct = default);
    Task<bool> ExisteEventoAsync(Guid eventoId, CancellationToken ct = default);
    Task AgregarEventoAsync(MensajeDeApertura mensaje, CancellationToken ct = default);
}

/// <summary>
/// Emisión idempotente de <c>PeriodoDeReporteAbierto</c> y <c>VentanaDeRenovacionAbierta</c> desde los programas
/// Vigentes configurados (§2.2): eventoId determinista SHA-256, una sola fila en outbox por evento y ninguna
/// emisión parcial si Calendario falla o devuelve fechas incompletas.
/// </summary>
public sealed class EmisionDeAperturasAcademicas
{
    public const string TipoPeriodoDeReporteAbierto = "PeriodoDeReporteAbierto";
    public const string TipoVentanaDeRenovacionAbierta = "VentanaDeRenovacionAbierta";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly ICalendarioParaAperturas _calendario;
    private readonly IRepositorioDeAperturasAcademicas _repositorio;
    private readonly IReloj _reloj;
    private readonly Action<string>? _advertir;

    public EmisionDeAperturasAcademicas(
        ICalendarioParaAperturas calendario,
        IRepositorioDeAperturasAcademicas repositorio,
        IReloj reloj,
        Action<string>? advertir = null)
    {
        _calendario = calendario;
        _repositorio = repositorio;
        _reloj = reloj;
        _advertir = advertir;
    }

    public static Guid EventoIdDePeriodo(Guid programaId, Guid periodoId) =>
        Determinista($"PeriodoDeReporteAbierto:{programaId:D}:{periodoId:D}");

    public static Guid EventoIdDeVentana(Guid programaId, Guid periodoId, int version = 1) =>
        Determinista($"VentanaDeRenovacionAbierta:{programaId:D}:{periodoId:D}:v{version}");

    private static Guid Determinista(string texto)
        => new(SHA256.HashData(Encoding.UTF8.GetBytes(texto)).AsSpan(0, 16));

    public Task<int> EjecutarAsync(CancellationToken ct = default) => EmitirAsync(ct);

    public async Task<int> EmitirAsync(CancellationToken ct = default)
    {
        PeriodoActualParaAperturas? periodo;
        try
        {
            periodo = await _calendario.ObtenerPeriodoActualAsync(ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            _advertir?.Invoke($"No se pudo consultar el periodo actual en Calendario: {ex.Message}");
            return 0;
        }

        if (periodo is null || periodo.Id == Guid.Empty || string.IsNullOrWhiteSpace(periodo.Codigo)
            || periodo.FechaFin == default)
        {
            _advertir?.Invoke("Calendario no devolvió un periodo actual completo; no se emiten aperturas parciales.");
            return 0;
        }

        var ahora = _reloj.Ahora;
        var programas = await _repositorio.ObtenerProgramasVigentesAsync(ct) ?? [];
        var emitidos = 0;
        foreach (var programa in programas)
        {
            if (programa.Estado != EstadoPrograma.Vigente || programa.Configuracion is null) continue;

            var diasDeReporte = programa.Configuracion.Plazos?.DiasParaReporteAcademico;
            if (diasDeReporte is > 0)
            {
                var eventoId = EventoIdDePeriodo(programa.Id, periodo.Id);
                if (!await _repositorio.ExisteEventoAsync(eventoId, ct))
                {
                    var fechaLimite = periodo.FechaFin.AddDays(diasDeReporte.Value).ToString("yyyy-MM-dd");
                    var contenido = JsonSerializer.Serialize(new
                    {
                        periodoAcademicoId = periodo.Id,
                        periodo = periodo.Codigo,
                        fechaLimiteDeEntrega = fechaLimite,
                        programaId = programa.Id
                    }, Json);
                    await _repositorio.AgregarEventoAsync(new MensajeDeApertura(
                        eventoId, TipoPeriodoDeReporteAbierto, ahora, $"apertura-{periodo.Codigo}", contenido), ct);
                    emitidos++;
                }
            }

            var ventanaEnDias = programa.Configuracion.Renovacion?.VentanaDeSolicitudEnDias;
            if (ventanaEnDias is > 0)
            {
                var hasta = new DateTimeOffset(periodo.FechaFin.Year, periodo.FechaFin.Month, periodo.FechaFin.Day,
                    23, 59, 59, FechaDeCaracas.Desfase);
                var desde = hasta.AddDays(-ventanaEnDias.Value);
                if (desde < hasta)
                {
                    const int version = 1;
                    var eventoId = EventoIdDeVentana(programa.Id, periodo.Id, version);
                    if (!await _repositorio.ExisteEventoAsync(eventoId, ct))
                    {
                        var contenido = JsonSerializer.Serialize(new
                        {
                            programaId = programa.Id,
                            periodoAcademicoId = periodo.Id,
                            periodo = periodo.Codigo,
                            desde,
                            hasta,
                            version
                        }, Json);
                        await _repositorio.AgregarEventoAsync(new MensajeDeApertura(
                            eventoId, TipoVentanaDeRenovacionAbierta, ahora, $"ventana-{periodo.Codigo}", contenido), ct);
                        emitidos++;
                    }
                }
            }
        }

        return emitidos;
    }
}
