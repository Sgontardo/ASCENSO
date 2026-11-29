# 14 · Capa de aplicación: casos de uso

**HU:** HU-14 a HU-25

*El caso de uso solo orquesta: cargar (repositorio) → servicio de dominio → agregado (reglas y evento) → devolver `Result`. **Ni un `if` de negocio en el manejador.** Guardar, escribir la bitácora y dejar los eventos en el outbox lo hace la unidad de trabajo dentro de `TransaccionBehavior` (D-A2-01, D-A2-03).*

**Cómo se implementa** (igual que la HU-26 del Área 3): cada comando o consulta es un `IRequest<Result<T>>` de MediatR. Los comandos (`IComando`) pasan por los behaviors `RegistroTecnicoBehavior` → `AlcanceDelProgramaBehavior` → `ValidacionBehavior` (FluentValidation) → `TransaccionBehavior`. Los errores esperados del negocio son `Error` dentro de un `Result`, no excepciones (D-A2-02).

| HU | Comando / Consulta (`Ascenso.Evaluacion.Application`) | Agregado · método |
|---|---|---|
| HU-14 | `AgregarMiembrosAlComite`, `DesactivarMiembroDelComite`, `DesignarJefaturaDelComite` | `ComiteEvaluador.AgregarMiembro / DesactivarMiembro / DesignarJefatura` |
| HU-15 | `GuardarRubricaDelCiclo`; consultas `ObtenerRubricaDelCiclo`, `ObtenerRubricaDelCicloAnterior` (RD-45) | `ICatalogoDeCiclos` (RD-46) → `CicloDeEvaluacion.Abrir` (si no existe) + `GuardarRubrica` |
| HU-16 | `AsignarEvaluadores` (lote atómico, RD-49); consultas `ObtenerBandejaDeAsignacion`, `ObtenerEvaluadoresDisponibles` | `ICatalogoDePostulaciones` → `CicloDeEvaluacion.RegistrarAsignacion` → `ServicioDeAsignacion.Asignar` (+ `AutorizarEvaluadorUnico`) → `Evaluacion.Asignar` |
| HU-17 | `DeclararSinConflicto`, `DeclararConflictoDeInteres` | `Evaluacion.DeclararSinConflicto / DeclararConflicto` |
| HU-18 | `GuardarBorradorDeEvaluacion`, `EnviarEvaluacion` | `Evaluacion.GuardarBorrador / Enviar` |
| HU-19 | `CerrarPeriodoDeRevision`, consulta `ObtenerAvanceDeRevision` | `CicloDeEvaluacion.CerrarPeriodoDeRevision` |
| HU-20 / HU-21 | `ConsolidarEvaluaciones`, `EmitirRanking` | `ServicioDeConsolidacion` + `PoliticaDeLineaDeCorte` → `Ranking.Preliminar` · `Ranking.Emitir` |
| HU-22 | `PedirEvaluacionAdicional`, `ConfirmarPuntajeEnDiscrepancia`, `EnviarEvaluacion` (rama adicional), consulta `ObtenerDiscrepancia`, proceso programado `AlertarEvaluacionesAdicionalesVencidas` | `Evaluacion.AsignarAdicional / Enviar / RegistrarVencimientoAdicional` · `Ranking.ResolverDiscrepanciaPorDecision / RecalcularYResolverPorEvaluacionAdicional` |
| HU-23 | consulta `ObtenerCasoLimite`, comando `ResolverCasoLimite` (con `ResolutorDeDecisor`: Coordinador o Jefatura activa) | `Ranking.ResolverCasoLimite` |
| HU-24 | `EmitirRanking` (conforma atómicamente, RD-102), consulta `ObtenerListaDeEspera`, comandos idempotentes `ProponerSiguienteAlLiberarseCupo` y `RetirarDeListaDeEsperaAlEmitirOferta` (+ `/api/evaluacion/integracion/eventos/...`, RD-106, RD-107) | `ListaDeEspera.Conformar / ProponerSiguiente / RegistrarOfertaEmitida` |
| HU-25 | comando por ciclo `CerrarListaDeEsperaVencida` + proceso programado `TrabajoCerrarListasDeEsperaVencidas` (Hangfire, actor `Sistema`, `RD-110`, `RD-111`) | `ListaDeEspera.Cerrar` |

Consultas de lectura (bandeja del evaluador, avance de revisión, ranking, lista de espera) pasan **siempre** por `PoliticaDeVisibilidad` y devuelven DTOs, nunca entidades (Clase 09: lo que cruza la frontera son datos simples).

Ejemplo — HU-18:

```csharp
public sealed record EnviarEvaluacion(Guid EvaluacionId, IReadOnlyList<NotaDto> Notas)
    : IRequest<Result<EvaluacionEnviadaDto>>, IComando;

public sealed class EnviarEvaluacionHandler : IRequestHandler<EnviarEvaluacion, Result<EvaluacionEnviadaDto>>
{
    public async Task<Result<EvaluacionEnviadaDto>> Handle(EnviarEvaluacion c, CancellationToken ct)
    {
        var evaluacion = await _evaluaciones.ObtenerPorId(new EvaluacionId(c.EvaluacionId), ct);   // 1 repositorio
        if (evaluacion is null) return EvaluacionErrors.NoEncontrada;
        if (evaluacion.EvaluadorId != _usuario.Id) return Error.AccesoDenegado;                    // seguridad (JWT), no negocio
        var ciclo = await _ciclos.ObtenerPorId(evaluacion.CicloId, ct);

        var resultado = evaluacion.Enviar(c.Notas.ADominio(), ciclo!.Rubrica, ciclo.Periodo, _reloj.Ahora); // 3 agregado: reglas y evento
        if (resultado.EsFallo) return resultado.Error;

        return new EvaluacionEnviadaDto(c.EvaluacionId, evaluacion.Puntaje!.Valor);
        // TransaccionBehavior: SaveChanges (concurrencia optimista) + bitácora + outbox, en una sola transacción
    }
}
```

Ejemplo — HU-23:

```csharp
public sealed class ResolverCasoLimiteHandler : IRequestHandler<ResolverCasoLimite, Result>
{
    public async Task<Result> Handle(ResolverCasoLimite c, CancellationToken ct)
    {
        var ranking = await _rankings.ObtenerDelCiclo(new CicloId(c.CicloId), ct);
        var comite  = await _comites.ObtenerDelPrograma(ranking!.ProgramaId, ct);
        var decisor = _decisores.Desde(_usuario, comite!);                       // Coordinador responsable o Jefatura; si no, Error.AccesoDenegado (CA-23.5)
        if (decisor.EsFallo) return decisor.Error;
        var conflictos = await _conflictos.DelUsuario(_usuario.Id, ranking.CicloId, ct);

        return ranking.ResolverCasoLimite(new CasoLimiteId(c.CasoLimiteId), c.Seleccionadas.ADominio(),
                                          c.OrdenListaDeEspera.ADominio(), decisor.Valor, conflictos, _reloj.Ahora);
    }
}
```
