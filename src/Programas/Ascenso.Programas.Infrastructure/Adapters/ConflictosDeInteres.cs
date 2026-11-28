using System.Text.Json;
using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Compromisos;
using Ascenso.Programas.Infrastructure.Mensajeria;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Programas.Infrastructure.Adapters;

/// <summary>HU-38 (RN-02): conflictos de interés declarados, según la réplica alimentada por el Área 7.</summary>
public sealed class ConflictosDeInteresReader : IConflictosDeInteres
{
    private readonly BecasDbContext _db;

    public ConflictosDeInteresReader(BecasDbContext db) => _db = db;

    public Task<bool> TieneConflictoAsync(Guid usuarioId, Guid personaId, CancellationToken ct = default)
        => _db.ConflictosDeInteres.AnyAsync(c => c.DeclaranteId == usuarioId && c.PersonaId == personaId, ct);

    public async Task<IReadOnlyList<Guid>> PersonasConConflictoAsync(Guid usuarioId, CancellationToken ct = default)
        => await _db.ConflictosDeInteres.AsNoTracking().Where(c => c.DeclaranteId == usuarioId).Select(c => c.PersonaId).ToListAsync(ct);
}

/// <summary>
/// ConflictoDeInteresDeclarado (Área 7, HU-79): declarante (<c>declaranteId</c> o <c>usuarioId</c>) y persona
/// (<c>personaId</c> o <c>postulanteId</c>). Idempotente: la pareja se guarda una sola vez.
/// </summary>
public sealed class ManejadorDeConflictoDeInteresDeclarado : IManejadorDeEventoDeIntegracion
{
    private readonly BecasDbContext _db;
    private readonly IReloj _reloj;

    public ManejadorDeConflictoDeInteresDeclarado(BecasDbContext db, IReloj reloj)
    {
        _db = db;
        _reloj = reloj;
    }

    public string Tipo => "ConflictoDeInteresDeclarado";

    public async Task ManejarAsync(JsonElement contenido, CancellationToken ct)
    {
        var declarante = Id(contenido, "declaranteId", "usuarioId");
        var persona = Id(contenido, "personaId", "postulanteId");
        if (await _db.ConflictosDeInteres.AnyAsync(c => c.DeclaranteId == declarante && c.PersonaId == persona, ct)) return;

        await _db.ConflictosDeInteres.AddAsync(new ConflictoDeInteres
        {
            Id = Guid.NewGuid(), DeclaranteId = declarante, PersonaId = persona, RecibidoEn = _reloj.Ahora
        }, ct);
    }

    private static Guid Id(JsonElement contenido, string principal, string alterno)
        => (contenido.TryGetProperty(principal, out var v) ? v : contenido.GetProperty(alterno)).GetGuid();
}
