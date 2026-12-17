using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Domain.Revisiones;

public enum EstadoDeRevisionDeSuspension { Vigente, Resuelta }
public enum DecisionDeAviso { NoAvisar, Avisar }

public static class RevisionDeSuspensionErrors
{
    public static readonly Error YaResuelta =
        new("RevisionDeSuspension.YaResuelta", "La suspensión ya fue resuelta.");
}

public sealed record PoliticaDeAvisos
{
    public PoliticaDeAvisos(int intervaloEnDias = 7, int avisoDesdeElCualEscala = 3)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(intervaloEnDias, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(avisoDesdeElCualEscala, 1);
        IntervaloEnDias = intervaloEnDias;
        AvisoDesdeElCualEscala = avisoDesdeElCualEscala;
    }

    public int IntervaloEnDias { get; }
    public int AvisoDesdeElCualEscala { get; }
}

public sealed record RevisionDeSuspensionVencida(
    Guid SuspensionId, Guid BecaId, Guid ProgramaId, string Tipo, int NumeroDeAviso,
    bool InformarADireccion, int DiasSuspendida, DateOnly FechaDeRevision, DateTimeOffset OcurridoEn)
    : EventoDeDominio(OcurridoEn);

public sealed class RevisionDeSuspension : RaizDeAgregado
{
    private RevisionDeSuspension() { }

    public Guid SuspensionId { get; private init; }
    public Guid BecaId { get; private init; }
    public Guid ProgramaId { get; private init; }
    public string Tipo { get; private init; } = null!;
    public string Motivo { get; private init; } = null!;
    public DateOnly? FechaDeRevision { get; private set; }
    public DateTimeOffset SuspendidaDesde { get; private init; }
    public EstadoDeRevisionDeSuspension Estado { get; private set; }
    public int AvisosEnviados { get; private set; }
    public DateOnly? UltimoAvisoEn { get; private set; }
    public DateOnly? UltimoAvisoHistoricoEn { get; private set; }
    public long VersionDeEstado { get; private set; }

    public static Result<RevisionDeSuspension> Registrar(Guid suspensionId, Guid becaId, Guid programaId,
        string tipo, string motivo, DateOnly? fechaDeRevision, DateTimeOffset suspendidaDesde, long versionDeEstado)
    {
        if (suspensionId == Guid.Empty || becaId == Guid.Empty || programaId == Guid.Empty ||
            string.IsNullOrWhiteSpace(tipo) || string.IsNullOrWhiteSpace(motivo) || versionDeEstado < 1)
            return Error.Validacion("Los datos de la suspensión están incompletos.");

        return new RevisionDeSuspension
        {
            SuspensionId = suspensionId, BecaId = becaId, ProgramaId = programaId,
            Tipo = tipo, Motivo = motivo, FechaDeRevision = fechaDeRevision,
            SuspendidaDesde = suspendidaDesde, Estado = EstadoDeRevisionDeSuspension.Vigente,
            VersionDeEstado = versionDeEstado
        };
    }

    public bool PuedeAvisar(DateOnly hoy, PoliticaDeAvisos politica) =>
        Estado == EstadoDeRevisionDeSuspension.Vigente && FechaDeRevision is { } fecha && hoy >= fecha &&
        (UltimoAvisoEn is not { } ultimo || hoy.DayNumber - ultimo.DayNumber >= politica.IntervaloEnDias) &&
        (UltimoAvisoHistoricoEn is not { } historico || hoy > historico);

    public Result<DecisionDeAviso> RegistrarAvisoSiCorresponde(DateOnly hoy, PoliticaDeAvisos politica,
        DateTimeOffset ahora, DateOnly? inicioLocal = null)
    {
        if (!PuedeAvisar(hoy, politica))
            return DecisionDeAviso.NoAvisar;

        AvisosEnviados++;
        UltimoAvisoEn = hoy;
        UltimoAvisoHistoricoEn = hoy;
        var inicio = inicioLocal ?? DateOnly.FromDateTime(SuspendidaDesde.DateTime);
        Registrar(new RevisionDeSuspensionVencida(SuspensionId, BecaId, ProgramaId, Tipo, AvisosEnviados,
            AvisosEnviados >= politica.AvisoDesdeElCualEscala, Math.Max(0, hoy.DayNumber - inicio.DayNumber),
            FechaDeRevision!.Value, ahora));
        return DecisionDeAviso.Avisar;
    }

    public Result PosponerRevision(DateOnly nuevaFecha, long versionDeEstado)
    {
        if (Estado == EstadoDeRevisionDeSuspension.Resuelta)
            return RevisionDeSuspensionErrors.YaResuelta;

        if (versionDeEstado <= VersionDeEstado)
            return Result.Exito();

        FechaDeRevision = nuevaFecha;
        VersionDeEstado = versionDeEstado;
        AvisosEnviados = 0;
        UltimoAvisoEn = null;
        return Result.Exito();
    }

    public Result Resolver(long versionDeEstado)
    {
        if (versionDeEstado > VersionDeEstado)
        {
            Estado = EstadoDeRevisionDeSuspension.Resuelta;
            VersionDeEstado = versionDeEstado;
        }
        return Result.Exito();
    }
}
