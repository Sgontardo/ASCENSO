# Proposal: HU-20 Consolidar las puntuaciones y emitir el ranking

## Why

Con la HU-19 completada, el periodo de revisión del ciclo puede cerrarse garantizando que cada postulación En evaluación tiene sus evaluaciones independientes Enviadas (RN-07). Sin embargo, el Coordinador todavía no puede consolidar esos puntajes, detectar discrepancias, ubicar la línea de corte por cupo y presupuesto del programa ni emitir el ranking definitivo para habilitar el otorgamiento (Área 3), la lista de espera (HU-24) y la notificación de rechazo por puntaje mínimo (RF-29). RF-09 exige calcular el puntaje consolidado, ordenar de mayor a menor, aplicar cupo y presupuesto disponibles e impedir la emisión mientras existan discrepancias o empates en la línea de corte sin resolver.

## What Changes

- **Value Object `Dinero`** en `Ascenso.Evaluacion.Domain.Comun`: alineado con la decisión `D-A3-11` del Área 3 (moneda única de la Fundación, `decimal` no-negativo con máximo 2 decimales y `MidpointRounding.AwayFromZero`, RD-80).
- **Consolidación y ranking preliminar (`POST .../ranking/consolidacion`):**
  - Exige el periodo de revisión **Cerrado** (FA-1).
  - Calcula el puntaje consolidado de cada postulación En evaluación (promedio simple de sus evaluaciones Enviadas, excluyendo Anuladas, redondeado a 2 decimales `AwayFromZero`; CA-20.1, RD-07, RD-81).
  - Detecta discrepancias cuando `máx − mín > umbral` de la rúbrica (HU-21 integrada en consolidación) y registra `DiscrepanciaDetectada`.
  - Ordena de mayor a menor puntaje consolidado (CA-20.2), con desempate determinístico por fecha de recepción `RecibidaEn` fuera del corte (decisión 12, RD-83).
  - Separa y marca primero las postulaciones bajo el `PuntajeMinimoDeAprobacion` de la rúbrica, si existe (CA-20.6, RD-08, RD-82), de modo que nunca consumen cupo ni presupuesto.
  - Consulta al Área 3 vía ACL `ICondicionesDelPrograma` el cupo del ciclo, el presupuesto disponible y el monto estimado de cada postulación, y guarda un snapshot inmutable en cada posición.
  - Recorre las postulaciones elegibles acumulando cupo y monto estimado para ubicar la `LineaDeCorte` (CA-20.3, CA-20.4), detectando:
    - **FA-3 (`Empate`):** 2 o más postulaciones con el mismo puntaje compitiendo por los últimos cupos o por el presupuesto restante (bloquea la emisión).
    - **FA-4 (`PresupuestoInsuficiente`):** queda cupo pero la siguiente postulación no cabe en el presupuesto restante (caso límite informativo/opcional para HU-23, RD-84).
    - **FA-5 (`SinCupoNiPresupuesto`):** cupo 0 o presupuesto 0 → línea de corte en 0 con alerta.
  - Guarda el agregado `Ranking` (identidad `CicloId`, 1:1 con el ciclo) como `Preliminar` y registra `RankingConsolidado`. Si ya existe en `Preliminar`, lo recalcula (FA-6, RD-85); si está `Emitido`, lo rechaza (CA-20.7).
- **Consulta del ranking (`GET .../ranking`):** muestra estado (`Preliminar`/`Emitido`), posiciones con puntaje consolidado, discrepancia, monto estimado, ubicación respecto al corte, casos límite, alertas, cupo y presupuesto restantes y si puede emitirse.
- **Emisión del ranking (`POST .../ranking/emision`):**
  - Recibe la `VigenciaListaDeEspera` (fecha futura, RD-85).
  - Bloquea si hay discrepancias sin resolver (CA-20.5, FA-2) o empates en la línea de corte sin resolver (FA-3).
  - Cambia el estado a `Emitido` (definitivo e inmutable, CA-20.7), registra `RankingEmitido` (con seleccionadas, lista de espera, rechazadas, línea de corte, cupo y presupuesto usados y vigencia) y un `PostulacionRechazada` por cada postulación bajo el puntaje mínimo (CA-20.6, RF-29).

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `evaluacion`: se agregan los requisitos de consolidación de puntuaciones, detección de discrepancias y casos límite en la línea de corte, recálculo preliminar, emisión definitiva del ranking, integración ACL con Área 3, concurrencia, bitácora y acceso del Coordinador. Los requisitos de las HU-14 a HU-19 no cambian.

## Impact

- **Trazabilidad:**
  - RF-09 (consolidación y ranking), RF-10 (lista de espera habilitada al emitir), RF-29 (notificación de rechazo por puntaje mínimo), RF-35 (bitácora) y RF-37 (acceso por tipo de usuario).
  - HU-20: CA-20.1 a CA-20.7 y FA-1 a FA-6.
  - Reglas RN-09, RN-10, RD-07, RD-08, RN-03. Reglas implícitas nuevas: RD-80 a RD-86.
- **Microservicios:**
  - `Ascenso.Evaluacion` (**modificado**):
    - `Dinero` en `Domain/Comun`, `Discrepancia` en `Domain/Evaluaciones` (o `Comun`), y agregado `Ranking` + entidades internas (`PosicionEnRanking`, `CasoLimite`) + servicios de dominio (`ServicioDeConsolidacion`, `PoliticaDeLineaDeCorte`) en `Domain/Rankings`.
    - Puertos `IRankingRepository`, `ICondicionesDelPrograma` (ACL hacia Área 3, HTTP + simulado solo en Development/pruebas) y `ILecturaDeRanking`.
    - Casos de uso `ConsolidarEvaluaciones`, `EmitirRanking` y `ObtenerRanking`.
    - `RankingController` en `/api/evaluacion/programas/{programaId}/ciclos/{cicloId}/ranking`.
    - Migración `Hu20RankingYConsolidacion` (tablas `ranking`, `posicion_en_ranking`, `caso_limite`).
  - Programas y Fondos (Área 3): consultado vía ACL `ICondicionesDelPrograma` (`AREA3_PROGRAMAS_URL`); recibe `RankingEmitido` vía outbox para iniciar el otorgamiento (la reserva real del presupuesto ocurre allí).
  - Postulaciones (Área 1) y Comunicaciones/Auditoría (Área 6): reciben `RankingEmitido` y `PostulacionRechazada` vía outbox.
- **Documentación de referencia:** `docs/ddd/area-2/09-agregado-ranking.md`, `11-value-objects.md`, `12-servicios-fabricas-y-repositorios.md`, `13-eventos-de-dominio.md`, `15-consistencia-y-concurrencia.md`, `16-trazabilidad-reglas.md` y `18-decisiones-y-supuestos.md`.
