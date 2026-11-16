# 14 · Capa de aplicación: casos de uso

**HU:** HU-14 a HU-25

*El caso de uso solo orquesta: cargar (repositorio) → servicio de dominio → agregado (reglas y evento) → guardar → publicar. **Ni un `if` de negocio en el manejador.***

| HU | Comando / Consulta (`Ascenso.Evaluacion.Application`) | Agregado · método |
|---|---|---|
| HU-14 | `AgregarMiembrosAlComite`, `DesactivarMiembroDelComite`, `DesignarJefaturaDelComite` | `ComiteEvaluador.AgregarMiembro / DesactivarMiembro / DesignarJefatura` |
| HU-15 | `GuardarRubrica`, `CopiarRubricaDelCicloAnterior` | `CicloDeEvaluacion.DefinirCriterios` + `GuardarRubrica` |
| HU-16 | `AsignarEvaluadores` | `ServicioDeAsignacion` → `CicloDeEvaluacion.RegistrarAsignacion` (+ `AutorizarEvaluadorUnico`) + `Evaluacion.Asignar` |
| HU-17 | `DeclararSinConflicto`, `DeclararConflictoDeInteres` | `Evaluacion.DeclararSinConflicto / DeclararConflicto` |
| HU-18 | `GuardarBorradorDeEvaluacion`, `EnviarEvaluacion` | `Evaluacion.GuardarBorrador / Enviar` |
| HU-19 | `CerrarPeriodoDeRevision`, consulta `ObtenerAvanceDeRevision` | `CicloDeEvaluacion.CerrarPeriodoDeRevision` |
| HU-20 / HU-21 | `ConsolidarEvaluaciones`, `EmitirRanking` | `ServicioDeConsolidacion` + `PoliticaDeLineaDeCorte` → `Ranking.Preliminar` · `Ranking.Emitir` |
| HU-22 | `PedirEvaluacionAdicional`, `ConfirmarPuntajeEnDiscrepancia` | `Evaluacion.AsignarAdicional` · `Ranking.ResolverDiscrepanciaPorDecision` · `Ranking.Recalcular` |
| HU-23 | `ResolverCasoLimite` | `Ranking.ResolverCasoLimite` |
| HU-24 | manejador `ConformarListaDeEspera` (de `RankingEmitido`), `ProponerSiguienteAlLiberarseCupo`, consulta `ObtenerListaDeEspera` | `ListaDeEspera.Conformar / ProponerSiguiente` |
| HU-25 | proceso programado `CerrarListasDeEsperaVencidas` (Hangfire) | `ListaDeEspera.Cerrar` |

Consultas de lectura (bandeja del evaluador, avance de revisión, ranking, lista de espera) pasan **siempre** por `PoliticaDeVisibilidad` y devuelven DTOs, nunca entidades (Clase 09: lo que cruza la frontera son datos simples).

Ejemplo — HU-18:

```csharp
public sealed record EnviarEvaluacionRequest(Guid EvaluacionId, IReadOnlyList<NotaDto> Notas);
public sealed record EnviarEvaluacionResponse(Guid EvaluacionId, decimal Puntaje);

public sealed class EnviarEvaluacionHandler
{
    public async Task<EnviarEvaluacionResponse> Manejar(EnviarEvaluacionRequest r, UsuarioActual usuario)
    {
        var evaluacion = await _evaluaciones.ObtenerPorId(new EvaluacionId(r.EvaluacionId))   // 1 repositorio
                         ?? throw new EvaluacionNoEncontradaException();
        _autorizacion.ExigirQueSeaElEvaluador(usuario, evaluacion.EvaluadorId);               // seguridad (JWT), no negocio
        var ciclo = await _ciclos.ObtenerPorId(evaluacion.CicloId);                            // 1 repositorio

        evaluacion.Enviar(r.Notas.ADominio(), ciclo!.Rubrica, ciclo.Periodo, _reloj);          // 3 agregado: reglas y evento

        await _evaluaciones.Guardar(evaluacion);                                               // 1 (concurrencia optimista)
        await _eventos.Publicar(evaluacion.EventosPendientes);                                 // 4 después de guardar
        return new EnviarEvaluacionResponse(r.EvaluacionId, evaluacion.Puntaje!.Valor);
    }
}
```

Ejemplo — HU-23:

```csharp
public sealed class ResolverCasoLimiteHandler
{
    public async Task Manejar(ResolverCasoLimiteRequest r, UsuarioActual usuario)
    {
        var ranking = await _rankings.ObtenerDelCiclo(new CicloId(r.CicloId));
        var comite  = await _comites.ObtenerDelPrograma(ranking!.ProgramaId);
        var decisor = _decisores.Desde(usuario, comite!);                        // Coordinador responsable o Jefatura; si no, acceso negado (CA-23.5)
        var conflictos = await _conflictos.DelUsuario(usuario.Id, ranking.CicloId);

        ranking.ResolverCasoLimite(new CasoLimiteId(r.CasoLimiteId), r.Seleccionadas.ADominio(),
                                   r.OrdenListaDeEspera.ADominio(), decisor, conflictos, _reloj);

        await _rankings.Guardar(ranking);
        await _eventos.Publicar(ranking.EventosPendientes);
    }
}
```
