using System.Text.Json;
using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Domain.Ofertas;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Programas.Infrastructure.Mensajeria;

/// <summary>La bandeja y el reenvío a Evaluación y Postulaciones se confirman junto al evento recibido.</summary>
public sealed class ManejadorDeOfertaDeGestion(BecasDbContext db) : IManejadorDeEventoDeIntegracion
{
    public string Tipo => "OfertaEmitida";

    public Task ManejarAsync(JsonElement contenido, CancellationToken ct) =>
        throw new InvalidOperationException("El reenvío de una oferta requiere el sobre original.");

    public async Task ManejarSobreAsync(SobreDeEvento sobre, CancellationToken ct)
    {
        var datos = sobre.Contenido;
        var postulacion = datos.GetProperty("postulacionId").GetGuid();
        var fila = await db.PostulacionesSeleccionadas.SingleOrDefaultAsync(s => s.PostulacionId == postulacion, ct);
        if (fila is null || fila.ProgramaId != datos.GetProperty("programaId").GetGuid()
            || fila.PostulanteId != datos.GetProperty("postulanteId").GetGuid()
            || fila.CicloId != datos.GetProperty("cicloId").GetGuid()
            || datos.GetProperty("ofertaId").GetGuid() != sobre.EventoId)
            throw new InvalidOperationException("La oferta de Gestión no corresponde a la selección de la bandeja.");

        fila.AtendidaEn ??= sobre.OcurridoEn;
        db.Outbox.Add(new MensajeDeOutbox
        {
            Id = sobre.EventoId, Tipo = Tipo, OcurridoEn = sobre.OcurridoEn,
            Correlacion = sobre.Correlacion ?? fila.CicloId.ToString(), Contenido = datos.GetRawText()
        });
    }
}

/// <summary>
/// HU-34 (design decisión 5): llena la bandeja con las postulaciones que el Área 2 selecciona (RankingEmitido) o
/// propone desde la lista de espera (PostulanteDeListaDeEsperaPropuesto). Idempotente por postulación.
/// </summary>
public abstract class ManejadorDeSeleccionadas : IManejadorDeEventoDeIntegracion
{
    private readonly BecasDbContext _db;
    private readonly IReloj _reloj;
    private readonly ConsultaDeSeleccionHttp _consulta;

    protected ManejadorDeSeleccionadas(BecasDbContext db, IReloj reloj, ConsultaDeSeleccionHttp consulta)
    {
        _db = db;
        _reloj = reloj;
        _consulta = consulta;
    }

    public abstract string Tipo { get; }

    public abstract Task ManejarAsync(JsonElement contenido, CancellationToken ct);

    protected async Task GuardarAsync(JsonElement p, Guid cicloId, Guid programaId, OrigenDeOferta origen, CancellationToken ct)
    {
        var postulacionId = p.ValueKind == JsonValueKind.String ? p.GetGuid() : Id(p, "postulacionId");
        var fila = await _db.PostulacionesSeleccionadas.FirstOrDefaultAsync(f => f.PostulacionId == postulacionId, ct)
                   ?? _db.PostulacionesSeleccionadas.Local.FirstOrDefault(f => f.PostulacionId == postulacionId);
        if (fila is null)
        {
            fila = new PostulacionSeleccionadaFila { PostulacionId = postulacionId, RecibidaEn = _reloj.Ahora };
            await _db.PostulacionesSeleccionadas.AddAsync(fila, ct);
        }
        else if (fila.AtendidaEn is not null)
        {
            return;                                                                                  // ya se atendió: no vuelve a la bandeja
        }

        fila.CicloId = cicloId;
        fila.ProgramaId = programaId;
        var datos = DatosDelEvento(p) ?? await _consulta.ObtenerAsync(postulacionId, cicloId, programaId, ct);
        if (IdOpcional(p, "postulanteId") is Guid postulanteId && postulanteId != datos.PostulanteId)
            throw new InvalidOperationException("El postulante del evento no coincide con la postulación.");

        fila.PostulanteId = datos.PostulanteId;
        fila.Identificacion = datos.Identificacion;
        var nombre = Texto(p, "nombreDelPostulante");
        fila.NombreDelPostulante = string.IsNullOrWhiteSpace(nombre) ? datos.Identificacion : nombre;
        fila.UniversidadId = datos.UniversidadId;
        fila.CarreraId = datos.CarreraId;
        fila.PeriodoAcademicoId = datos.PeriodoAcademicoId;
        fila.Origen = origen;
        fila.TieneDiscrepancia = p.ValueKind == JsonValueKind.Object
            && p.TryGetProperty("tieneDiscrepancia", out var d) && d.ValueKind == JsonValueKind.True;
    }

    protected static Guid Id(JsonElement contenido, string propiedad) => contenido.GetProperty(propiedad).GetGuid();

    private static string Texto(JsonElement p, string propiedad)
        => p.ValueKind == JsonValueKind.Object && p.TryGetProperty(propiedad, out var v)
            && v.ValueKind == JsonValueKind.String ? v.GetString()! : string.Empty;

    private static Guid? IdOpcional(JsonElement p, string propiedad)
        => p.ValueKind == JsonValueKind.Object && p.TryGetProperty(propiedad, out var v)
            && v.ValueKind == JsonValueKind.String && v.TryGetGuid(out var id) && id != Guid.Empty ? id : null;

    private static DatosDeSeleccion? DatosDelEvento(JsonElement p)
    {
        var identificacion = Texto(p, "identificacion");
        if (IdOpcional(p, "postulanteId") is Guid postulanteId
            && IdOpcional(p, "universidadId") is Guid universidadId
            && IdOpcional(p, "carreraId") is Guid carreraId
            && IdOpcional(p, "periodoAcademicoId") is Guid periodoAcademicoId
            && !string.IsNullOrWhiteSpace(identificacion))
            return new(postulanteId, universidadId, carreraId, periodoAcademicoId, identificacion);

        return null;
    }
}

/// <summary>RankingEmitido (Área 2): cada elemento de <c>seleccionadas</c> entra a la bandeja con origen Ranking.</summary>
public sealed class ManejadorDeRankingEmitido(BecasDbContext db, IReloj reloj, ConsultaDeSeleccionHttp consulta)
    : ManejadorDeSeleccionadas(db, reloj, consulta)
{
    public override string Tipo => "RankingEmitido";

    public override async Task ManejarAsync(JsonElement contenido, CancellationToken ct)
    {
        if (!contenido.TryGetProperty("seleccionadas", out var seleccionadas) || seleccionadas.ValueKind != JsonValueKind.Array) return;
        foreach (var p in seleccionadas.EnumerateArray())
            await GuardarAsync(p, Id(contenido, "cicloId"), Id(contenido, "programaId"), OrigenDeOferta.Ranking, ct);
    }
}

/// <summary>PostulanteDeListaDeEsperaPropuesto (Área 2, HU-24): la postulación propuesta entra con origen ListaDeEspera.</summary>
public sealed class ManejadorDePostulanteDeListaDeEsperaPropuesto(BecasDbContext db, IReloj reloj, ConsultaDeSeleccionHttp consulta)
    : ManejadorDeSeleccionadas(db, reloj, consulta)
{
    public override string Tipo => "PostulanteDeListaDeEsperaPropuesto";

    public override Task ManejarAsync(JsonElement contenido, CancellationToken ct)
        => GuardarAsync(contenido, Id(contenido, "cicloId"), Id(contenido, "programaId"), OrigenDeOferta.ListaDeEspera, ct);
}
