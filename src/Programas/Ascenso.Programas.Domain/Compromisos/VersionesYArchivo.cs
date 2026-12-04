using Ascenso.Programas.Domain.Shared;

namespace Ascenso.Programas.Domain.Compromisos;

/// <summary>Resultado de la revisión de una versión del compromiso (HU-38).</summary>
public enum ResultadoDeRevision
{
    Aprobada,
    Rechazada
}

/// <summary>HU-37 (RD-01): compromiso firmado en PDF, JPG o PNG, hasta 10 MB, ya guardado en Firebase.</summary>
public sealed record ArchivoFirmado
{
    public const long TamanoMaximo = 10 * 1024 * 1024;
    public static readonly IReadOnlyList<string> TiposPermitidos = ["application/pdf", "image/jpeg", "image/png"];

    public string Ruta { get; }
    public string TipoMime { get; }
    public long TamanoEnBytes { get; }

    private ArchivoFirmado(string ruta, string tipoMime, long tamanoEnBytes)
    {
        Ruta = ruta;
        TipoMime = tipoMime;
        TamanoEnBytes = tamanoEnBytes;
    }

    public static Result<ArchivoFirmado> Crear(string? ruta, string? tipoMime, long tamanoEnBytes)
    {
        var r = ruta?.Trim() ?? string.Empty;
        return r.Length is 0 or > 500 || tipoMime is null || !TiposPermitidos.Contains(tipoMime) || tamanoEnBytes is <= 0 or > TamanoMaximo
            ? Result.Failure<ArchivoFirmado>(CompromisoErrors.ArchivoInvalido)
            : Result.Success(new ArchivoFirmado(r, tipoMime, tamanoEnBytes));
    }

    public static string ExtensionDe(string tipoMime) => tipoMime switch
    {
        "image/jpeg" => "jpg",
        "image/png" => "png",
        _ => "pdf"
    };
}

/// <summary>HU-37/HU-38 (INV-COM-04): cada carga es una versión nueva; las anteriores se conservan.</summary>
public sealed class VersionDelCompromiso
{
    public Guid Id { get; private set; }
    public Guid CompromisoId { get; private set; }
    public int Numero { get; private set; }
    public ArchivoFirmado Archivo { get; private set; } = null!;
    public DateTimeOffset CargadaEn { get; private set; }
    public ResultadoDeRevision? Resultado { get; private set; }
    public string? MotivoDeRechazo { get; private set; }
    public Guid? RevisadaPor { get; private set; }
    public DateTimeOffset? RevisadaEn { get; private set; }

    private VersionDelCompromiso() { }

    internal static VersionDelCompromiso Nueva(Guid compromisoId, int numero, ArchivoFirmado archivo, DateTimeOffset ahora) => new()
    {
        Id = Guid.NewGuid(),
        CompromisoId = compromisoId,
        Numero = numero,
        Archivo = archivo,
        CargadaEn = ahora
    };

    /// <summary>HU-38: registra la decisión del Coordinador sobre esta versión.</summary>
    internal void Revisar(ResultadoDeRevision resultado, string? motivo, Guid coordinadorId, DateTimeOffset ahora)
    {
        Resultado = resultado;
        MotivoDeRechazo = motivo;
        RevisadaPor = coordinadorId;
        RevisadaEn = ahora;
    }
}

/// <summary>HU-37 paso 5: compromiso cargado; el Área 6 avisa al Coordinador que hay uno por revisar (HU-38).</summary>
public sealed record CompromisoCargado(
    Guid CompromisoId,
    Guid BecaId,
    Guid BecarioId,
    Guid ProgramaId,
    Guid CoordinadorId,
    int NumeroDeVersion,
    string Archivo,
    DateTimeOffset OcurridoEn) : DomainEvent(OcurridoEn);

/// <summary>HU-38 (CA-38.1): compromiso aprobado; el Área 5 activa la beca y se habilitan los desembolsos.</summary>
public sealed record CompromisoAprobado(
    Guid CompromisoId,
    Guid BecaId,
    Guid BecarioId,
    Guid ProgramaId,
    Guid CoordinadorId,
    DateTimeOffset OcurridoEn) : DomainEvent(OcurridoEn);

/// <summary>HU-38 FA-1 (CA-38.3): compromiso rechazado; el becario recibe el motivo y la fecha límite para volver a cargarlo.</summary>
public sealed record CompromisoRechazado(
    Guid CompromisoId,
    Guid BecaId,
    Guid BecarioId,
    Guid ProgramaId,
    Guid CoordinadorId,
    string Motivo,
    DateTimeOffset FechaLimiteDeEntrega,
    DateTimeOffset OcurridoEn) : DomainEvent(OcurridoEn);

/// <summary>HU-37 FA-3 (CA-37.4): el compromiso venció sin entregarse; alerta al Coordinador una sola vez.</summary>
public sealed record CompromisoNoEntregadoATiempo(
    Guid CompromisoId,
    Guid BecaId,
    Guid BecarioId,
    Guid ProgramaId,
    Guid CoordinadorId,
    DateTimeOffset FechaLimiteDeEntrega,
    DateTimeOffset OcurridoEn) : DomainEvent(OcurridoEn);
