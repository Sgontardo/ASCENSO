using System.Text.Json;
using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Domain.Ofertas;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Programas.Infrastructure.Mensajeria;

/// <summary>
/// HU-34 (design decisión 5): llena la bandeja con las postulaciones que el Área 2 selecciona (RankingEmitido) o
/// propone desde la lista de espera (PostulanteDeListaDeEsperaPropuesto). Idempotente por postulación.
/// </summary>
public abstract class ManejadorDeSeleccionadas : IManejadorDeEventoDeIntegracion
{
    private readonly BecasDbContext _db;
    private readonly IReloj _reloj;

    protected ManejadorDeSeleccionadas(BecasDbContext db, IReloj reloj)
    {
        _db = db;
        _reloj = reloj;
    }

    public abstract string Tipo { get; }

    public abstract Task ManejarAsync(JsonElement contenido, CancellationToken ct);

    protected async Task GuardarAsync(JsonElement p, Guid cicloId, Guid programaId, OrigenDeOferta origen, CancellationToken ct)
    {
        var postulacionId = p.GetProperty("postulacionId").GetGuid();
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
        fila.PostulanteId = p.GetProperty("postulanteId").GetGuid();
        fila.NombreDelPostulante = Texto(p, "nombreDelPostulante");
        fila.Identificacion = Texto(p, "identificacion");
        fila.UniversidadId = p.GetProperty("universidadId").GetGuid();
        fila.CarreraId = p.GetProperty("carreraId").GetGuid();
        fila.PeriodoAcademicoId = p.GetProperty("periodoAcademicoId").GetGuid();
        fila.Origen = origen;
        fila.TieneDiscrepancia = p.TryGetProperty("tieneDiscrepancia", out var d) && d.ValueKind == JsonValueKind.True;
    }

    protected static Guid Id(JsonElement contenido, string propiedad) => contenido.GetProperty(propiedad).GetGuid();

    private static string Texto(JsonElement p, string propiedad)
        => p.TryGetProperty(propiedad, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : string.Empty;
}

/// <summary>RankingEmitido (Área 2): cada elemento de <c>seleccionadas</c> entra a la bandeja con origen Ranking.</summary>
public sealed class ManejadorDeRankingEmitido(BecasDbContext db, IReloj reloj) : ManejadorDeSeleccionadas(db, reloj)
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
public sealed class ManejadorDePostulanteDeListaDeEsperaPropuesto(BecasDbContext db, IReloj reloj) : ManejadorDeSeleccionadas(db, reloj)
{
    public override string Tipo => "PostulanteDeListaDeEsperaPropuesto";

    public override Task ManejarAsync(JsonElement contenido, CancellationToken ct)
        => GuardarAsync(contenido, Id(contenido, "cicloId"), Id(contenido, "programaId"), OrigenDeOferta.ListaDeEspera, ct);
}
