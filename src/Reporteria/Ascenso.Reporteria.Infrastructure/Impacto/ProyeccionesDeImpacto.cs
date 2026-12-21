using System.Globalization;
using System.Text.Json;
using Ascenso.Reporteria.Domain.Comun;
using Ascenso.Reporteria.Infrastructure.Mensajeria;
using Ascenso.Reporteria.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Reporteria.Infrastructure.Impacto;

/// <summary>Universidad y carrera de cada oferta (OfertaEmitida); la beca las toma por su oferta.</summary>
public sealed class OfertaProyectada
{
    public Guid OfertaId { get; set; }
    public Guid UniversidadId { get; set; }
    public Guid CarreraId { get; set; }
}

/// <summary>Nombres de universidades y carreras (UniversidadAliadaRegistrada, CarreraDelConvenioAgregada).</summary>
public sealed class NombreProyectado
{
    public const string Universidad = nameof(Universidad);
    public const string Carrera = nameof(Carrera);

    public string Tipo { get; set; } = string.Empty;
    public Guid Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
}

/// <summary>Promedio académico de una beca en un periodo (evento del Área 5; ver README).</summary>
public sealed class PromedioProyectado
{
    public Guid BecaId { get; set; }

    /// <summary>Código del periodo (AAAA-N) o vacío si el evento no lo trae.</summary>
    public string Periodo { get; set; } = string.Empty;

    /// <summary>Promedio normalizado a la escala común 0–20 (contrato §2.6).</summary>
    public decimal Promedio { get; set; }

    /// <summary>Valor original recibido, para trazabilidad.</summary>
    public decimal PromedioOriginal { get; set; }

    /// <summary>Escala máxima del valor original.</summary>
    public decimal EscalaMaxima { get; set; } = 20m;
    public DateTimeOffset RegistradoEn { get; set; }
}

/// <summary>Enlace de descarga enviado al donante: solo se guarda el hash del token.</summary>
public sealed class EnlaceDeReporte
{
    public string HashDelToken { get; set; } = string.Empty;
    public Guid ReporteId { get; set; }
    public DateTimeOffset VenceEn { get; set; }
}

/// <summary>Un reporte programado pendiente de generar al cerrar un periodo (FA-5). Uno por programación y periodo.</summary>
public sealed class EjecucionProgramada
{
    public const string Pendiente = nameof(Pendiente);
    public const string Hecha = nameof(Hecha);
    public const string Fallida = nameof(Fallida);

    public Guid ProgramacionId { get; set; }
    public string Periodo { get; set; } = string.Empty;
    public string Estado { get; set; } = Pendiente;
    public int Intentos { get; set; }
    public string? Error { get; set; }
    public DateTimeOffset CreadaEn { get; set; }
    public DateTimeOffset? TerminadaEn { get; set; }
}

/// <summary>
/// Proyecciones del reporte de impacto (HU-68): universidad y carrera de las ofertas, nombres del catálogo de
/// Programas, renovaciones y promedios de las becas, y el cierre de periodo del Área 7 que dispara los envíos
/// programados.
/// </summary>
internal sealed class ProyeccionesDeImpacto : IManejadorDeEventoRecibido
{
    /// <summary>
    /// El Área 5 publica promedios con escala explícita; también se aceptan los nombres heredados de la plantilla
    /// (contrato §2.5 y §2.6).
    /// </summary>
    private static readonly HashSet<string> EventosDePromedio = new(StringComparer.Ordinal)
    {
        "RendimientoAcademicoRegistrado", "ReporteAcademicoRecibido", "ReporteAcademicoValidado",
        "ReporteAcademicoTardio", "ReporteAcademicoCertificadoPorUniversidad"
    };

    private const decimal EscalaComun = 20m;

    private readonly ReporteriaDbContext _db;

    public ProyeccionesDeImpacto(ReporteriaDbContext db) => _db = db;

    public bool Atiende(string tipo) => tipo is "OfertaEmitida" or "UniversidadAliadaRegistrada" or "CarreraDelConvenioAgregada"
        or "BecaRenovada" or "PeriodoActualCambiado" || EventosDePromedio.Contains(tipo);

    public async Task<Result> ManejarAsync(EventoRecibidoParaProcesar evento, CancellationToken ct)
    {
        var c = evento.Contenido;
        var cuando = (evento.OcurridoEn ?? evento.RecibidoEn).ToUniversalTime();
        var resultado = evento.Tipo switch
        {
            "OfertaEmitida" => await Oferta(c, ct),
            "UniversidadAliadaRegistrada" => await Universidad(c, ct),
            "CarreraDelConvenioAgregada" => await Nombre(NombreProyectado.Carrera, Id(c, "carreraId"), Texto(c, "nombre"), ct),
            "BecaRenovada" => await Renovacion(c, cuando, ct),
            "PeriodoActualCambiado" => await CierreDePeriodo(c, cuando, ct),
            _ => await Promedio(evento.Tipo, c, cuando, ct)
        };
        if (resultado.EsFallo) return resultado;
        await _db.SaveChangesAsync(ct);
        return Result.Exito();
    }

    private async Task<Result> Oferta(JsonElement c, CancellationToken ct)
    {
        if (Id(c, "ofertaId") is not { } id || Id(c, "universidadId") is not { } universidad || Id(c, "carreraId") is not { } carrera)
            return Incompleto("OfertaEmitida");
        var fila = await _db.Set<OfertaProyectada>().FindAsync(new object[] { id }, ct);
        if (fila is null) _db.Add(fila = new OfertaProyectada { OfertaId = id });
        (fila.UniversidadId, fila.CarreraId) = (universidad, carrera);
        return Result.Exito();
    }

    private async Task<Result> Universidad(JsonElement c, CancellationToken ct)
    {
        var resultado = await Nombre(NombreProyectado.Universidad, Id(c, "universidadId"), Texto(c, "nombre"), ct);
        if (resultado.EsFallo) return resultado;
        if (c.TryGetProperty("carreras", out var carreras) && carreras.ValueKind == JsonValueKind.Array)
            foreach (var carrera in carreras.EnumerateArray())
                await Nombre(NombreProyectado.Carrera, Id(carrera, "carreraId"), Texto(carrera, "nombre"), ct);
        return Result.Exito();
    }

    private async Task<Result> Nombre(string tipo, Guid? id, string? nombre, CancellationToken ct)
    {
        if (id is not { } clave || nombre is null) return Incompleto(tipo);
        var fila = await _db.Set<NombreProyectado>().FindAsync(new object[] { tipo, clave }, ct);
        if (fila is null) _db.Add(fila = new NombreProyectado { Tipo = tipo, Id = clave });
        fila.Nombre = nombre[..Math.Min(nombre.Length, 200)];
        return Result.Exito();
    }

    private async Task<Result> Renovacion(JsonElement c, DateTimeOffset cuando, CancellationToken ct)
    {
        if (Id(c, "becaId") is not { } becaId) return Incompleto("BecaRenovada");
        if (await _db.Becas.FindAsync(new object[] { becaId }, ct) is not { } beca)
            return new Error("Beca.TodaviaNoProyectada", "La beca aún no llegó con OfertaAceptada; se reintenta.");
        if (beca.RenovadaEn is null || beca.RenovadaEn < cuando) beca.RenovadaEn = cuando;
        return Result.Exito();
    }

    private async Task<Result> Promedio(string tipo, JsonElement c, DateTimeOffset cuando, CancellationToken ct)
    {
        if (Id(c, "becaId") is not { } becaId) return Incompleto("promedio académico");
        // §2.3.2: certificado universitario con pendientes sin nota definitiva: no modifica la proyección.
        if (tipo == "ReporteAcademicoCertificadoPorUniversidad" && !TieneValor(c, "promedio"))
            return Result.Exito();
        if (Numero(c, "promedio") is not { } promedio) return Incompleto("promedio académico");

        decimal? escalaDeclarada = null;
        if (TieneValor(c, "escalaMaxima"))
        {
            if (Numero(c, "escalaMaxima") is not { } declarada) return Incompleto("promedio académico");
            escalaDeclarada = declarada;
        }

        // §2.6.3: regla fija 20 solo para el certificado universitario y para el reetiquetado universitario actual
        // (ReporteAcademicoRecibido con origen Universidad sin escala ni reporteId). En cualquier otro caso se rechaza.
        var origenUniversidad = string.Equals(Texto(c, "origen"), "Universidad", StringComparison.OrdinalIgnoreCase);
        var reglaFijaUniversitaria = tipo == "ReporteAcademicoCertificadoPorUniversidad"
            || (tipo == "ReporteAcademicoRecibido" && origenUniversidad && escalaDeclarada is null && !TieneValor(c, "reporteId"));
        decimal? escalaMaxima = escalaDeclarada ?? (reglaFijaUniversitaria ? EscalaComun : (decimal?)null);
        if (escalaMaxima is not { } escala || escala <= 0m || promedio < 0m || promedio > escala)
            return Incompleto("promedio académico");

        var normalizado = Math.Round(promedio * EscalaComun / escala, 4, MidpointRounding.AwayFromZero);
        var periodo = Texto(c, "periodo") ?? Texto(c, "codigoDePeriodo") ?? string.Empty;
        var fila = await _db.Set<PromedioProyectado>().FindAsync(new object[] { becaId, periodo }, ct);
        if (fila is not null && cuando < fila.RegistradoEn) return Result.Exito();
        if (fila is null) _db.Add(fila = new PromedioProyectado { BecaId = becaId, Periodo = periodo });
        (fila.Promedio, fila.PromedioOriginal, fila.EscalaMaxima, fila.RegistradoEn) = (normalizado, promedio, escala, cuando);
        return Result.Exito();
    }

    /// <summary>FA-5: el periodo anterior cerró; cada programación activa queda pendiente de generar su reporte.</summary>
    private async Task<Result> CierreDePeriodo(JsonElement c, DateTimeOffset cuando, CancellationToken ct)
    {
        if (Texto(c, "anterior") is not { } anterior) return Result.Exito(); // primer periodo actual: no cerró ninguno
        var activas = await _db.ProgramacionesDeImpacto.Where(p => p.Activa).Select(p => p.Id).ToListAsync(ct);
        var existentes = await _db.Set<EjecucionProgramada>().Where(e => e.Periodo == anterior).Select(e => e.ProgramacionId).ToListAsync(ct);
        foreach (var programacion in activas.Except(existentes))
            _db.Add(new EjecucionProgramada { ProgramacionId = programacion, Periodo = anterior, CreadaEn = cuando });
        return Result.Exito();
    }

    private static Result Incompleto(string que) =>
        new Error("Validacion.EventoIncompleto", $"Al evento de {que} le faltan datos para el reporte de impacto.");

    private static Guid? Id(JsonElement c, string nombre)
    {
        if (c.ValueKind != JsonValueKind.Object || !c.TryGetProperty(nombre, out var v)) return null;
        if (v.ValueKind == JsonValueKind.Object && (v.TryGetProperty("valor", out var x) || v.TryGetProperty("value", out x))) v = x;
        return v.ValueKind == JsonValueKind.String && Guid.TryParse(v.GetString(), out var id) && id != Guid.Empty ? id : null;
    }

    private static string? Texto(JsonElement c, string nombre) =>
        c.ValueKind == JsonValueKind.Object && c.TryGetProperty(nombre, out var v) && v.ValueKind == JsonValueKind.String
        && !string.IsNullOrWhiteSpace(v.GetString()) ? v.GetString()!.Trim() : null;

    private static bool TieneValor(JsonElement c, string nombre) =>
        c.ValueKind == JsonValueKind.Object && c.TryGetProperty(nombre, out var v)
        && v.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined)
        && !(v.ValueKind == JsonValueKind.String && string.IsNullOrWhiteSpace(v.GetString()));

    private static decimal? Numero(JsonElement c, string nombre)
    {
        if (c.ValueKind != JsonValueKind.Object || !c.TryGetProperty(nombre, out var v)) return null;
        return v.ValueKind switch
        {
            JsonValueKind.Number when v.TryGetDecimal(out var n) => n,
            JsonValueKind.String when decimal.TryParse(v.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var n) => n,
            _ => null
        };
    }
}
