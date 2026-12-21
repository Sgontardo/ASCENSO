using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Application.Ciclos;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Postulaciones;

namespace Ascenso.Postulaciones.Application.Documentos;

public sealed record CicloDeVerificacion(Guid Id, Guid ProgramaId, string Periodo, DateTimeOffset Cierre);
public sealed record FilaDeVerificacion(Guid Id, string? Numero, string Postulante, int Cargados, int Aprobados, int Rechazados,
    string Estado);
public sealed record DetalleDeVerificacion(Guid Id, string? Numero, string Postulante, string? CondicionAcademica,
    DateTimeOffset FechaLimite, bool PuedeDecidir, bool DocumentacionVerificada, IReadOnlyList<DocumentoDto> Documentos,
    string Estado, uint Version, Guid CicloId, MotivoNoElegible? MotivoNoElegible, EstadoDeAnulacion? Anulacion = null);
public sealed record DecisionDocumental(string Tipo, int Version, bool Aprueba, string? Motivo, bool AcreditaCondicion);

public interface IConflictosDeInteres
{
    Task<bool> ExisteAsync(Guid coordinador, Guid postulante, string cuentaPostulante, CancellationToken ct);
    Task RegistrarAsync(Guid evento, Guid declarante, Guid persona, DateTimeOffset desde, CancellationToken ct);
}

public interface IRepositorioDeVerificacion
{
    Task<IReadOnlyList<CicloDeVerificacion>> CiclosAsync(CancellationToken ct);
    Task<Guid?> ProgramaDeCicloAsync(Guid id, CancellationToken ct);
    Task<Guid?> ProgramaDePostulacionAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<FilaDeVerificacion>> BandejaAsync(Guid ciclo, Guid coordinador, CancellationToken ct);
    Task<Result<DetalleDeVerificacion>> DetalleAsync(Guid id, Guid coordinador, CancellationToken ct);
    Task<Result<DetalleDeVerificacion>> DecidirAsync(Guid id, Guid coordinador, DecisionDocumental decision, CancellationToken ct);
}

public sealed class VerificarDocumentos(IRepositorioDeVerificacion repositorio, IProgramasParaCiclos programas,
    IAnulacionNoElegible anulacion, IAutorizacion? autorizacion = null, IContextoDeUsuario? usuario = null)
{
    public static readonly Error Conflicto = Error.Prohibido("Verificacion.ConflictoDeInteres",
        "Declaraste un conflicto de interés. Otra persona responsable debe verificar esta postulación.");
    public static readonly Error NoEncontrado = Error.NoEncontrado("Verificacion.NoEncontrada", "No se encontró el expediente o el ciclo.");

    public async Task<Result<IReadOnlyList<CicloDeVerificacion>>> CiclosAsync(Guid coordinador, CancellationToken ct)
    {
        var ciclos = await repositorio.CiclosAsync(ct);
        var visibles = new List<CicloDeVerificacion>();
        foreach (var grupo in ciclos.GroupBy(c => c.ProgramaId))
        {
            var acceso = await AutorizarAsync(grupo.Key, coordinador, PermisosDePostulaciones.VerificarPostulaciones, ct);
            if (acceso.EsExitoso) visibles.AddRange(grupo);
            else if (acceso.Error.Tipo == TipoDeError.ServicioNoDisponible)
                return Result.Fallo<IReadOnlyList<CicloDeVerificacion>>(acceso.Error);
            else if (acceso.Error == AutorizacionErrors.SinPermiso)
                return Result.Fallo<IReadOnlyList<CicloDeVerificacion>>(acceso.Error);
        }
        return Result.Exito<IReadOnlyList<CicloDeVerificacion>>(visibles);
    }

    public async Task<Result<IReadOnlyList<FilaDeVerificacion>>> BandejaAsync(Guid ciclo, Guid coordinador, CancellationToken ct)
    {
        var acceso = await AutorizarAsync(await repositorio.ProgramaDeCicloAsync(ciclo, ct), coordinador,
            PermisosDePostulaciones.VerificarPostulaciones, ct);
        return acceso.EsExitoso ? Result.Exito(await repositorio.BandejaAsync(ciclo, coordinador, ct))
            : Result.Fallo<IReadOnlyList<FilaDeVerificacion>>(acceso.Error);
    }

    public async Task<Result<DetalleDeVerificacion>> ConsultarAsync(Guid id, Guid coordinador,
        DecisionDocumental? decision, CancellationToken ct)
    {
        var acceso = await AutorizarAsync(await repositorio.ProgramaDePostulacionAsync(id, ct), coordinador,
            PermisosDePostulaciones.VerificarPostulaciones, ct);
        if (acceso.EsFallido) return acceso.Error;
        if (decision is not null) return await repositorio.DecidirAsync(id, coordinador, decision, ct);
        var detalle = await repositorio.DetalleAsync(id, coordinador, ct);
        if (detalle.EsFallido || detalle.Valor.Estado != nameof(EstadoPostulacion.NoElegible)) return detalle;
        return detalle.Valor with { Anulacion = await anulacion.DisponibilidadAsync(detalle.Valor.CicloId, ct) };
    }

    public async Task<Result<AnulacionConfirmada>> AnularAsync(Guid id, Guid coordinador, SolicitudDeAnulacion solicitud,
        CancellationToken ct)
    {
        var acceso = await AutorizarAsync(await repositorio.ProgramaDePostulacionAsync(id, ct), coordinador,
            PermisosDePostulaciones.AnularResultadoNoElegible, ct);
        return acceso.EsFallido ? acceso.Error : await anulacion.AnularAsync(id, coordinador, solicitud, ct);
    }

    private async Task<Result> AutorizarAsync(Guid? programa, Guid coordinador, string permiso, CancellationToken ct)
    {
        if (programa is not Guid id) return Result.Fallo(NoEncontrado);
        try
        {
            var datos = await programas.ObtenerAsync(id, ct);
            if (datos?.CoordinadorId != coordinador)
                return Result.Fallo(Error.Prohibido("Verificacion.FueraDeAlcance", "Se requiere ser el coordinador responsable del programa."));
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && ex is (HttpRequestException or TaskCanceledException or TimeoutException))
        {
            return Result.Fallo(Error.ServicioNoDisponible("Verificacion.ProgramaNoDisponible", "No se pudo comprobar quién coordina el programa."));
        }

        if (autorizacion is not null)
        {
            Result<ContextoDeAutorizacion> acceso;
            try
            {
                acceso = await autorizacion.ObtenerAsync(coordinador, usuario?.RolParaAutorizacion() ?? "Coordinador", ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested
                && ex is (HttpRequestException or TaskCanceledException or TimeoutException))
            {
                return Result.Fallo(AutorizacionErrors.NoDisponible);
            }
            if (acceso.EsFallido) return Result.Fallo(acceso.Error);
            if (!acceso.Valor.Activo || !acceso.Valor.Tiene(permiso) || !acceso.Valor.CubrePrograma(id))
                return Result.Fallo(AutorizacionErrors.SinPermiso);
        }
        return Result.Exito();
    }
}
