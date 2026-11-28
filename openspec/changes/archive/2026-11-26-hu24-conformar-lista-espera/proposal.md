# Proposal: HU-24 Conformar y usar la lista de espera

- **Área:** 2 – Evaluación y Comité · **RF principales:** RF-10 y RF-16 · **Prioridad:** Debe tener
- **Actor principal:** Coordinador de programa · **Secundarios:** Sistema (conforma y propone), Postulante (notificado)
- **Reglas:** RN-10, RN-09, RN-03 · **Decisión de diseño:** D-06
- **Depende de:** HU-20 (emisión del ranking) y HU-23 (resolución de empates y casos límite)
- **Microservicio principal:** `Ascenso.Evaluacion`

## Why

Al emitirse el ranking definitivo del ciclo, las postulaciones elegibles que quedaron debajo de la línea de corte deben conformar una lista de espera ordenada y vigente sin cambiar su estado `En evaluación`, notificando a cada postulante su posición y fecha de vigencia. Además, cuando se libera cupo y presupuesto por una oferta rechazada/expirada o una beca revocada (Áreas 3/4), el Coordinador necesita recibir automáticamente la propuesta de la primera postulación de la lista cuyo monto quepa, sin autoasignación de becas (`D-06`), manteniendo trazabilidad completa desde la liberación hasta la nueva oferta.

## What Changes

- Incorporar el agregado **`ListaDeEspera`** (con la entidad interna `EntradaDeListaDeEspera` en estados `EnEspera`, `Propuesta` y `Llamada`) identificado por `CicloId`.
- Conformar atómicamente la `ListaDeEspera` dentro de la misma transacción de `EmitirRanking` con todas las postulaciones elegibles bajo la línea de corte (`ParaListaDeEspera`) en posiciones `1, 2, 3…`, registrando **`ListaDeEsperaConformada`** en bitácora y outbox (con entradas, posiciones y fecha de vigencia para notificar a cada postulante en `CA-24.6`), sin alterar su estado `En evaluación`.
- Habilitar la consulta **`GET /lista-de-espera`** para el Coordinador responsable del programa (`FA-4`), mostrando posición, postulante, puntaje consolidado, monto estimado, estado y fecha de vigencia.
- Implementar manejadores idempotentes y endpoints HTTP de integración protegidos (`/api/evaluacion/integracion/eventos/...`) para consumir:
  - Liberación de cupo (`OfertaRechazada`, `OfertaExpirada`, `BecaRevocada`) → `ProponerSiguienteAlLiberarseCupo`: propone la primera entrada `EnEspera` cuyo monto quepa en el presupuesto liberado (`PostulanteDeListaDeEsperaPropuesto`), o maneja `FA-1` (lista vacía → `CupoReintegradoPorListaVacia`), `FA-2` (ninguna cabe → `PresupuestoLiberadoInsuficienteParaListaDeEspera`) y `FA-3` (lista vencida o cerrada → sin propuesta), respetando `D-06` y `FA-5` (nunca emite oferta ni salta al siguiente sin acción del Coordinador).
  - Emisión de oferta (`OfertaEmitida`) → `RetirarDeListaDeEsperaAlEmitirOferta`: pasa la entrada a `Llamada` (paso 7) conservando el orden relativo de las demás.
- Persistir `ListaDeEspera` y `EntradaDeListaDeEspera` con migración EF Core aditiva (`Hu24ListaDeEspera`), serialización `FOR UPDATE` sobre el ciclo e idempotencia por `EventoId` en `eventos_procesados`.

**Fuera de alcance:** cierre automático por vencimiento de vigencia (HU-25); emisión de cartas u ofertas de beca (Área 3); implementación de `Ascenso.Comunicaciones` (Área 6 / HU-62); modificación de los servicios de Área 1, Área 3 o Área 4; pantallas Next.js.

## Capabilities

### New Capabilities

Ninguna.

### Modified Capabilities

- `evaluacion`: incorpora la conformación atómica de `ListaDeEspera` al emitir el ranking, la consulta de la lista de espera por el Coordinador, la propuesta idempotente y concurrente de la siguiente postulación al liberarse cupo y presupuesto (`CA-24.3`–`CA-24.5`, `FA-1`–`FA-5`), el retiro al emitirse la oferta (`OfertaEmitida`) y los registros en bitácora/outbox correspondientes.

## Impact

- **Trazabilidad:**
  - RF-10 (gestión de lista de espera), RF-16 (reasignación por cupo liberado), RF-29 y RF-31 (notificaciones por outbox al postulante y al Coordinador), RF-35 (bitácora inmutable), RF-37 (acceso por tipo de usuario y segundo factor).
  - HU-24: CA-24.1 a CA-24.6 y FA-1 a FA-5.
  - Reglas RN-10, RN-09, RN-03, decisión `D-06`, relación con `RD-85`, `RD-86` y nuevas **`RD-102` a `RD-107`**.
  - RNF de trazabilidad permanente, consistencia bajo concurrencia, procesamiento en segundo plano y seguridad JWT/2FA.
- **Microservicios:**
  - `Ascenso.Evaluacion` (**modificado**): nuevo agregado `ListaDeEspera`, eventos de dominio, actualización en `EmitirRanking`, consulta `ObtenerListaDeEspera`, comandos de integración (`ProponerSiguienteAlLiberarseCupo`, `RetirarDeListaDeEsperaAlEmitirOferta`), controladores `ListaDeEsperaController` e `IntegracionEventosController`, política `IntegracionDeEventos`, repositorios/lectura EF Core y migración aditiva `Hu24ListaDeEspera`.
  - `Ascenso.Comunicaciones` (Área 6, **sin cambios de código**): contratos publicados por outbox y documentados en `docs/ddd/area-6/15-eventos-de-dominio.md`.
  - Postulaciones (Área 1), Otorgamiento (Área 3) y Desembolsos (Área 4): **sin cambios de código**; el estado de la postulación sigue `En evaluación` hasta que Área 3 emite su oferta (`CA-24.2`).
- **Compatibilidad:** no hay cambios **BREAKING**. La migración crea dos tablas nuevas aditivas (`lista_de_espera` y `entrada_de_lista_de_espera`). `EmitirRanking` conserva la ruta y el DTO `RankingEmitidoDto` existentes.
- **Documentación de referencia:** `openspec/specs/evaluacion/spec.md`; `docs/ddd/area-2/10-agregado-lista-de-espera.md`, `12-servicios-fabricas-y-repositorios.md`, `13-eventos-de-dominio.md`, `14-casos-de-uso.md`, `15-consistencia-y-concurrencia.md`, `16-trazabilidad-reglas.md` y `18-decisiones-y-supuestos.md`; `docs/ddd/area-6/15-eventos-de-dominio.md`.
