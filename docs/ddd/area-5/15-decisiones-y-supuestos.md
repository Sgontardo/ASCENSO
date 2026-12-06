# 15 · Decisiones y supuestos

## Supuestos heredados del PRD y de las HU

| # | Supuesto | Fuente |
|---|---|---|
| H1 | La evaluación de mérito sigue siendo humana; la permanencia solo propone suspensión o revocación. | PRD (supuestos), RD-19 |
| H2 | Las universidades aliadas comparten información académica; el mecanismo (manual o automatizado) no está definido. | PRD (supuestos) |
| H3 | Una beca `Otorgada` puede revocarse (compromiso nunca entregado, información falsa). | RD-15 |
| H4 | Una beca `Renovada` que se suspende vuelve a `Activa` al reactivarse. | RD-16 |
| H5 | Concluida y Revocada son finales; continuar exige postular de nuevo. | PRD, RN-19 |

## Decisiones nuevas (a confirmar)

| # | Decisión | Alternativa | Impacto |
|---|---|---|---|
| 1 | **HU-45 a HU-48 quedan definitivamente fuera de los 11 changes del Área 5 (`hu51`–`hu61`).** El Área 5 solo ejecuta `Beca.Suspender` y `Beca.Revocar` internamente desde HU-55 (consecuencia) y `Beca.Suspender` desde HU-60 (pausa). Los endpoints directos del Coordinador de HU-45/46/47/48 (`SuspenderBeca`, `PosponerRevisionDeSuspension`, `ReactivarBeca`, `RevocarBeca`) se implementan desde los changes del Área 4 (`hu45`–`hu48`) sobre el código de `Ascenso.Seguimiento` (acuerdo A1/A2 confirmado). | Modelar e implementar HU-45, HU-47 y HU-48 completas dentro del Área 5 | **Alto. Confirmado (A1/A2).** |
| 2 | **Orden de severidad:** `Revocación > Suspensión > Llamado de atención`. El PRD solo lo declara en HU-54. | — | Bajo |
| 3 | **Contrato de configuración del programa con el Área 3.** `IConfiguracionDelPrograma` expone: condiciones de permanencia y consecuencias, mínimo de renovación, ventana, duración, pausa máxima, compromiso exigido y excepción de conclusión. Hay que acordar nombres y firmas con quien modele HU-27. | — | **Alto. Confirmar con el responsable del Área 3.** |
| 4 | **Reserva de presupuesto con el Área 3.** Este servicio publica `RenovacionSolicitada`, `RenovacionRechazada`, `BecaRevocada` y `BecaConcluida`; el Área 3 publica `PresupuestoReservado` y `ReservaDePresupuestoRechazada`. **Nota de integración real:** en `Ascenso.Programas` ya existen `POST /api/programas/{id}/reservas` (`origen: "Renovacion"`) y `POST /api/programas/{id}/reservas/{origenId}/liberacion`, y hoy el receptor de Programas consume `BecaRevocada` y `BecaConcluida`, pero aún no consume `RenovacionSolicitada` ni `RenovacionRechazada`. Acordar con Área 3 si agrega esos consumidores asíncronos (usando `renovacionId` como `origenId`) o si Área 5 llama al endpoint HTTP. | Llamada HTTP directa sin eventos de renovación | **Alto. Confirmar con el responsable del Área 3 (D6).** |
| 5 | **Consistencia entre áreas.** Cada área es un microservicio: no hay transacción compartida. Suspender, reactivar, revocar y concluir llegan como eventos asíncronos e idempotentes. La ventana residual del pago se cubre con una consulta previa de estado en el Área 4 (falla cerrado) y la conciliación `PagoPosteriorAlCambioDeEstado`. | Un solo servicio para las Áreas 4 y 5 (transacción única) | **Alto. Confirmado: un microservicio por área.** |
| 6 | **Una sola suspensión `Vigente` por beca.** Se deriva de que solo se suspende desde `Activa`/`Renovada`; los documentos no la enuncian. | — | Bajo |
| 7 | **Plazo de gracia de 5 días** antes de cancelar desembolsos al concluir (HU-58 FA-4): política de `Application`, parametrizable, no invariante de dominio; la gracia aplica **solo si hay desembolsos `Programado`s** en el periodo (verificada mediante `IConsultaDeDesembolsosPendientes`; el escalamiento a Dirección de HU-46 FA-3 vive en el Área 4). | Concluir siempre al fin del periodo sin consultar desembolsos | Medio. **[CONFIRMAR contrato con el Área 4.]** |
| 8 | **Conflicto de interés** verificado en `Application` por `IConflictoDeInteresPort`; el agregado recibe un actor ya autorizado. Depende del registro de conflictos (RF-39, Área 7). | Verificarlo dentro del agregado | Medio |
| 9 | **Mecanismo de intercambio con universidades.** Se modela el automatizado (API simulada en Postman) y se mantiene la vía manual del becario (HU-51) como respaldo. | Solo vía manual | Bajo |
| 10 | **Shared Kernel alineado al código real de `Ascenso.Desembolsos`.** `Dinero` y `PeriodoAcademico` se toman con la misma definición de `Ascenso.Desembolsos.Domain.Comun`. `ComprobanteOtp` en `Desembolsos` exige `Huella` (`Exigir(operacion, actorId, huella)`); `ContextoDeDecision` aún no existe en `Desembolsos` y aquí se mantiene como VO propio del contexto (o alineado al registro de actor/justificación en la UoW). | Duplicar con firmas incompatibles | Medio |
| 11 | **Hora del servidor y zona horaria** fijadas por configuración y accedidas por `IReloj` (ventanas, fechas límite, inicio de pausas). | — | Bajo |
| 12 | **Lista de espera:** `BecaRevocada` propone al siguiente solo si la lista del ciclo de origen sigue vigente; la consume el Área 2 (HU-24). | — | Bajo |
| 13 | **Seguimiento crea y activa la beca** con `OfertaAceptada` y `CompromisoAprobado` (el cual ya incluye `becaId`, `compromisoId`, `becarioId`, `programaId`, `coordinadorId`), y publica `BecaOtorgada` y `BecaActivada` (#14, #16). Como `OfertaAceptada` no trae `universidadId` ni el código string del periodo, se requiere resolverlos (ver D1). | La activación la hace el Área 3 | **Alto. Confirmado en `Ascenso.Programas`; resolver D1.** |
| 14 | **Programa sin compromiso:** `Otorgar` y `Activar` en el mismo manejador. | Esperar un evento de activación | Medio. Confirmar con el Área 3 |
| 15 | **La activación inicial cuenta como el primer periodo cubierto** (una beca de 4 periodos admite 3 renovaciones; técnicamente `PeriodosCubiertos = 1` al activar, propuesta nuestra que el documento no detalla). | Empezar en 0 (4 renovaciones) | Medio. **[CONFIRMAR con el profesor (D10).]** |
| 16 | **Reserva asíncrona de la renovación** (#17). Aprobar con la reserva aún pendiente devuelve "reserva en curso" y reintenta la reserva (HU-57 FA-2). | Reserva por llamada síncrona | Alto |
| 17 | **Emisor de `PeriodoDeReporteAbierto` y `VentanaDeRenovacionAbierta`** (#20): Área 3 o Área 7 (calendario académico, RF-38). **Nota de cruce:** `area-6/15` espera estos eventos desde el Área 5; hay que cerrar quién los origina (D2). | Procesos programados propios en Área 5 | Medio. **[CONFIRMAR en cruce con Áreas 3, 6 y 7 (D2).]** |
| 18 | **Consultas expuestas al Área 4:** `GET /api/seguimiento/becas/{becaId}/estado-para-pagos` (`EstadoParaPagos`, HU-43) y `GET /api/seguimiento/becas/{becaId}` (detalle provisional de respaldo de HU-42, `BecaOtorgadaPortAdapter`). | Solo eventos | Medio |
| 19 | **Rechazo de renovación no concluye de inmediato.** `INV-BEC-09` y `CA-57.2` prevalecen sobre la redacción del flujo de HU-57: rechazar libera la reserva y deja la beca encaminada a `Concluida`, ejecutándose la conclusión al terminar el periodo (HU-58). | Concluir la beca en el instante del rechazo | Medio |

## Puntos abiertos derivados de los changes (`hu51`–`hu61`)

| # | Punto abierto | Change(s) | Con quién confirmar |
|---|---|---|---|
| D1 | Resolver `universidadId` (escuchando `OfertaEmitida` o consultando al Área 3) y traducir `periodoAcademicoId` (`Guid` en `OfertaAceptada`) a código `"AAAA-N"` (`PeriodoAcademico` de Área 7/4). | `hu51` | Área 3 / Área 7 |
| D2 | Emisor y payload definitivos de `PeriodoDeReporteAbierto` (fecha límite) y `VentanaDeRenovacionAbierta` (y alinear `area-6/15`, que los espera desde Área 5). | `hu51`, `hu56` | Área 3 / Área 6 / Área 7 |
| D3 | Fuente y contrato HTTP de la fecha de fin de periodo ("al terminar el periodo") en `Ascenso.Calendario` (`IConsultaDePeriodos`). | `hu52`, `hu58` | Área 7 |
| D4 | Origen de la consecuencia por reporte no entregado (`PlazosDelPrograma` en Área 3 hoy solo tiene `DiasParaReporteAcademico`, sin consecuencia). | `hu53` | Área 3 / Profesor |
| D5 | `GET /api/programas/{id}/configuracion` ya existe en Área 3, pero exige `RequiereCoordinador2FA` y no trae `DuracionEnPeriodos` ni costo siguiente: acordar política `Integracion` (o endpoint interno) y cómo obtener el monto de renovación. | `hu54`, `hu56`, `hu58`, `hu59` | Área 3 |
| D6 | Alinear si la reserva/liberación de renovación usa eventos (`RenovacionSolicitada`/`RenovacionRechazada` + `PresupuestoReservado`/`ReservaDePresupuestoRechazada` con `renovacionId` como `origenId`) o el endpoint HTTP `POST /api/programas/{id}/reservas`. | `hu56`, `hu57` | Área 3 |
| D7 | Contrato definitivo del servicio OTP (`api/identidad/otp/emitir` y `validar` con `huella` propuestos por Área 4) y claims `becarioId`, `personaId` en Keycloak. | `hu55`, todas | Área 4 / Área 7 |
| D8 | Contrato de consulta de la bitácora consolidada en `Ascenso.Auditoria` (`IFuenteDeLineaDeTiempo`). | `hu61` | Área 6 |
| D9 | Fecha de revisión por defecto de una suspensión por incumplimiento (`hu55`); si un reporte certificado de universidad sin condiciones propias del programa se considera "completo" para evaluar o espera confirmación (`hu52`). | `hu52`, `hu55` | Profesor |
| D10 | Confirmar que la activación inicial cuenta como el primer periodo cubierto (`PeriodosCubiertos = 1`, Decisión 15). | `hu51` | Profesor |