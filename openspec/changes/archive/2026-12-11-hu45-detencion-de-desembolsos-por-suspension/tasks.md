# Tasks: HU-45 Suspender una beca y detener sus desembolsos

Referencias: `design.md` (decisiones 1 a 5), `docs/ddd/area-4/06-agregado-calendario-de-desembolsos.md`, `docs/ddd/area-5/06-agregado-beca.md`. Pruebas **antes** que el código (TDD).

## 1. Dominio

- [x] 1.1 Escribir las pruebas de `DetenerProgramados`: CA-45.1 (2 Programados → Detenidos con 2 `DesembolsoDetenido`), un Pagado no cambia, sin Programados no genera eventos; implementar y verificar que pasan

## 2. Aplicación

- [x] 2.1 Extender el receptor, adaptador y réplica existentes con el evento real de Gestión de Becas; verificar el sobre HTTP, versión, instante e idempotencia y conservar el contrato vigente de otorgamiento, activación y renovación
- [x] 2.2 Probar duplicados, versión aplicada, predecesor ausente, recuperación de la base existente, beca sin calendario y réplica con suspensionId y datos de suspensión; conectar y probar el conciliador de HU-43 en la misma transacción
- [x] 2.3 Verificar con una prueba de aplicación que CA-45.2 se cumple: la detención no publica ningún evento de presupuesto

## 3. Infraestructura

- [x] 3.1 Agregar los campos de la suspensión en `becas_para_pagos` y la persistencia de eventos con predecesor pendiente y verificar con `dotnet ef database update`
- [x] 3.2 Registrar el consumidor de `BecaSuspendida` en el despachador de entrada (Hangfire, reintentos y `eventos_procesados`)
- [x] 3.3 Verificar con pruebas de integración (Testcontainers) que el evento detiene los desembolsos, que entregado dos veces se procesa una sola vez, que deja su bitácora y que si la bitácora falla no se aplica ningún cambio
- [x] 3.4 Verificar con una prueba de integración que `DesembolsoDetenido` llega al outbox y que la notificación a finanzas solo se publica si el cambio se confirmó

## 4. Lado de `Beca` en `Ascenso.GestionDeBecas` (acuerdo A2)

- [x] 4.1 Implementar y probar Beca.Suspender desde Activa o Renovada, con una sola suspensión vigente, motivo, acción esperada y fecha futura o indefinida; implementar el handler con conflicto de interés, bloqueo, bitácora y publicación de BecaSuspendida por el outbox existente para reutilización en HU-55
- [x] 4.2 Exponer `POST /api/seguimiento/becas/{becaId}/suspender` con autorización `Coordinador` + 2FA y alcance por programa; verificar pruebas de integración (CA-45.1, CA-45.3 a CA-45.5)

## 5. Verificación de la HU

- [x] 5.1 Recorrer los escenarios de `specs/desembolsos/spec.md` y comprobar que cada uno está cubierto por al menos una prueba; verificar con `dotnet test` en verde
- [x] 5.2 Ejecutar `openspec validate hu45-detencion-de-desembolsos-por-suspension --strict` y verificar que pasa

## Cobertura verificada en el bloque D

| Escenario | Evidencia |
| --- | --- |
| CA-45.1, conservación de Pagados y CA-45.2 | `DetenerProgramadosTests` y `Varios_calendarios_concilian_solo_el_pago_posterior_y_no_liberan_presupuesto` |
| Beca sin calendario, duplicados y datos de revisión | `Pendiente_hasta_v2_incluso_tras_reinicio` y `Suspension_deduplica_por_hecho_tipo_y_cuenta` |
| Suspensión anterior a una transición financiera ya aplicada | `La_suspension_v3_no_modifica_una_replica_activa_con_cursor_v4` |
| Predecesor ausente y recuperación tras reiniciar | `Pendiente_sobrevive_al_reinicio_y_se_aplica_una_vez` y `entrega_c1.py` |
| Pago posterior y confirmación concurrente | `Pago_y_suspension_releen_tras_el_bloqueo` en los dos órdenes |
| Bitácora y publicación financiera atómicas | `Fallo_tardio_revierte_todos_los_efectos_y_conserva_el_pendiente` fuerza por separado el fallo de bitácora y el de outbox |
| Avisos, cero detenciones y dos sobres del mismo hecho | `NotificacionesDeHitosTests` y recorrido integrado `avisos_c2.py` aprobado en C2 |
| CA-45.3 a CA-45.5, autorización y límites de la fecha | `BecaSuspenderTests` y `Suspension_directa_verifica_recurso_y_confirma_atomicamente` |

La prueba de v4 representa una reactivación ya confirmada en la réplica. El consumo de una reactivación entregada **antes** de la suspensión y sus efectos por periodo corresponden a HU-47. Ese escenario transversal sigue pendiente de verificación con el consumidor de HU-47.

## Workflow follow-up

- Revisar el código y hacer el merge de `feature/hu45-detencion-de-desembolsos-por-suspension`.
- `openspec archive hu45-detencion-de-desembolsos-por-suspension`.
