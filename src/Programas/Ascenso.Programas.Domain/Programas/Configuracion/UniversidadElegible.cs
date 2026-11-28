using Ascenso.Programas.Domain.Shared;

namespace Ascenso.Programas.Domain.Programas;

/// <summary>
/// Value Object: universidad aliada asociada al programa con sus carreras elegibles (HU-27 pasos 2–3).
/// El dominio solo guarda identificadores; que el convenio esté Vigente y que las carreras sean de su
/// convenio lo verifica Aplicación contra el catálogo de universidades (CA-27.2, CA-27.3).
/// </summary>
public sealed class UniversidadElegible : IEquatable<UniversidadElegible>
{
    public Guid UniversidadId { get; }
    public IReadOnlyList<Guid> CarreraIds { get; }

    private UniversidadElegible(Guid universidadId, IReadOnlyList<Guid> carreraIds)
    {
        UniversidadId = universidadId;
        CarreraIds = carreraIds;
    }

    public static Result<UniversidadElegible> Crear(Guid universidadId, IEnumerable<Guid> carreraIds)
    {
        if (universidadId == Guid.Empty)
            return Result.Failure<UniversidadElegible>(ConfiguracionErrors.UniversidadInvalida);

        var carreras = carreraIds.ToList();
        if (carreras.Any(c => c == Guid.Empty))
            return Result.Failure<UniversidadElegible>(ConfiguracionErrors.UniversidadInvalida);
        if (carreras.Distinct().Count() != carreras.Count)
            return Result.Failure<UniversidadElegible>(ConfiguracionErrors.CarreraRepetida);

        return Result.Success(new UniversidadElegible(universidadId, carreras.AsReadOnly()));
    }

    public bool TieneCarreras => CarreraIds.Count > 0;

    public bool Equals(UniversidadElegible? otra)
        => otra is not null
           && UniversidadId == otra.UniversidadId
           && CarreraIds.OrderBy(c => c).SequenceEqual(otra.CarreraIds.OrderBy(c => c));

    public override bool Equals(object? obj) => Equals(obj as UniversidadElegible);

    public override int GetHashCode() => UniversidadId.GetHashCode();
}
