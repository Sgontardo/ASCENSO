using Ascenso.Administracion.Application.Autorizacion;
using Ascenso.Administracion.Domain.Autorizacion;
using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Conflictos;
using Ascenso.Administracion.Domain.Usuarios;
using Ascenso.Administracion.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Administracion.Infrastructure.Autorizacion;

/// <summary>
/// Contexto leído de la base en cada operación: usuario, permisos de su tipo vigente, alcance, conflictos declarados
/// (HU-79) y postulantes que tiene asignados como responsable alterno.
/// <para>Transición (<c>Autorizacion:PermitirPersonalSinAlta</c>, activo por defecto): quien no está dado de alta pero
/// trae en el token el rol de un tipo base recibe los permisos de ese tipo con alcance a todos los programas. Sin
/// esto nadie podría dar de alta a la primera Dirección. Conviene desactivarlo cuando todo el personal esté dado de alta.</para>
/// </summary>
internal sealed class FuenteDeContextoDeAutorizacion : IFuenteDeContextoDeAutorizacion
{
    public const string ClavePermitirPersonalSinAlta = "Autorizacion:PermitirPersonalSinAlta";

    private readonly AdministracionDbContext _db;
    private readonly bool _permitirSinAlta;

    public FuenteDeContextoDeAutorizacion(AdministracionDbContext db, IConfiguration configuracion)
    {
        _db = db;
        _permitirSinAlta = configuracion.GetValue(ClavePermitirPersonalSinAlta, true);
    }

    public async Task<ContextoDeAutorizacion> ObtenerAsync(UsuarioId id, IReadOnlyCollection<string> rolesDelToken, CancellationToken ct = default)
    {
        if (id == default) return ContextoDeAutorizacion.SinAcceso(id.Valor);

        var usuario = await _db.Usuarios.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id, ct);
        if (usuario is not null)
        {
            var activo = usuario.Estado == EstadoDeUsuario.Activo;
            var permisos = activo
                ? await _db.TiposDeUsuario.AsNoTracking().Where(t => t.Codigo == usuario.Tipo && !t.Eliminado)
                    .Select(t => EF.Property<List<string>>(t, "_permisos")).SingleOrDefaultAsync(ct) ?? new List<string>()
                : new List<string>();
            return new ContextoDeAutorizacion(id.Valor,
                usuario.Clase == ClaseDeUsuario.EvaluadorExterno ? ClaseDeSujeto.EvaluadorExterno : ClaseDeSujeto.Interno,
                activo, usuario.Tipo, permisos.ToHashSet(StringComparer.Ordinal), usuario.Alcance.Tipo,
                usuario.Alcance.Programas.ToHashSet(), await ConflictosDe(id, ct), await AlternoDe(id, ct));
        }

        if (rolesDelToken.Contains("Postulante", StringComparer.OrdinalIgnoreCase))
            return Externo(id, ClaseDeSujeto.Postulante);
        if (rolesDelToken.Contains("Becario", StringComparer.OrdinalIgnoreCase))
            return Externo(id, ClaseDeSujeto.Becario);

        var base_ = TipoDeUsuario.Base.FirstOrDefault(t => rolesDelToken.Contains(t.Codigo, StringComparer.Ordinal));
        if (_permitirSinAlta && base_ is not null)
            return new ContextoDeAutorizacion(id.Valor, ClaseDeSujeto.Interno, true, base_.Codigo, base_.Permisos,
                TipoDeAlcance.Todos, new HashSet<Guid>(), await ConflictosDe(id, ct), await AlternoDe(id, ct));

        return ContextoDeAutorizacion.SinAcceso(id.Valor);
    }

    private static ContextoDeAutorizacion Externo(UsuarioId id, ClaseDeSujeto clase) => new(id.Valor, clase, true, null,
        new HashSet<string>(), TipoDeAlcance.Programas, new HashSet<Guid>(), new HashSet<Guid>(), new HashSet<Guid>());

    private async Task<IReadOnlySet<Guid>> ConflictosDe(UsuarioId id, CancellationToken ct) =>
        (await _db.ConflictosDeInteres.AsNoTracking().Where(c => c.DeclaranteId == id).Select(c => c.PostulanteId).ToListAsync(ct))
        .Select(p => p.Valor).ToHashSet();

    private async Task<IReadOnlySet<Guid>> AlternoDe(UsuarioId id, CancellationToken ct) =>
        (await _db.ResponsablesAlternos.AsNoTracking()
            .Where(r => r.AlternoId == id && r.Estado == EstadoDeReasignacion.Asignado)
            .Select(r => r.PostulanteId).ToListAsync(ct))
        .Select(p => p.Valor).ToHashSet();
}

internal sealed class AccesosDenegadosRepository : IAccesosDenegadosRepository
{
    /// <summary>Base de la llave del candado por usuario (pg_advisory_xact_lock con dos enteros).</summary>
    private const int ClaseDelCandado = 77_077;

    private readonly AdministracionDbContext _db;

    public AccesosDenegadosRepository(AdministracionDbContext db) => _db = db;

    public async Task<(int Previos, bool AlertaEnVentana)> BloquearYContarAsync(UsuarioId usuario, DateTimeOffset desde, CancellationToken ct = default)
    {
        if (_db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Los accesos denegados se cuentan dentro de la transacción del caso de uso.");
        await _db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock({ClaseDelCandado}, hashtext({usuario.Valor.ToString()}))", ct);
        var enVentana = _db.AccesosDenegados.Where(a => a.UsuarioId == usuario && a.OcurridoEn > desde);
        return (await enVentana.CountAsync(ct), await enVentana.AnyAsync(a => a.DisparoAlerta, ct));
    }

    public void Agregar(AccesoDenegadoRegistrado registro) => _db.AccesosDenegados.Add(registro);
}
