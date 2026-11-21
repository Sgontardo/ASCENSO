# 15 · Consistencia bajo concurrencia

RNF del PRD: *"Dos personas actuando al mismo tiempo sobre el mismo caso no deben producir datos contradictorios."* Mecanismo base: **concurrencia optimista** con una columna `version` (`xmin` de Postgres o token de EF Core) en cada raíz de agregado. Al guardar, si la versión cambió, se lanza `ConflictoDeConcurrenciaException`; la aplicación recarga y reintenta, y el agregado decide con el estado nuevo.

| Situación | Qué la resuelve |
|---|---|
| Dos evaluadores envían a la vez sus evaluaciones de la misma postulación (CA-18.6) | Son **agregados distintos**: no compiten. Ambas quedan Enviadas. |
| Doble clic o dos pestañas en "Enviar" (HU-18 FA-5, RD-70) | Misma `Evaluacion`: los comandos del evaluador la toman con `SELECT … FOR UPDATE`; el segundo envío espera al primero, la carga ve `Enviada` y responde "ya fue enviada" (422). Reemplaza el reintento por versión del modelo original; `xmin` queda como red de seguridad. |
| El coordinador modifica la rúbrica mientras se registra la primera asignación | Ambos modifican `CicloDeEvaluacion`: gana uno; el otro reintenta y encuentra la rúbrica Congelada (o Vigente distinta). |
| El evaluador envía mientras declara conflicto en otra pestaña, o mientras lo desactivan | Misma `Evaluacion`: el que llega segundo encuentra Anulada (HU-18 FA-6) o Enviada. |
| El coordinador cierra el periodo mientras un evaluador envía o declara conflicto | `GuardarBorradorDeEvaluacion`, `EnviarEvaluacion`, `DeclararSinConflicto` y `DeclararConflictoDeInteres` leen el `CicloDeEvaluacion` con `SELECT … FOR SHARE` (implementado en la HU-18; orden de bloqueo: evaluación → ciclo); `CerrarPeriodoDeRevision` lo toma con `FOR UPDATE` y verifica el avance **dentro** de la misma transacción. Así el cierre nunca ve un avance desactualizado. |
| Coordinador y Jefatura resuelven el mismo caso límite a la vez | Mismo `Ranking`: gana uno; el otro reintenta y ve el caso ya resuelto. |
| Se liberan dos cupos casi a la vez | Misma `ListaDeEspera`: cada propuesta modifica la versión; no se propone dos veces a la misma postulación. |
| Vence la lista de espera mientras se emite una oferta desde ella (HU-25 FA-2) | Misma `ListaDeEspera`: `RegistrarOfertaEmitida` y `Cerrar` se serializan por versión. |
| Un evento se entrega dos veces (bus "al menos una vez") | Manejadores **idempotentes**: tabla `eventos_procesados` con el Id del evento. |
