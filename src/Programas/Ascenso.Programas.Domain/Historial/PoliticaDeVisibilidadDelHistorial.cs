namespace Ascenso.Programas.Domain.Historial;

public enum VisibilidadDelHistorial
{
    Denegada,

    /// <summary>HU-39 FA-2: solo programa, periodo, estado y cobertura (lo necesario para el no doble beneficio).</summary>
    Limitada,

    Completa
}

/// <summary>
/// HU-39 (FA-2, FA-4, RN-12): la Dirección y el Administrador financiero ven todo; el Coordinador, el detalle completo de
/// sus programas y lo limitado de los demás; cualquier otro rol, nada.
/// </summary>
public sealed class PoliticaDeVisibilidadDelHistorial
{
    private const string Direccion = "Direccion";
    private const string AdministradorFinanciero = "AdministradorFinanciero";
    private const string Coordinador = "Coordinador";

    private readonly string? _rol;
    private readonly HashSet<Guid> _programasPropios;

    private PoliticaDeVisibilidadDelHistorial(string? rol, IEnumerable<Guid> programasPropios)
    {
        _rol = rol;
        _programasPropios = programasPropios.ToHashSet();
    }

    public static PoliticaDeVisibilidadDelHistorial Para(string? rol, IEnumerable<Guid> programasDelCoordinador)
        => new(rol, programasDelCoordinador);

    public bool PuedeConsultar => Es(Direccion) || Es(AdministradorFinanciero) || Es(Coordinador);

    public VisibilidadDelHistorial VisibilidadDe(Guid programaId)
    {
        if (Es(Direccion) || Es(AdministradorFinanciero)) return VisibilidadDelHistorial.Completa;
        if (!Es(Coordinador)) return VisibilidadDelHistorial.Denegada;
        return _programasPropios.Contains(programaId) ? VisibilidadDelHistorial.Completa : VisibilidadDelHistorial.Limitada;
    }

    private bool Es(string rol) => string.Equals(_rol, rol, StringComparison.OrdinalIgnoreCase);
}

/// <summary>Estados de la beca con el nombre del PRD; vigente = Otorgada, Activa, Suspendida o Renovada (RD-05).</summary>
public static class EstadosDeBeca
{
    public const string Otorgada = "Otorgada";
    public const string Activa = "Activa";
    public const string Suspendida = "Suspendida";
    public const string Renovada = "Renovada";
    public const string Concluida = "Concluida";
    public const string Revocada = "Revocada";

    private static readonly HashSet<string> Vigentes = [Otorgada, Activa, Suspendida, Renovada];

    public static bool EsVigente(string estado) => Vigentes.Contains(estado);
}
