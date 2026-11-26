using Ascenso.Postulaciones.Domain.Comun;

namespace Ascenso.Postulaciones.Domain.Postulantes;

public sealed record DatosSocioeconomicos
{
    public decimal IngresoFamiliar { get; }
    public int Integrantes { get; }

    private DatosSocioeconomicos(decimal ingresoFamiliar, int integrantes)
    {
        IngresoFamiliar = ingresoFamiliar;
        Integrantes = integrantes;
    }

    public static Result<DatosSocioeconomicos> Crear(decimal ingresoFamiliar, int integrantes)
    {
        if (ingresoFamiliar < 0m)
            return PostulanteErrors.IngresoNegativo;

        if (integrantes < 1)
            return PostulanteErrors.IntegrantesInvalidos;

        return new DatosSocioeconomicos(ingresoFamiliar, integrantes);
    }

    internal static DatosSocioeconomicos Restaurar(decimal ingresoFamiliar, int integrantes) =>
        new(ingresoFamiliar, integrantes);
}
