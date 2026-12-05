# Proposal

## Why

Cuando vence la fecha de vigencia de la lista de espera fijada al emitir el ranking, las postulaciones que siguen esperando un cupo permanecen abiertas indefinidamente en el ciclo si no existe un cierre automático. Incorporar **HU-25: Cerrar la lista de espera y pasar a Rechazada** garantiza que el proceso programado cierre la lista vencida, publique el rechazo con su motivo oficial para que Área 1 cierre sus estados finales (`RN-26`) y notifique a postulantes y al Coordinador de programa con trazabilidad completa en bitácora (`RN-03`).

## What Changes

- **Cierre automático de lista de espera vencida (HU-25, RF-10, RF-26):**
  - Nuevo método `ListaDeEspera.Cerrar(DateTimeOffset ahora)` en el agregado `ListaDeEspera` que marca la lista como cerrada (`EstaCerrada = true`, `CerradaEn = ahora`), pasa las entradas pendientes (`EnEspera` y `Propuesta`) a un nuevo estado `Rechazada` sin tocar las ya `Llamada` (`FA-2`, `CA-25.3`), y es idempotente si la lista ya estaba cerrada (`FA-3`).
  - Ajuste de frontera en `VigenciaDeListaDeEspera.Vencio(DateOnly hoy)` de `hoy > Hasta` a `hoy >= Hasta` (`RD-105` actualizada), alineando HU-24 (`ProponerSiguiente`, `ObtenerListaDeEspera`) y HU-25 (`Cerrar`) con `CA-25.1` ("cuando llega esa fecha") y el glosario oficial (`02-lenguaje-ubicuo.md`).
  - Evolución retrocompatible del evento de dominio/integración `PostulacionRechazada` (compartido con HU-20 para preservar un nombre único en `SerializadorDeEventos`): `PuntajeMinimo` pasa a opcional (`decimal?`) y se añade `Motivo` con valor por defecto para mensajes previos de HU-20 y valor literal `"No otorgada por falta de cupo o presupuesto"` para HU-25 (`RD-109`).
  - Nuevo evento de dominio/integración `ListaDeEsperaCerrada` con resumen del cierre y cantidad de postulaciones rechazadas para auditoría y notificación al Coordinador (`RD-108`).
  - Nuevo comando por ciclo `CerrarListaDeEsperaVencida` (con bloqueo `FOR UPDATE` sobre `CicloDeEvaluacion` e idempotencia ante reintentos/interrupciones) y trabajo recurrente de Hangfire `TrabajoCerrarListasDeEsperaVencidas` ejecutado como actor `Sistema` (`RD-110`, `RD-111`), sin endpoint HTTP nuevo.
  - Consulta `ObtenerListaDeEspera` / `ListaDeEsperaDto` (`GET /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/lista-de-espera`) ampliada de forma aditiva con la lista `Rechazadas` separada de `Entradas` (pendientes) y `Llamadas` (`RD-112`).

## Capabilities

### New Capabilities
- *(Ninguna: amplía la capacidad existente `evaluacion` del Área 2).*

### Modified Capabilities
- `evaluacion`: ajusta la frontera de vencimiento en `Casos alternos de lista vacía, monto insuficiente y lista vencida` (`hoy >= Vigencia.Hasta`, `RD-105`) y agrega los requisitos y criterios de aceptación de **HU-25** (`CA-25.1` a `CA-25.5`, `FA-1` a `FA-3`, `RN-03`, `RN-26`, `RF-10`, `RF-26`, `RF-29`, `RF-31`, `RF-35`, `RD-108` a `RD-112`).

## Impact

- **Microservicio afectado:** `Ascenso.Evaluacion` (`Domain`, `Application`, `Infrastructure` / Hangfire y repositorio de `ListaDeEspera`). No requiere nueva migración de PostgreSQL (`esta_cerrada`, `cerrada_en`, `estado varchar(20)` e índice `(esta_cerrada, vigencia_hasta)` ya existen desde HU-24).
- **Contratos de integración por outbox (Área 6 y Área 1):**
  - **Área 1 (`Postulación`):** consume `PostulacionRechazada` (`Motivo = "No otorgada por falta de cupo o presupuesto"`) para transicionar cada postulación `En evaluación` a `Rechazada` respetando `RN-26` (Evaluación no escribe en Postulación).
  - **Área 6 (`Comunicaciones` y `Auditoría`):** consume `PostulacionRechazada` (correo al postulante con el resultado y el motivo, `CA-25.2`), `ListaDeEsperaCerrada` (aviso al Coordinador con cantidad de rechazadas) y consolida la bitácora del servicio (`ActorId/ActorRol = Sistema`).
- **Trazabilidad PRD:** cubre **RF-10** (lista de espera y cierre), **RF-26** (tareas programadas con Hangfire), **RF-29 / RF-31** (notificaciones diferidas por outbox), **RF-35** (bitácora inmutable), **RN-03** (trazabilidad) y **RN-26** (regla de estados entre contextos).
