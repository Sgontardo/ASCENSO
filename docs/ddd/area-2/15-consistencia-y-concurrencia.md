# 15 · Consistencia bajo concurrencia

RNF del PRD: *"Dos personas actuando al mismo tiempo sobre el mismo caso no deben producir datos contradictorios."* Mecanismo base: **concurrencia optimista** con una columna `version` (`xmin` de Postgres o token de EF Core) en cada raíz de agregado. Al guardar, si la versión cambió, se lanza `ConflictoDeConcurrenciaException`; la aplicación recarga y reintenta, y el agregado decide con el estado nuevo.

| Situación | Qué la resuelve |
|---|---|
| Dos evaluadores envían a la vez sus evaluaciones de la misma postulación (CA-18.6) | Son **agregados distintos**: no compiten. Ambas quedan Enviadas. |
| Doble clic o dos pestañas en "Enviar" (HU-18 FA-5, RD-70) | Misma `Evaluacion`: los comandos del evaluador la toman con `SELECT … FOR UPDATE`; el segundo envío espera al primero, la carga ve `Enviada` y responde "ya fue enviada" (422). Reemplaza el reintento por versión del modelo original; `xmin` queda como red de seguridad. |
| El coordinador modifica la rúbrica mientras se registra la primera asignación | Ambos modifican `CicloDeEvaluacion`: gana uno; el otro reintenta y encuentra la rúbrica Congelada (o Vigente distinta). |
| El evaluador envía mientras declara conflicto en otra pestaña, o mientras lo desactivan | Misma `Evaluacion`: el que llega segundo encuentra Anulada (HU-18 FA-6) o Enviada. |
| El coordinador cierra el periodo mientras un evaluador envía o declara conflicto | Los comandos del evaluador leen el `CicloDeEvaluacion` con `SELECT … FOR SHARE` (HU-18; orden evaluación → ciclo); `CerrarPeriodoDeRevision` lo toma con `FOR UPDATE` (HU-19) y cuenta el avance **dentro** de la misma transacción, después de consultar el catálogo del Área 1. Lo confirmado antes se cuenta; lo que llega después encuentra el periodo Cerrado. |
| El coordinador asigna evaluadores mientras se cierra el periodo, o dos primeras asignaciones a la vez | `AsignarEvaluadores` toma el ciclo con `FOR UPDATE` (HU-19, RD-77): se serializa con el cierre y con otras asignaciones del ciclo; la segunda primera asignación ve el periodo Abierto. |
| Consolidar, recalcular o emitir el ranking en paralelo sobre el mismo ciclo (HU-20, RD-86) | `ConsolidarEvaluaciones` y `EmitirRanking` consultan los puertos externos (Área 1 y Área 3) fuera del bloqueo y luego toman `CicloDeEvaluacion` con `SELECT … FOR UPDATE` en la misma transacción; el segundo espera y ve el estado actualizado (`Emitido` → 422), con `xmin` en `Ranking` como red de seguridad. |
| Coordinador y Jefatura resuelven el mismo caso límite a la vez | Mismo `Ranking`: gana uno; el otro reintenta y ve el caso ya resuelto. |
| Se liberan dos cupos casi a la vez | Misma `ListaDeEspera`: cada propuesta modifica la versión; no se propone dos veces a la misma postulación. |
| Vence la lista de espera mientras se emite una oferta desde ella (HU-25 FA-2) | Misma `ListaDeEspera`: `RegistrarOfertaEmitida` y `Cerrar` se serializan por versión. |
| Un evento se entrega dos veces (bus "al menos una vez") | Manejadores **idempotentes**: tabla `eventos_procesados` con el Id del evento. |
