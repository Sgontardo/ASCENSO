using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Domain.Rankings;

/// <summary>Resultado de aplicar la política de línea de corte sobre las postulaciones consolidadas.</summary>
public sealed record ResultadoDeLineaDeCorte(
    LineaDeCorte LineaDeCorte,
    IReadOnlyList<PosicionEnRanking> Posiciones,
    IReadOnlyList<CasoLimite> CasosLimite,
    string? Alerta);

/// <summary>
/// Servicio de dominio puro: separa primero las postulaciones bajo el puntaje mínimo de aprobación (RD-08, RD-82)
/// y luego recorre las elegibles por bloques de igual puntaje acumulando cupo y presupuesto para ubicar la línea
/// de corte y detectar casos límite (HU-20 pasos 5 y 6, CA-20.3, CA-20.4, FA-3, FA-4, FA-5, RD-83, RD-84).
/// </summary>
public sealed class PoliticaDeLineaDeCorte
{
    public const string AlertaSinCupoNiPresupuesto =
        "Sin cupo o presupuesto disponible para otorgar becas en este ciclo.";

    public ResultadoDeLineaDeCorte Aplicar(
        IReadOnlyList<ResultadoDeConsolidacion> ordenados,
        CondicionesDeOtorgamiento condiciones,
        PuntajeMinimoDeAprobacion? puntajeMinimo)
    {
        // Asignar posición ordinal (1..N) y separar primero las que no alcanzan el puntaje mínimo (RD-82).
        var elegibles = new List<(int Posicion, ResultadoDeConsolidacion Dato)>();
        var posicionesFinales = new PosicionEnRanking[ordenados.Count];

        for (var i = 0; i < ordenados.Count; i++)
        {
            var r = ordenados[i];
            var posicion = i + 1;

            if (puntajeMinimo is not null && !puntajeMinimo.Aprueba(r.PuntajeConsolidado))
            {
                posicionesFinales[i] = PosicionEnRanking.Crear(
                    posicion, r, UbicacionRespectoDelCorte.BajoPuntajeMinimo);
            }
            else
            {
                elegibles.Add((posicion, r));
            }
        }

        // FA-5: sin cupo o presupuesto disponible -> corte en 0 con alerta, todas las elegibles a ListaDeEspera.
        if (condiciones.CupoDelCiclo == 0 || condiciones.PresupuestoDisponible == Dinero.Cero)
        {
            foreach (var (pos, dato) in elegibles)
                posicionesFinales[pos - 1] = PosicionEnRanking.Crear(pos, dato, UbicacionRespectoDelCorte.ListaDeEspera);

            return new ResultadoDeLineaDeCorte(
                LineaDeCorte.SinSeleccionados(),
                posicionesFinales.ToList(),
                Array.Empty<CasoLimite>(),
                AlertaSinCupoNiPresupuesto);
        }

        var cupoUsado = 0;
        var presupuestoUsado = Dinero.Cero;
        var ultimaPosicionDentro = 0;
        var corteCerrado = false;
        var casosLimite = new List<CasoLimite>();

        // Agrupar las elegibles por puntaje consolidado (manteniendo el orden ya establecido).
        var indice = 0;
        while (indice < elegibles.Count)
        {
            var puntajeGrupo = elegibles[indice].Dato.PuntajeConsolidado.Valor;
            var grupo = new List<(int Posicion, ResultadoDeConsolidacion Dato)>();
            while (indice < elegibles.Count && elegibles[indice].Dato.PuntajeConsolidado.Valor == puntajeGrupo)
            {
                grupo.Add(elegibles[indice]);
                indice++;
            }

            if (corteCerrado)
            {
                MarcarTodas(posicionesFinales, grupo, UbicacionRespectoDelCorte.ListaDeEspera);
                continue;
            }

            var cupoRestante = condiciones.CupoDelCiclo - cupoUsado;
            var presupuestoRestante = condiciones.PresupuestoDisponible.Restar(presupuestoUsado).Valor;

            if (cupoRestante <= 0)
            {
                corteCerrado = true;
                MarcarTodas(posicionesFinales, grupo, UbicacionRespectoDelCorte.ListaDeEspera);
                continue;
            }

            var montoGrupo = Dinero.Sumar(grupo.Select(x => x.Dato.MontoEstimado));

            if (grupo.Count <= cupoRestante && montoGrupo.CabeEn(presupuestoRestante))
            {
                // Todo el grupo cabe en cupo y presupuesto.
                foreach (var (pos, dato) in grupo)
                {
                    posicionesFinales[pos - 1] = PosicionEnRanking.Crear(pos, dato, UbicacionRespectoDelCorte.DentroDelCorte);
                    cupoUsado++;
                    presupuestoUsado = presupuestoUsado.Sumar(dato.MontoEstimado);
                    ultimaPosicionDentro = pos;
                }
                continue;
            }

            // No cabe el grupo completo.
            corteCerrado = true;
            MarcarTodas(posicionesFinales, grupo, UbicacionRespectoDelCorte.ListaDeEspera);

            var algunaCabeEnPresupuesto = grupo.Any(x => x.Dato.MontoEstimado.CabeEn(presupuestoRestante));

            if (grupo.Count >= 2 && algunaCabeEnPresupuesto)
            {
                // FA-3: empate en la línea de corte (2+ postulaciones compitiendo por cupos o presupuesto restante).
                // RD-96: N nunca supera los integrantes del grupo que realmente caben juntos en el presupuesto restante.
                var maxPorPresupuesto = 0;
                var acumulado = Dinero.Cero;
                foreach (var monto in grupo.Select(x => x.Dato.MontoEstimado).OrderBy(m => m.Valor))
                {
                    var siguiente = acumulado.Sumar(monto);
                    if (!siguiente.CabeEn(presupuestoRestante))
                        break;

                    acumulado = siguiente;
                    maxPorPresupuesto++;
                }

                var cuposEnDisputa = Math.Min(cupoRestante, Math.Min(grupo.Count - 1, maxPorPresupuesto));
                casosLimite.Add(CasoLimite.Empate(
                    grupo.Select(x => x.Dato.PostulacionId).ToList(),
                    cuposEnDisputa,
                    presupuestoRestante));
            }
            else if (!algunaCabeEnPresupuesto)
            {
                // FA-4: queda cupo pero ni la siguiente postulación cabe en el presupuesto restante (informativo).
                casosLimite.Add(CasoLimite.PresupuestoInsuficiente(
                    grupo.Select(x => x.Dato.PostulacionId).ToList(),
                    presupuestoRestante));
            }
        }

        return new ResultadoDeLineaDeCorte(
            new LineaDeCorte(ultimaPosicionDentro, cupoUsado, presupuestoUsado),
            posicionesFinales.ToList(),
            casosLimite,
            Alerta: null);
    }

    private static void MarcarTodas(
        PosicionEnRanking[] destino,
        IEnumerable<(int Posicion, ResultadoDeConsolidacion Dato)> grupo,
        UbicacionRespectoDelCorte ubicacion)
    {
        foreach (var (pos, dato) in grupo)
            destino[pos - 1] = PosicionEnRanking.Crear(pos, dato, ubicacion);
    }
}
