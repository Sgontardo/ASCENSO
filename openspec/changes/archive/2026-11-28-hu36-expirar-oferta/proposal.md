# Proposal: HU-36 Expirar la oferta no respondida

- **Área:** 3 – Programas, Fondos y Otorgamiento de Becas · **RF:** RF-15, RF-16 · **Prioridad:** Debe tener
- **Actor principal:** Sistema (proceso programado) · **Secundarios:** Postulante y Coordinador (notificados por el Área 6)
- **Reglas:** RN-05, RN-03, RD-11
- **Depende de:** HU-34 (oferta Emitida con fecha límite), HU-35 (respuestas), HU-33 (liberar)
- **Microservicio:** `src/Programas/Ascenso.Programas.*`

## Why

Una oferta que nadie responde no puede retener para siempre el presupuesto y el cupo del programa: al pasar su fecha límite debe expirar sola para que el cupo pase al siguiente de la lista de espera.

## What Changes

- **Proceso programado** `ExpirarOfertasVencidas` (Hangfire, cada 5 minutos): busca las ofertas que siguen **Emitidas** con la fecha límite vencida (hora del servidor) y, por cada una en su propia transacción, la pasa a **Expirada**, libera su reserva (HU-33 FA-4) y registra `OfertaExpirada` y `PresupuestoLiberado` con el actor Sistema (CA-36.1, CA-36.5).
- **El Área 2** consume `OfertaExpirada` y propone al siguiente de la lista de espera (CA-36.2); el **Área 6** notifica al postulante y al Coordinador.
- **Respuesta a tiempo** (FA-1, CA-36.3): una oferta aceptada o rechazada antes del límite no expira; si la respuesta y el proceso coinciden, gana la que se confirme primero (token de concurrencia de la oferta).
- **Sin duplicados** (FA-3, CA-36.4): el proceso solo toma ofertas que siguen Emitidas y la liberación es idempotente; correrlo dos veces no libera dos veces.

## Capabilities

### Modified Capabilities
- `programas-y-fondos`: expiración automática de ofertas no respondidas.

## Impact

- Dominio: `OfertaDeBeca.Expirar` y `EstaVencida`, evento `OfertaExpirada`.
- Aplicación: servicio `ExpiracionDeOfertas`, `IOfertaRepository.ObtenerIdsEmitidasVencidasAsync`, bitácora.
- Infraestructura: trabajo Hangfire `TrabajoExpirarOfertas` (cada 5 minutos), traducción de integración. Sin cambios de esquema (usa el índice `(estado, fecha_limite_de_respuesta)` de la HU-34).
