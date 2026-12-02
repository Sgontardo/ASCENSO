using Ascenso.Postulaciones.Application.Ciclos;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Postulaciones;

namespace Ascenso.Postulaciones.Application.Documentos;

public sealed record CicloDeVerificacion(Guid Id, Guid ProgramaId, string Periodo, DateTimeOffset Cierre);
public sealed record FilaDeVerificacion(Guid Id, string? Numero, string Postulante, int Cargados, int Aprobados, int Rechazados);
public sealed record DetalleDeVerificacion(Guid Id, string? Numero, string Postulante, string? CondicionAcademica,
    DateTimeOffset FechaLimite, bool PuedeDecidir, bool DocumentacionVerificada, IReadOnlyList<DocumentoDto> Documentos);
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

public sealed class VerificarDocumentos(IRepositorioDeVerificacion repositorio, IProgramasParaCiclos programas)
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
            var acceso = await AutorizarAsync(grupo.Key, coordinador, ct);
            if (acceso.EsExitoso) visibles.AddRange(grupo);
            else if (acceso.Error.Tipo == TipoDeError.ServicioNoDisponible)
                return Result.Fallo<IReadOnlyList<CicloDeVerificacion>>(acceso.Error);
        }
        return Result.Exito<IReadOnlyList<CicloDeVerificacion>>(visibles);
    }

    public async Task<Result<IReadOnlyList<FilaDeVerificacion>>> BandejaAsync(Guid ciclo, Guid coordinador, CancellationToken ct)
    {
        var acceso = await AutorizarAsync(await repositorio.ProgramaDeCicloAsync(ciclo, ct), coordinador, ct);
        return acceso.EsExitoso ? Result.Exito(await repositorio.BandejaAsync(ciclo, coordinador, ct))
            : Result.Fallo<IReadOnlyList<FilaDeVerificacion>>(acceso.Error);
    }

    public async Task<Result<DetalleDeVerificacion>> ConsultarAsync(Guid id, Guid coordinador,
        DecisionDocumental? decision, CancellationToken ct)
    {
        var acceso = await AutorizarAsync(await repositorio.ProgramaDePostulacionAsync(id, ct), coordinador, ct);
        if (acceso.EsFallido) return acceso.Error;
        return decision is null ? await repositorio.DetalleAsync(id, coordinador, ct)
            : await repositorio.DecidirAsync(id, coordinador, decision, ct);
    }

    private async Task<Result> AutorizarAsync(Guid? programa, Guid coordinador, CancellationToken ct)
    {
        if (programa is not Guid id) return Result.Fallo(NoEncontrado);
        try
        {
            var datos = await programas.ObtenerAsync(id, ct);
            return datos?.CoordinadorId == coordinador ? Result.Exito()
                : Result.Fallo(Error.Prohibido("Verificacion.FueraDeAlcance", "Se requiere ser el coordinador responsable del programa."));
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && ex is (HttpRequestException or TaskCanceledException or TimeoutException))
        {
            return Result.Fallo(Error.ServicioNoDisponible("Verificacion.ProgramaNoDisponible", "No se pudo comprobar quién coordina el programa."));
        }
    }
}
