using Ascenso.Postulaciones.Domain.Comun;

namespace Ascenso.Postulaciones.Domain.Ciclos;

public sealed record VentanaCiclo
{
    public DateTimeOffset Apertura { get; }
    public DateTimeOffset Cierre { get; }
    public DateTimeOffset LimiteSubsanacion { get; }

    private VentanaCiclo(DateTimeOffset apertura, DateTimeOffset cierre, DateTimeOffset limiteSubsanacion)
    {
        Apertura = apertura;
        Cierre = cierre;
        LimiteSubsanacion = limiteSubsanacion;
    }

    public static Result<VentanaCiclo> Crear(
        DateTimeOffset apertura,
        DateTimeOffset cierre,
        DateTimeOffset limiteSubsanacion,
        DateTimeOffset ahora,
        bool aperturaInmediata = false)
    {
        apertura = aperturaInmediata ? ahora : apertura;
        if (apertura < ahora)
            return FechaInvalida("apertura", "La fecha de apertura no puede estar en el pasado.");

        if (cierre <= apertura)
            return FechaInvalida("cierre", "La fecha de cierre debe ser posterior a la apertura.");

        if (limiteSubsanacion <= cierre)
            return FechaInvalida("limiteSubsanacion", "El límite de subsanación debe ser posterior al cierre.");

        return Restaurar(apertura, cierre, limiteSubsanacion);
    }

    internal static VentanaCiclo Restaurar(DateTimeOffset apertura, DateTimeOffset cierre, DateTimeOffset limiteSubsanacion) =>
        new(apertura.ToUniversalTime(), cierre.ToUniversalTime(), limiteSubsanacion.ToUniversalTime());

    private static Error FechaInvalida(string campo, string motivo) =>
        Error.Validacion("Ciclo.FechasIncoherentes", motivo, new Dictionary<string, string[]> { [campo] = [motivo] });

    public bool AdmiteEnvio(DateTimeOffset ahora) => ahora >= Apertura && ahora < Cierre;

    public bool SeSuperponeCon(VentanaCiclo otra) =>
        Apertura < otra.Cierre && otra.Apertura < Cierre;
}

public sealed record Cupo
{
    public int Valor { get; }

    private Cupo(int valor) => Valor = valor;

    public static Result<Cupo> Crear(int valor, int cupoDisponible, int? cupoTotal = null,
        int ofertasVigentes = 0, int becasVigentes = 0)
    {
        if (valor <= 0)
            return Error.ReglaDeNegocio("Ciclo.CupoInvalido", "El cupo debe ser mayor a cero.");

        if (valor > cupoDisponible)
            return new Error("Ciclo.CupoInvalido",
                $"El cupo solicitado ({valor}) supera el cupo disponible del programa ({cupoDisponible}).", Detalles:
                new Dictionary<string, string[]>
                {
                    ["cupoDisponible"] = [cupoDisponible.ToString()],
                    ["cupoTotal"] = [(cupoTotal ?? cupoDisponible).ToString()],
                    ["ofertasVigentes"] = [ofertasVigentes.ToString()],
                    ["becasVigentes"] = [becasVigentes.ToString()]
                });

        return new Cupo(valor);
    }
}

public sealed record CriteriosAdicionales
{
    public decimal? PromedioMinimo { get; }
    public decimal? UmbralIngreso { get; }

    private CriteriosAdicionales(decimal? promedioMinimo, decimal? umbralIngreso)
    {
        PromedioMinimo = promedioMinimo;
        UmbralIngreso = umbralIngreso;
    }

    public static Result<CriteriosAdicionales> Crear(decimal? promedioMinimo, decimal? umbralIngreso)
    {
        if (promedioMinimo.HasValue && (promedioMinimo.Value < 0m || promedioMinimo.Value > 20m))
            return Error.Validacion("Ciclo.CriteriosInvalidos", "El promedio mínimo debe estar entre 0 y 20.");

        if (umbralIngreso is <= 0m)
            return Error.Validacion("Ciclo.CriteriosInvalidos", "El umbral de ingreso debe ser mayor a cero.");

        return new CriteriosAdicionales(promedioMinimo, umbralIngreso);
    }
}

public sealed record DocumentoRequerido(string TipoDocumento, bool Obligatorio);

public sealed record CarreraDelCiclo(Guid Id, string Nombre);
public sealed record UniversidadDelCiclo(Guid UniversidadId, IReadOnlyList<Guid> CarreraIds,
    string? Nombre = null, IReadOnlyList<CarreraDelCiclo>? Carreras = null);
public sealed record CondicionDelCiclo(string Nombre, string TipoDeDato, decimal? Minimo, decimal? Maximo,
    bool Obligatoria, string? Consecuencia);

public sealed record ElegibilidadHeredada(
    IReadOnlyList<Guid> UniversidadesIds,
    IReadOnlyList<Guid> CarrerasIds,
    string Cobertura,
    string Duracion,
    IReadOnlyList<UniversidadDelCiclo>? Universidades = null,
    IReadOnlyList<CondicionDelCiclo>? Condiciones = null,
    int? PorcentajeCobertura = null,
    decimal? MontoCobertura = null,
    string? NombrePrograma = null);
