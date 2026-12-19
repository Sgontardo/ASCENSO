using System.Globalization;
using System.Text.Json;
using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Compromisos;
using Ascenso.Programas.Infrastructure.Mensajeria;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Programas.Infrastructure.Adapters;

/// <summary>HU-37 paso 2: documento del compromiso con las obligaciones, los datos del becario y los de su beca.</summary>
public sealed class GeneradorDeDocumentoDelCompromisoPdf : IGeneradorDeDocumentoDelCompromiso
{
    private static readonly CultureInfo Venezuela = CultureInfo.GetCultureInfo("es-VE");

    public byte[] Generar(DatosDelDocumentoDelCompromiso d)
    {
        ArgumentNullException.ThrowIfNull(d);
        var lineas = new List<string>
        {
            "Fundación ASCENSO - Compromiso del becario",
            "",
            $"Becario/a (identificación): {d.Identificacion}",
            $"Programa: {d.Programa}",
            $"Monto por periodo: {d.MontoPorPeriodo.ToString("#,##0.00", Venezuela)}",
            $"Duración: {d.DuracionEnPeriodos} periodos académicos",
            $"Fecha límite de entrega: {d.FechaLimiteDeEntrega.ToString("dd/MM/yyyy HH:mm", Venezuela)} (hora de Caracas)",
            "",
            "Obligaciones:"
        };
        lineas.AddRange(d.TextoDeObligaciones.Replace("\r\n", "\n").Split('\n'));
        lineas.Add("");
        lineas.Add("Firma del becario/a: ______________________________    Fecha: ____/____/________");
        return EscritorPdf.Generar(lineas);
    }
}

/// <summary>
/// HU-37 (design decisión 3): estado de la beca según los eventos del Área 5. Sin registro, la beca se considera
/// Otorgada (recién creada a partir de OfertaAceptada).
/// </summary>
public sealed class ConsultaEstadoBeca : IConsultaEstadoBeca
{
    private readonly BecasDbContext _db;

    public ConsultaEstadoBeca(BecasDbContext db) => _db = db;

    public async Task<bool> EstaOtorgadaAsync(Guid becaId, CancellationToken ct = default)
    {
        var estado = await _db.EstadosDeBeca.AsNoTracking().Where(e => e.BecaId == becaId).Select(e => e.Estado).FirstOrDefaultAsync(ct);
        return estado is null or "Otorgada";
    }
}

/// <summary>Réplica del estado de la beca con los eventos del Área 5 (contenido con <c>becaId</c>).</summary>
public sealed class ManejadorDeEstadoDeBeca : IManejadorDeEventoDeIntegracion
{
    private readonly BecasDbContext _db;
    private readonly IReloj _reloj;
    private readonly string _estado;

    private ManejadorDeEstadoDeBeca(BecasDbContext db, IReloj reloj, string tipo, string estado)
    {
        _db = db;
        _reloj = reloj;
        Tipo = tipo;
        _estado = estado;
    }

    public string Tipo { get; }

    /// <summary>Eventos de la beca que publica el Área 5 y el estado al que la llevan.</summary>
    public static readonly IReadOnlyDictionary<string, string> Estados = new Dictionary<string, string>
    {
        ["BecaOtorgada"] = "Otorgada",
        ["BecaActivada"] = "Activa",
        ["BecaSuspendida"] = "Suspendida",
        ["BecaReactivada"] = "Activa",
        ["BecaRevocada"] = "Revocada",
        ["BecaConcluida"] = "Concluida"
    };

    public static IEnumerable<IManejadorDeEventoDeIntegracion> Todos(BecasDbContext db, IReloj reloj)
        => Estados.Select(e => new ManejadorDeEstadoDeBeca(db, reloj, e.Key, e.Value));

    public async Task ManejarAsync(JsonElement contenido, CancellationToken ct)
    {
        var becaId = contenido.GetProperty("becaId").GetGuid();
        var fila = await _db.EstadosDeBeca.FirstOrDefaultAsync(e => e.BecaId == becaId, ct);
        if (fila is null)
        {
            fila = new EstadoDeBeca { BecaId = becaId };
            await _db.EstadosDeBeca.AddAsync(fila, ct);
        }

        if (fila.Estado is "Revocada" or "Concluida") return;
        fila.Estado = _estado;
        fila.ActualizadoEn = _reloj.Ahora;
    }
}
