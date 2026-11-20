using Ascenso.Evaluacion.Domain.Comites;

namespace Ascenso.Evaluacion.Application.Comites;

/// <summary>Miembro del comité tal como lo ve el Coordinador (HU-14 paso 2).</summary>
public sealed record MiembroDto(Guid UsuarioId, string Nombre, string Tipo, bool Activo, bool EsJefatura);

/// <summary>Comité evaluador de un programa: activos primero, con la jefatura marcada.</summary>
public sealed record ComiteDto(Guid ProgramaId, Guid? JefaturaId, bool CumpleMinimoDeMiembros, IReadOnlyList<MiembroDto> Miembros)
{
    public static ComiteDto Vacio(Guid programaId) => new(programaId, null, false, Array.Empty<MiembroDto>());

    public static ComiteDto Desde(ComiteEvaluador comite) => new(
        comite.ProgramaId.Valor,
        comite.JefaturaId?.Valor,
        comite.CumpleMinimoDeMiembros,
        comite.Miembros
            .OrderByDescending(m => m.EstaActivo)
            .ThenBy(m => m.Nombre)
            .Select(m => new MiembroDto(
                m.UsuarioId.Valor, m.Nombre, m.Tipo.ToString(), m.EstaActivo, comite.EsJefatura(m.UsuarioId)))
            .ToList());
}

/// <summary>Respuesta de los comandos del comité: el comité actualizado y las advertencias que no bloquean.</summary>
public sealed record RespuestaDelComite(ComiteDto Comite, IReadOnlyList<string> Advertencias)
{
    /// <summary>Advertencia de HU-14 FA-1 (CA-14.2).</summary>
    public const string AdvertenciaDeMinimo =
        "El comité necesita al menos dos miembros activos para cumplir el mínimo de evaluaciones";

    public static RespuestaDelComite Desde(ComiteEvaluador comite) => new(
        ComiteDto.Desde(comite),
        comite.CumpleMinimoDeMiembros ? Array.Empty<string>() : new[] { AdvertenciaDeMinimo });
}
