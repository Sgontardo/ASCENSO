# Proposal: HU-23 Resolver empates y casos límite en la línea de corte

- **Área:** 2 – Evaluación y Comité · **RF principal:** RF-10 · **Prioridad:** Debe tener
- **Actor principal:** Coordinador de programa o Jefatura del comité
- **Reglas:** RN-09, RN-10, RN-02, RN-03
- **Depende de:** HU-14, HU-18, HU-19 y HU-20
- **Microservicio principal:** `Ascenso.Evaluacion`

## Why

La consolidación ya detecta y marca casos límite en la línea de corte —empates (`Empate`) y presupuestos insuficientes (`PresupuestoInsuficiente`)— y bloquea la emisión del ranking mientras haya un empate sin resolver, pero el Coordinador de programa y la Jefatura del comité aún no cuentan con consultas ni comandos para decidir quién ocupa los últimos cupos con justificación trazable, validando cupo, presupuesto restante y conflictos de interés del decisor.

## What Changes

- Habilitar la consulta del caso límite para el **Coordinador responsable** o la **Jefatura activa del comité** (`JefaturaId` designada en HU-14):
  - Para `Empate`, mostrar las `M` postulaciones empatadas con su puntaje consolidado, evaluaciones con comentarios, monto estimado y los `N` cupos en disputa (`M > N`).
  - Para `PresupuestoInsuficiente` (FA-1), mostrar la postulación que no cabe, el presupuesto restante y las siguientes del ranking cuyo monto sí cabe.
- Permitir **resolver el empate** seleccionando exactamente `N` postulaciones involucradas con una justificación no vacía por cada una (mensaje `"Es obligatorio justificar la decisión final"` si falta), validando que quepan en el presupuesto restante, y ubicando las seleccionadas dentro del corte y las no seleccionadas al inicio de la lista de espera en el orden que indique el decisor.
- Permitir **resolver el caso por presupuesto insuficiente** dejando el cupo sin asignar (con justificación obligatoria) o seleccionando una o más postulaciones posteriores de la lista de espera que sí quepan en cupo y presupuesto restantes (con justificación por cada una), dejando primero en la lista de espera a la postulación que no cupo.
- Verificar en el servidor la autorización por JWT/2FA (`amr: otp`) de **Coordinador responsable** o **Jefatura activa del comité** (negando el acceso a miembros sin jefatura, CA-23.5) y rechazar la decisión si el decisor tiene conflicto de interés con algún postulante involucrado para que decida el otro rol (FA-4).
- Marcar el caso límite como resuelto en el ranking `Preliminar`, recalcular `LineaDeCorte`, renumerar las posiciones y registrar `CasoLimiteResuelto` en la bitácora inmutable (con tipo de caso, decisor, rol, postulaciones involucradas, seleccionadas y justificaciones) sin emitir notificaciones.

**Fuera de alcance:** pantallas Next.js; conformación y gestión de la lista de espera posterior a la emisión (HU-24 y HU-25); emisión de ofertas (Área 3); implementación de notificaciones (HU-23 especifica explícitamente «Notificación: ninguna»); modificación de evaluaciones Enviadas o del estado `En evaluación` de las postulaciones.

## Capabilities

### New Capabilities

Ninguna.

### Modified Capabilities

- `evaluacion`: incorpora la consulta de casos límite y los comandos para resolver `Empate` y `PresupuestoInsuficiente`, amplía el acceso de lectura del ranking Preliminar a la Jefatura activa del comité, valida conflictos del decisor según su rol y registra `CasoLimiteResuelto` en la bitácora inmutable.

## Impact

- **Trazabilidad:**
  - RF-10 (resolución de empates y casos límite en la línea de corte), RF-35 (bitácora inmutable) y RF-37 (acceso por tipo de usuario y segundo factor).
  - HU-23: CA-23.1 a CA-23.6 y FA-1 a FA-5.
  - Reglas RN-09, RN-10, RN-02, RN-03; relación con RD-83, RD-84, RD-86 y las nuevas **RD-96 a RD-101**.
  - RNF de trazabilidad permanente, confidencialidad, seguridad con JWT/2FA y consistencia bajo concurrencia.
- **Microservicios:**
  - `Ascenso.Evaluacion` (**modificado**): ajuste en `PoliticaDeLineaDeCorte`, nuevo método `Ranking.ResolverCasoLimite`, evento `CasoLimiteResuelto`, política de autorización `CoordinadorOJefaturaDelComite`, consulta y comando CQRS, adaptador EF Core / migración aditiva sobre `evaluacion.caso_limite`, y endpoints en `RankingController`.
  - `Ascenso.Comunicaciones`, Postulaciones (Área 1), Programas y Fondos (Área 3) e Identidad y Acceso (Área 7): **sin cambios de código** (se reutilizan los puertos `IConflictosDelCoordinador` y `IEvaluacionRepository.MiembrosConConflictoCon`).
- **Compatibilidad:** no hay cambios **BREAKING**. La migración añade columnas nullable sobre `evaluacion.caso_limite`. Se amplía el acceso de lectura de `GET /ranking` a la Jefatura activa del comité manteniendo las rutas de consolidación, emisión y discrepancias exclusivas del Coordinador responsable.
- **Documentación de referencia:** `openspec/specs/evaluacion/spec.md`; `docs/ddd/area-2/09-agregado-ranking.md`, `11-value-objects.md`, `13-eventos-de-dominio.md`, `14-casos-de-uso.md`, `15-consistencia-y-concurrencia.md`, `16-trazabilidad-reglas.md` y `18-decisiones-y-supuestos.md`.
