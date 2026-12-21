using Ascenso.GestionDeBecas.Domain.Comun;

namespace Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;

public static class PoliticaDeDuracionDePausa
{
    public static Result Validar(DateOnly hoy, DateOnly inicio, DateOnly fin, int maximo,
        IEnumerable<(DateOnly Inicio, DateOnly Fin)> aprobadas)
    {
        if (inicio < hoy || fin <= inicio)
            return Error.Validacion("El inicio no puede ser pasado y el fin debe ser posterior al inicio.");

        // Insertar el intervalo en la secuencia y sumar únicamente su componente contigua.
        var desde = inicio.DayNumber;
        var hasta = fin.DayNumber;
        var intervalos = aprobadas.ToArray();
        if (intervalos.Any(p => p.Inicio <= fin && p.Fin >= inicio))
            return Error.Validacion("La solicitud se solapa con una pausa aprobada.");
        foreach (var p in intervalos.Where(p => p.Fin < inicio).OrderByDescending(p => p.Fin))
        {
            if (p.Fin.DayNumber + 1 < desde) break;
            desde = Math.Min(desde, p.Inicio.DayNumber);
        }
        foreach (var p in intervalos.Where(p => p.Inicio > fin).OrderBy(p => p.Inicio))
        {
            if (p.Inicio.DayNumber > hasta + 1) break;
            hasta = Math.Max(hasta, p.Fin.DayNumber);
        }
        if (hasta - desde + 1 > maximo)
            return Error.Validacion($"La pausa con sus extensiones supera el máximo de {maximo} días calendario.");
        return Result.Exito();
    }
}
