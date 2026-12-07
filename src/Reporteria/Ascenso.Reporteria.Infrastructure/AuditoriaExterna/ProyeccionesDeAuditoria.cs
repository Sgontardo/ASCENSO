using System.Globalization;
using System.Text.Json;
using Ascenso.Reporteria.Application.Exportaciones;
using Ascenso.Reporteria.Domain.Comun;
using Ascenso.Reporteria.Infrastructure.Mensajeria;
using Ascenso.Reporteria.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Reporteria.Infrastructure.AuditoriaExterna;

/// <summary>
/// Proyecta los eventos de Programas (ofertas, aportes, presupuesto, convenios), Desembolsos (pagos y devoluciones) y
/// Evaluación (ranking y casos límite) en las tablas de lectura de la HU-72. Idempotente: cada evento se aplica como
/// "dejar el estado así", salvo las devoluciones, que suman (la bandeja ya descarta los eventos repetidos).
/// </summary>
internal sealed class ProyeccionesDeAuditoria : IManejadorDeEventoRecibido
{
    private static readonly HashSet<string> Tipos = new(StringComparer.Ordinal)
    {
        "OfertaAceptada", "DesembolsoPagado", "DesembolsoDevuelto", "AporteRegistrado", "AporteAjustado",
        "PresupuestoDelProgramaActualizado", "UniversidadAliadaRegistrada", "ConvenioRenovado", "RankingEmitido",
        "CasoLimiteResuelto"
    };

    private readonly ReporteriaDbContext _db;

    public ProyeccionesDeAuditoria(ReporteriaDbContext db) => _db = db;

    public bool Atiende(string tipo) => Tipos.Contains(tipo);

    public async Task<Result> ManejarAsync(EventoRecibidoParaProcesar evento, CancellationToken ct)
    {
        var c = evento.Contenido;
        var cuando = (Fecha(c, "ocurridoEn") ?? evento.OcurridoEn ?? evento.RecibidoEn).ToUniversalTime();
        var aplicado = evento.Tipo switch
        {
            "OfertaAceptada" => await OfertaAceptada(c, cuando, ct),
            "DesembolsoPagado" => await DesembolsoPagado(c, cuando, ct),
            "DesembolsoDevuelto" => await DesembolsoDevuelto(c, cuando, ct),
            "AporteRegistrado" => await AporteRegistrado(c, cuando, ct),
            "AporteAjustado" => await AporteAjustado(c, cuando, ct),
            "PresupuestoDelProgramaActualizado" => await Presupuesto(c, cuando, ct),
            "UniversidadAliadaRegistrada" or "ConvenioRenovado" => await Convenio(c, cuando, ct),
            "RankingEmitido" => await Documento(TiposDeDocumento.ActaDelComite, Id(c, "cicloId"), Id(c, "programaId"), null, cuando,
                "Acta del ranking emitido del ciclo", ct),
            "CasoLimiteResuelto" => await Documento(TiposDeDocumento.CasoLimite, Id(c, "casoLimiteId"), Id(c, "programaId"), null, cuando,
                $"Caso límite resuelto ({Texto(c, "tipo") ?? "sin tipo"})", ct),
            _ => true
        };
        if (!aplicado)
            return new Error("Validacion.EventoIncompleto", $"Al evento {evento.Tipo} le faltan datos para la auditoría.");

        await _db.SaveChangesAsync(ct);
        return Result.Exito();
    }

    private async Task<bool> OfertaAceptada(JsonElement c, DateTimeOffset cuando, CancellationToken ct)
    {
        if (Id(c, "becaId") is not { } beca || Id(c, "programaId") is not { } programa) return false;
        var fila = await _db.Becas.FindAsync(new object[] { beca }, ct);
        if (fila is null) _db.Becas.Add(fila = new BecaProyectada { BecaId = beca, Estado = "Otorgada" });
        fila.ProgramaId = programa;
        fila.OfertaId = Id(c, "ofertaId") ?? Guid.Empty;
        fila.BecarioId = Id(c, "becarioId") ?? Guid.Empty;
        fila.OtorgadaEn = cuando;
        return await Documento(TiposDeDocumento.CartaDeOtorgamiento, beca, programa, beca, cuando, "Carta de otorgamiento de la beca", ct);
    }

    private async Task<bool> DesembolsoPagado(JsonElement c, DateTimeOffset cuando, CancellationToken ct)
    {
        if (Id(c, "desembolsoId") is not { } id || Id(c, "becaId") is not { } beca || Monto(c, "monto") is not { } monto) return false;
        var fila = await Desembolso(id, beca, ct);
        fila.Monto = monto;
        fila.Moneda = Texto(c, "moneda") ?? string.Empty;
        fila.Referencia = Texto(c, "referencia") ?? string.Empty;
        fila.DestinatarioTipo = Texto(c, "destinatarioTipo") ?? string.Empty;
        fila.DestinatarioId = Id(c, "destinatarioId") ?? Guid.Empty;
        // Defensa adicional: aunque Desembolsos ya la enmascara, solo se guardan los últimos 4 dígitos (CA-72.4).
        fila.CuentaEnmascarada = DatosProtegidos.Cuenta(Texto(c, "cuentaDestinoEnmascarada"));
        fila.PagadoEn = cuando;
        return await Documento(TiposDeDocumento.Comprobante, id, null, beca, cuando, $"Comprobante del pago {fila.Referencia}".Trim(), ct);
    }

    private async Task<bool> DesembolsoDevuelto(JsonElement c, DateTimeOffset cuando, CancellationToken ct)
    {
        if (Id(c, "desembolsoId") is not { } id || Id(c, "becaId") is not { } beca || Monto(c, "montoDevuelto") is not { } devuelto)
            return false;
        var fila = await Desembolso(id, beca, ct);
        fila.MontoDevuelto += devuelto;
        fila.DevueltoEn = cuando;
        return true;
    }

    private async Task<DesembolsoProyectado> Desembolso(Guid id, Guid beca, CancellationToken ct)
    {
        var fila = await _db.Desembolsos.FindAsync(new object[] { id }, ct);
        if (fila is null) _db.Desembolsos.Add(fila = new DesembolsoProyectado { DesembolsoId = id, BecaId = beca });
        return fila;
    }

    private async Task<bool> AporteRegistrado(JsonElement c, DateTimeOffset cuando, CancellationToken ct)
    {
        if (Id(c, "aporteId") is not { } id || Id(c, "programaId") is not { } programa || Monto(c, "monto") is not { } monto) return false;
        var fila = await _db.Aportes.FindAsync(new object[] { id }, ct);
        if (fila is null) _db.Aportes.Add(fila = new AporteProyectado { AporteId = id });
        (fila.ProgramaId, fila.DonanteId, fila.Monto, fila.RegistradoEn, fila.PeriodoAcademicoId) =
            (programa, Id(c, "donanteId"), monto, cuando, Id(c, "periodoAcademicoId"));
        return true;
    }

    private async Task<bool> AporteAjustado(JsonElement c, DateTimeOffset cuando, CancellationToken ct)
    {
        if (Id(c, "ajusteId") is not { } id || Id(c, "programaId") is not { } programa || Monto(c, "monto") is not { } monto) return false;
        var original = Id(c, "aporteOriginalId");
        var donante = original is { } o ? (await _db.Aportes.FindAsync(new object[] { o }, ct))?.DonanteId : null;
        var fila = await _db.Aportes.FindAsync(new object[] { id }, ct);
        if (fila is null) _db.Aportes.Add(fila = new AporteProyectado { AporteId = id });
        var periodo = original is { } p ? (await _db.Aportes.FindAsync(new object[] { p }, ct))?.PeriodoAcademicoId : null;
        (fila.ProgramaId, fila.DonanteId, fila.Monto, fila.RegistradoEn, fila.AjusteDe, fila.Justificacion, fila.PeriodoAcademicoId) =
            (programa, donante, monto, cuando, original, Texto(c, "justificacion"), periodo);
        return true;
    }

    private async Task<bool> Presupuesto(JsonElement c, DateTimeOffset cuando, CancellationToken ct)
    {
        if (Id(c, "programaId") is not { } programa) return false;
        var fila = await _db.Presupuestos.FindAsync(new object[] { programa }, ct);
        if (fila is null) _db.Presupuestos.Add(fila = new PresupuestoProyectado { ProgramaId = programa });
        else if (fila.ActualizadoEn > cuando) return true; // llegó tarde: ya hay uno más reciente
        fila.Total = Monto(c, "presupuestoTotal") ?? 0;
        fila.Comprometido = Monto(c, "comprometido") ?? 0;
        fila.Desembolsado = Monto(c, "desembolsado") ?? 0;
        fila.Disponible = Monto(c, "disponible") ?? 0;
        fila.ActualizadoEn = cuando;
        return true;
    }

    private async Task<bool> Convenio(JsonElement c, DateTimeOffset cuando, CancellationToken ct)
    {
        if (Id(c, "convenioId") is not { } convenio) return false;
        var nombre = Texto(c, "nombre");
        var ok = await Documento(TiposDeDocumento.Convenio, convenio, null, null, cuando,
            nombre is null ? "Convenio con universidad aliada" : $"Convenio con {nombre}", ct);
        var fila = (await _db.Documentos.FindAsync(new object[] { TiposDeDocumento.Convenio, convenio }, ct))!;
        fila.VigenteDesde = Dia(c, "inicio");
        fila.VigenteHasta = Dia(c, "fin");
        return ok;
    }

    private async Task<bool> Documento(string tipo, Guid? referencia, Guid? programa, Guid? beca, DateTimeOffset fecha, string descripcion,
        CancellationToken ct)
    {
        if (referencia is not { } id) return false;
        var fila = await _db.Documentos.FindAsync(new object[] { tipo, id }, ct);
        if (fila is null) _db.Documentos.Add(fila = new DocumentoProyectado { Tipo = tipo, ReferenciaId = id });
        (fila.ProgramaId, fila.BecaId, fila.Fecha, fila.Descripcion) = (programa, beca, fecha, descripcion[..Math.Min(descripcion.Length, 300)]);
        return true;
    }

    // Lectura tolerante: ids como uuid o como {"valor": uuid}; montos como número o texto.

    private static Guid? Id(JsonElement c, string nombre)
    {
        if (!c.TryGetProperty(nombre, out var v)) return null;
        if (v.ValueKind == JsonValueKind.Object && (v.TryGetProperty("valor", out var x) || v.TryGetProperty("value", out x))) v = x;
        return v.ValueKind == JsonValueKind.String && Guid.TryParse(v.GetString(), out var id) && id != Guid.Empty ? id : null;
    }

    private static decimal? Monto(JsonElement c, string nombre) =>
        !c.TryGetProperty(nombre, out var v) ? null
        : v.ValueKind == JsonValueKind.Number ? v.GetDecimal()
        : v.ValueKind == JsonValueKind.String && decimal.TryParse(v.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var m) ? m
        : null;

    private static string? Texto(JsonElement c, string nombre) =>
        c.TryGetProperty(nombre, out var v) && v.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(v.GetString())
            ? v.GetString()!.Trim() : null;

    private static DateTimeOffset? Fecha(JsonElement c, string nombre) =>
        Texto(c, nombre) is { } t && DateTimeOffset.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var f) ? f : null;

    private static DateOnly? Dia(JsonElement c, string nombre) =>
        Texto(c, nombre) is { } t && DateOnly.TryParse(t[..Math.Min(t.Length, 10)], CultureInfo.InvariantCulture, out var d) ? d : null;
}
