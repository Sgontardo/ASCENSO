using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Shared;
using Ascenso.Programas.Domain.Universidades;

namespace Ascenso.Programas.Domain.Ofertas;

/// <summary>Beca vigente del postulante (Otorgada, Activa, Suspendida o Renovada; RD-05), lo necesario para RN-01.</summary>
public sealed record BecaVigente(Guid ProgramaId, Guid PeriodoAcademicoId, bool EsCompleta);

public enum ReglaDeDobleBeneficio
{
    /// <summary>RF-01: beca vigente en el mismo periodo y el programa no permite acumulación.</summary>
    A,

    /// <summary>RN-01: dos coberturas completas vigentes; bloquea siempre, aunque haya acumulación.</summary>
    B
}

public sealed record VerificacionDeDobleBeneficio(bool Impide, ReglaDeDobleBeneficio? Regla, BecaVigente? Causante)
{
    public static readonly VerificacionDeDobleBeneficio Permitida = new(false, null, null);
}

/// <summary>HU-34 paso 2 y HU-35 paso 5: reglas A y B de no doble beneficio (las de la HU-02 del Área 1).</summary>
public static class ServicioDeNoDobleBeneficio
{
    public static VerificacionDeDobleBeneficio Verificar(IEnumerable<BecaVigente> becas, bool destinoCompleto, bool permiteAcumulacion, Guid periodo)
    {
        var vigentes = becas.ToList();

        var completa = vigentes.FirstOrDefault(b => b.EsCompleta);
        if (destinoCompleto && completa is not null)
            return new VerificacionDeDobleBeneficio(true, ReglaDeDobleBeneficio.B, completa);

        var mismoPeriodo = vigentes.FirstOrDefault(b => b.PeriodoAcademicoId == periodo);
        if (!permiteAcumulacion && mismoPeriodo is not null)
            return new VerificacionDeDobleBeneficio(true, ReglaDeDobleBeneficio.A, mismoPeriodo);

        return VerificacionDeDobleBeneficio.Permitida;
    }
}

/// <summary>
/// HU-34 paso 3 (CA-31.5): monto del primer periodo según la cobertura y el costo de matrícula de referencia. Una
/// cobertura total o parcial sin costo para el periodo no se calcula (HU-31 FA-3).
/// </summary>
public static class CalculadoraDeMontoDeOferta
{
    public static Result<Dinero> Calcular(Cobertura cobertura, Dinero? costoDelPeriodo)
    {
        ArgumentNullException.ThrowIfNull(cobertura);
        if (cobertura is CoberturaMontoFijo fijo) return Result.Success(fijo.Monto);
        return costoDelPeriodo is null
            ? Result.Failure<Dinero>(CostoErrors.FaltanteParaElPeriodo)
            : Result.Success(cobertura.CalcularMonto(costoDelPeriodo));
    }
}
