namespace Ascenso.Postulaciones.Domain.Ciclos;

public enum ResultadoDeElegibilidad
{
    Elegible,
    UniversidadNoElegible,
    CarreraNoElegible
}

public static class IndicadorDeElegibilidad
{
    public static ResultadoDeElegibilidad Calcular(ElegibilidadHeredada elegibilidad, Guid universidadId, Guid carreraId)
    {
        if (!elegibilidad.UniversidadesIds.Contains(universidadId))
            return ResultadoDeElegibilidad.UniversidadNoElegible;

        var coincidencia = elegibilidad.Universidades?.Any(u =>
            u.UniversidadId == universidadId && u.CarreraIds.Contains(carreraId)) == true;
        return coincidencia ? ResultadoDeElegibilidad.Elegible : ResultadoDeElegibilidad.CarreraNoElegible;
    }
}
