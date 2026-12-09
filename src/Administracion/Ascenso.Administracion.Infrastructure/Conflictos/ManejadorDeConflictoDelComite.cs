using System.Text.Json;
using Ascenso.Administracion.Application.Conflictos;
using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Conflictos;
using Ascenso.Administracion.Infrastructure.Mensajeria;
using MediatR;

namespace Ascenso.Administracion.Infrastructure.Conflictos;

/// <summary>
/// <c>ConflictoDeInteresDeclarado</c> que publica Evaluación cuando un Miembro del comité declara conflicto
/// (HU-17 FA-1): <c>{ evaluadorId, postulanteId, postulacionId, causa, explicacion }</c>. Se incorpora al registro
/// único (HU-79 FA-5). El mismo nombre de evento publicado por este servicio (con <c>declaranteId</c>) se ignora.
/// </summary>
internal sealed class ManejadorDeConflictoDelComite : IManejadorDeEventoRecibido
{
    private readonly ISender _sender;

    public ManejadorDeConflictoDelComite(ISender sender) => _sender = sender;

    public string Tipo => "ConflictoDeInteresDeclarado";

    public async Task<Result> ManejarAsync(EventoRecibidoParaProcesar evento, CancellationToken ct)
    {
        var contenido = evento.Contenido;
        if (!contenido.TryGetProperty("evaluadorId", out _))
            return Result.Exito(); // propio o de otra área: no es del comité

        var comando = new ConsolidarConflictoDelComite(
            contenido.GetProperty("evaluadorId").GetGuid(),
            contenido.GetProperty("postulanteId").GetGuid(),
            LeerCausa(contenido.GetProperty("causa")),
            contenido.TryGetProperty("explicacion", out var explicacion) ? explicacion.GetString() : null,
            contenido.TryGetProperty("postulacionId", out var postulacion) && postulacion.ValueKind == JsonValueKind.String
                ? postulacion.GetGuid() : null,
            contenido.TryGetProperty("ocurridoEn", out var ocurrido) ? ocurrido.GetDateTimeOffset()
                : evento.OcurridoEn ?? evento.RecibidoEn);

        var resultado = await _sender.Send(comando, ct);
        return resultado.EsExito ? Result.Exito() : resultado.Error;
    }

    /// <summary>La causa llega como texto (JsonStringEnumConverter) o, por compatibilidad, como número.</summary>
    private static CausaDeConflicto LeerCausa(JsonElement causa) => causa.ValueKind == JsonValueKind.Number
        ? (CausaDeConflicto)causa.GetInt32()
        : Enum.Parse<CausaDeConflicto>(causa.GetString()!, ignoreCase: true);
}
