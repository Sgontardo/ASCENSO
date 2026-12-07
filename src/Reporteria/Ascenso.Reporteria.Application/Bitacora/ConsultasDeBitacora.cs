using System.Text.Json;
using Ascenso.Reporteria.Application.Abstracciones;
using Ascenso.Reporteria.Domain.Bitacora;
using Ascenso.Reporteria.Domain.Comun;
using MediatR;

namespace Ascenso.Reporteria.Application.Bitacora;

// Consulta de la bitácora (HU-71; docs/ddd/area-6/11-agregado-registro-de-bitacora.md). Solo lectura: no hay comando
// que edite o borre un registro (CA-71.3). La exportación es un comando porque deja su propio registro.

public sealed record BuscarEnBitacora(FiltrosDeBitacora Filtros, int Pagina = 1, int Tamano = 50)
    : IRequest<Result<PaginaDeBitacoraDto>>, IConsulta;

public sealed record ObtenerRegistroDeBitacora(Guid Id) : IRequest<Result<RegistroDeBitacoraDto>>, IConsulta;

/// <summary>Exporta el resultado en CSV o PDF y registra <c>BitacoraExportada</c> con sus filtros (paso 5).</summary>
public sealed record ExportarBitacora(FiltrosDeBitacora Filtros, string? Formato) : IRequest<Result<ArchivoExportado>>, IComando;

public sealed record RegistroDeBitacoraDto(
    Guid Id, long Secuencia, DateTimeOffset OcurridoEn, string Origen, string ActorTipo, Guid? ActorUsuarioId, string? ActorNombre,
    string ActorRol, string Accion, string EntidadTipo, string EntidadId, Guid? ProgramaId, Guid? PersonaAfectadaId,
    string? EstadoAnterior, string? EstadoNuevo, string? Justificacion, JsonElement? Datos);

/// <summary>Una página del resultado; sin registros trae el aviso y los mismos filtros (FA-1).</summary>
public sealed record PaginaDeBitacoraDto(
    IReadOnlyList<RegistroDeBitacoraDto> Registros, int Total, int Pagina, int Tamano, FiltrosDeBitacora Filtros, string? Aviso);

public sealed record ArchivoExportado(string Nombre, string TipoDeContenido, byte[] Contenido);

internal sealed class ConsultasDeBitacora :
    IRequestHandler<BuscarEnBitacora, Result<PaginaDeBitacoraDto>>,
    IRequestHandler<ObtenerRegistroDeBitacora, Result<RegistroDeBitacoraDto>>,
    IRequestHandler<ExportarBitacora, Result<ArchivoExportado>>
{
    public const int TamanoMaximo = 200;
    public const int MaximoExportable = 10_000;
    public const string SinResultados = "No hay registros que coincidan con los filtros.";

    private readonly ILecturaDeBitacora _lectura;
    private readonly IAutorizacion _autorizacion;
    private readonly ICadenaDeBitacora _cadena;
    private readonly IExportadorDeBitacora _exportador;
    private readonly IUsuarioActual _usuario;
    private readonly ICorrelacion _correlacion;
    private readonly IReloj _reloj;

    public ConsultasDeBitacora(ILecturaDeBitacora lectura, IAutorizacion autorizacion, ICadenaDeBitacora cadena,
        IExportadorDeBitacora exportador, IUsuarioActual usuario, ICorrelacion correlacion, IReloj reloj)
    {
        _lectura = lectura;
        _autorizacion = autorizacion;
        _cadena = cadena;
        _exportador = exportador;
        _usuario = usuario;
        _correlacion = correlacion;
        _reloj = reloj;
    }

    public async Task<Result<PaginaDeBitacoraDto>> Handle(BuscarEnBitacora consulta, CancellationToken ct)
    {
        var alcance = await Alcance(consulta.Filtros, ct);
        if (alcance.EsFallo) return alcance.Error;

        var pagina = Math.Max(1, consulta.Pagina);
        var tamano = Math.Clamp(consulta.Tamano, 1, TamanoMaximo);
        var (registros, total) = await _lectura.BuscarAsync(consulta.Filtros, alcance.Valor, (pagina - 1) * tamano, tamano, ct);
        return new PaginaDeBitacoraDto(registros.Select(ADto).ToList(), total, pagina, tamano, consulta.Filtros,
            total == 0 ? SinResultados : null);
    }

    public async Task<Result<RegistroDeBitacoraDto>> Handle(ObtenerRegistroDeBitacora consulta, CancellationToken ct)
    {
        var alcance = await Alcance(new FiltrosDeBitacora(), ct);
        if (alcance.EsFallo) return alcance.Error;
        return await _lectura.ObtenerAsync(consulta.Id, ct) is { } registro && alcance.Valor.Incluye(registro.ProgramaId)
            ? ADto(registro) : ConsultaErrors.RegistroNoEncontrado;
    }

    public async Task<Result<ArchivoExportado>> Handle(ExportarBitacora comando, CancellationToken ct)
    {
        var formato = comando.Formato?.Trim().ToLowerInvariant();
        if (formato is not ("csv" or "pdf")) return ConsultaErrors.FormatoInvalido;
        var alcance = await Alcance(comando.Filtros, ct);
        if (alcance.EsFallo) return alcance.Error;

        var (registros, total) = await _lectura.BuscarAsync(comando.Filtros, alcance.Valor, 0, MaximoExportable + 1, ct);
        if (total > MaximoExportable) return ConsultaErrors.DemasiadosParaExportar(total);

        var actor = Actor.DeUsuario(_usuario.Id.Valor, _usuario.Rol);
        if (actor.EsFallo) return actor.Error;
        var datos = JsonSerializer.Serialize(new { formato, cantidad = total, filtros = comando.Filtros },
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        await _cadena.AgregarAsync(new EntradaDeBitacora(Guid.NewGuid(), Auditoria.Origen, _reloj.Ahora, actor.Valor,
            CatalogoDeAcciones.BitacoraExportada, new EntidadAfectada(Auditoria.EntidadBitacora, "*"), comando.Filtros.ProgramaId,
            null, null, null, null, PoliticaDeEnmascaramiento.Enmascarar(datos), _correlacion.Id), ct);

        var nombre = $"bitacora-{_reloj.Ahora:yyyyMMdd-HHmmss}.{formato}";
        return formato == "csv"
            ? new ArchivoExportado(nombre, "text/csv; charset=utf-8", _exportador.Csv(registros))
            : new ArchivoExportado(nombre, "application/pdf", _exportador.Pdf(registros, "Bitácora de auditoría de ASCENSO"));
    }

    /// <summary>
    /// Sin el permiso, acceso denegado (CA-71.5, FA-3); un Coordinador queda limitado a sus programas aunque pida otro
    /// (CA-71.4).
    /// </summary>
    private async Task<Result<AlcanceDeConsulta>> Alcance(FiltrosDeBitacora filtros, CancellationToken ct)
    {
        if (filtros.Desde is { } desde && filtros.Hasta is { } hasta && desde > hasta)
            return ConsultaErrors.RangoInvalido;
        var contexto = await _autorizacion.ObtenerAsync(_usuario.Id, _usuario.Rol, ct);
        if (contexto.EsFallo) return contexto.Error;
        var alcance = AlcanceDeConsulta.Para(contexto.Valor, PermisosDeReporteria.ConsultarBitacora);
        return alcance.PuedeConsultar ? alcance : Error.AccesoDenegado;
    }

    private static RegistroDeBitacoraDto ADto(RegistroDeBitacora r) => new(
        r.Id, r.Secuencia, r.OcurridoEn, r.Origen, r.ActorTipo.ToString(), r.ActorUsuarioId, r.ActorNombre, r.ActorRol, r.Accion,
        r.EntidadTipo, r.EntidadId, r.ProgramaId, r.PersonaAfectadaId, r.EstadoAnterior, r.EstadoNuevo, r.Justificacion,
        Leer(r.Datos));

    private static JsonElement? Leer(string datos)
    {
        try { return JsonDocument.Parse(datos).RootElement.Clone(); }
        catch (JsonException) { return null; }
    }
}
