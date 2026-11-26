# Proposal: HU-22 Resolver una discrepancia

- **Área:** 2 – Evaluación y Comité · **RF principal:** RF-09 · **Prioridad:** Debe tener
- **Actor principal:** Coordinador de programa · **Secundario:** Miembro del comité evaluador
- **Reglas:** RN-02, RN-03 y RN-09
- **Depende de:** HU-14, HU-17, HU-18, HU-19, HU-20 y HU-21
- **Microservicio principal:** `Ascenso.Evaluacion`

## Why

La consolidación ya detecta postulaciones **En discrepancia** y bloquea la emisión del ranking, pero el Coordinador no dispone de ninguna vía válida para resolverlas. RF-09 y RN-09 impiden emitir mientras esa marca persista; hace falta resolverla mediante una evaluación adicional independiente o una decisión justificada, sin alterar evaluaciones Enviadas ni permitir que el Coordinador decida cuando tiene conflicto con el postulante.

## What Changes

- Incorporar la consulta de la discrepancia para el Coordinador responsable: evaluaciones Enviadas con sus evaluadores, puntuaciones, comentarios y puntajes, la discrepancia y las acciones de resolución disponibles.
- Permitir **pedir una evaluación adicional** a un miembro activo del comité que no haya evaluado la postulación ni tenga conflicto, con una fecha límite futura propia. La evaluación nace **Asignada**, registra `EvaluacionAdicionalSolicitada` y publica el aviso al miembro mediante el outbox; no reabre el periodo de revisión ni cambia su fecha límite.
- Como excepción acotada a esa evaluación adicional, permitir la declaración de conflicto, el borrador y el envío con el periodo **Cerrado** únicamente hasta su fecha límite. El evaluador adicional nunca recibe puntuaciones, comentarios ni puntajes de las evaluaciones anteriores, tampoco por la consulta de puntuaciones cruzadas.
- Al enviarse la evaluación adicional, confirmar en una sola transacción su estado **Enviada**, el nuevo consolidado con todas las evaluaciones Enviadas (85,00, 60,00 y 70,00 → **71,67**), el ranking **Preliminar** recalculado y `DiscrepanciaResuelta` con forma `EvaluacionAdicional`. La resolución quita la marca en ese momento; una consolidación posterior vuelve a evaluarla conforme a HU-21 FA-3.
- Permitir **confirmar el puntaje consolidado** con una justificación no vacía, sin cambiar el consolidado ni las evaluaciones, y registrar `DiscrepanciaResuelta` con forma `DecisionJustificada` y la justificación. Los recálculos posteriores conservan esta decisión.
- Rechazar la confirmación sin justificación, toda resolución cuando la postulación no está En discrepancia, el ranking no está Preliminar o el Coordinador tiene conflicto con el postulante, y cualquier intento de modificar, excluir o descartar evaluaciones ya Enviadas.
- Si no hay miembros elegibles para la adicional, ofrecer únicamente la decisión justificada o incorporar un miembro mediante HU-14. Si la adicional vence sin enviarse, alertar al Coordinador con un proceso Hangfire, conservar la marca y mantener bloqueada la emisión; el Coordinador puede pedir otra adicional o confirmar el puntaje.
- Garantizar autorización JWT de Keycloak, rol y 2FA en cada endpoint, alcance del Coordinador responsable, verificación de conflictos, bitácora inmutable y serialización por ciclo frente a solicitudes, envíos, recálculos y emisiones concurrentes.

**Fuera de alcance:** pantallas de Next.js; implementación o modificación de `Ascenso.Comunicaciones`, Identidad y Acceso, Postulaciones o Programas y Fondos; edición o anulación de evaluaciones Enviadas; delegación de la decisión a un `ResponsableAlterno` (HU-79); resolución de casos límite (HU-23) y emisión de ofertas. Los contratos externos se consumen mediante puertos y eventos existentes o aditivos.

## Capabilities

### New Capabilities

Ninguna.

### Modified Capabilities

- `evaluacion`: agrega las dos formas de resolución de discrepancias, la evaluación adicional como excepción al cierre de revisión, su fecha límite y alerta de vencimiento, la ceguera del evaluador adicional, la protección de evaluaciones Enviadas y la bitácora, notificación, autorización y concurrencia de estas operaciones. Modifica las reglas de cierre de revisión y visibilidad cruzada solo para exceptuar a las evaluaciones adicionales.

## Impact

- **Trazabilidad:**
  - RF-09 (consolidación, discrepancias y ranking); RF-26 (proceso programado de vencimiento); RF-29 y RF-31 (avisos al Coordinador y al miembro); RF-35 (bitácora) y RF-37 (acceso por tipo de usuario).
  - HU-22: CA-22.1 a CA-22.5 y FA-1 a FA-5.
  - Reglas RN-02, RN-03 y RN-09; relación con RD-50 a RD-52, RD-68, RD-75, RD-85 a RD-88 y RD-90. Las reglas implícitas nuevas se identificarán en `design.md` y `docs/ddd/area-2/`.
  - RNF de trazabilidad permanente, confidencialidad y protección de datos, seguridad con JWT/2FA, consistencia bajo concurrencia y procesamiento en segundo plano.
- **Microservicios:**
  - `Ascenso.Evaluacion` (**modificado**): agregados `Evaluacion` y `Ranking`, `PoliticaDeVisibilidad`, comandos y consultas CQRS de discrepancias, puertos de conflictos del Coordinador y de vencimiento, adaptadores EF Core/PostgreSQL, endpoints y proceso Hangfire. Requiere una migración aditiva para los datos propios de evaluaciones adicionales.
  - `Ascenso.Comunicaciones` (**sin cambios de código en este change**): recibe por outbox `EvaluacionAdicionalSolicitada`, `DiscrepanciaResuelta` y el aviso de vencimiento; la entrega por canales corresponde al Área 6.
  - Identidad y Acceso (Área 7, **integración sin cambios de código**): Evaluación consulta mediante un puerto los conflictos del Coordinador con el postulante.
  - Postulaciones (Área 1) y Programas y Fondos (Área 3, **sin cambios**): se reutilizan sus puertos al recalcular el ranking; ninguno cambia estados ni configuración.
- **Compatibilidad:** no hay cambios **BREAKING**. Se agregan endpoints, eventos y columnas de forma aditiva; las evaluaciones ordinarias conservan las reglas de cierre y visibilidad anteriores. La postulación permanece **En evaluación** y el ranking conserva su máquina **Preliminar → Emitido**.
- **Documentación de referencia:** `openspec/specs/evaluacion/spec.md`; `docs/ddd/area-2/08-agregado-evaluacion.md`, `09-agregado-ranking.md`, `11-value-objects.md`, `12-servicios-fabricas-y-repositorios.md`, `13-eventos-de-dominio.md`, `14-casos-de-uso.md`, `15-consistencia-y-concurrencia.md`, `16-trazabilidad-reglas.md` y `18-decisiones-y-supuestos.md`; `docs/ddd/area-6/15-eventos-de-dominio.md` y `docs/ddd/area-7/08-agregado-conflicto-de-interes.md`.
