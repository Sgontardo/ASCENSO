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
        if (!aperturaInmediata && apertura < ahora)
            return Error.Validacion("Ciclo.FechasIncoherentes", "La fecha de apertura no puede estar en el pasado.");

        if (cierre <= apertura)
            return Error.Validacion("Ciclo.FechasIncoherentes", "La fecha de cierre debe ser posterior a la apertura.");

        if (limiteSubsanacion <= cierre)
            return Error.Validacion("Ciclo.FechasIncoherentes", "El límite de subsanación debe ser posterior al cierre.");

        return new VentanaCiclo(apertura, cierre, limiteSubsanacion);
    }

    public bool AdmiteEnvio(DateTimeOffset ahora) => ahora >= Apertura && ahora < Cierre;

    public bool SeSuperponeCon(VentanaCiclo otra) =>
        Apertura < otra.Cierre && otra.Apertura < Cierre;
}

public sealed record Cupo
{
    public int Valor { get; }

    private Cupo(int valor) => Valor = valor;

    public static Result<Cupo> Crear(int valor, int cupoDisponible)
    {
        if (valor <= 0)
            return Error.ReglaDeNegocio("Ciclo.CupoInvalido", "El cupo debe ser mayor a cero.");

        if (valor > cupoDisponible)
            return Error.ReglaDeNegocio("Ciclo.CupoInvalido", $"El cupo solicitado ({valor}) supera el cupo disponible del programa ({cupoDisponible}).");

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

        if (umbralIngreso.HasValue && umbralIngreso.Value < 0m)
            return Error.Validacion("Ciclo.CriteriosInvalidos", "El umbral de ingreso debe ser mayor o igual a cero.");

        return new CriteriosAdicionales(promedioMinimo, umbralIngreso);
    }
}

public sealed record DocumentoRequerido(string TipoDocumento, bool Obligatorio);

public sealed record ElegibilidadHeredada(
    IReadOnlyList<Guid> UniversidadesIds,
    IReadOnlyList<Guid> CarrerasIds,
    string Cobertura,
    string Duracion);
