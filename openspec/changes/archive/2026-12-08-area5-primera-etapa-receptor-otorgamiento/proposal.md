# Proposal: Área 5 · Primera etapa: servicio base y receptor de otorgamiento

## Why

El DDD del Área 5 (`docs/ddd/area-5/`) describe la arquitectura objetivo de **Gestión de la Beca** (`Ascenso.GestionDeBecas`), donde los flujos de otorgamiento (HU-34 a HU-39) viven junto al seguimiento académico y al ciclo de vida legal de la beca. Sin embargo, trasladar Otorgamiento desde Programas (Área 3) antes de validar la integración básica introduce riesgo innecesario.

Para ejecutar la reestructuración en dos etapas seguras acordadas con el Área 3:
- **Primera etapa (este change):** Programas mantiene temporalmente Otorgamiento y publica `OfertaAceptada` y `CompromisoAprobado` con el mismo `becaId` bajo un contrato explícito acordado. Gestión de la Beca arranca su microservicio base con el receptor de eventos: crea la beca en estado `Otorgada` al recibir `OfertaAceptada` y la activa (`Activa`) al recibir `CompromisoAprobado`, o de inmediato si el programa no exige compromiso. Ambos casos se verifican de punta a punta en Docker Compose junto a Programas.
- **Segunda etapa (change posterior):** Una vez probada esta integración en Compose, se ejecuta el traslado de Otorgamiento desde Programas hacia Gestión de la Beca.

## What Changes

- Se crea el microservicio base `src/GestionDeBecas/Ascenso.GestionDeBecas.sln` con arquitectura hexagonal (Domain, Application, Infrastructure, Api y suites de pruebas), persistencia PostgreSQL con EF Core, bitácora inmutable, outbox con Hangfire, `SobreDeEvento` y pruebas de arquitectura.
- Se implementa el agregado `Beca` con su máquina de estados completa (`Otorgada`, `Activa`, `Renovada`, `Suspendida`, `Concluida`, `Revocada`), control de `VersionDeEstado`, y sus operaciones iniciales `Otorgar` y `Activar` (contando la activación inicial como primer periodo cubierto).
- Se acuerda y formaliza el contrato de integración de primera etapa con Programas (Área 3) para `OfertaAceptada` y `CompromisoAprobado` compartiendo el mismo `becaId`.
- Se implementa el receptor HTTP de eventos (`POST /internos/eventos`) con deduplicación idempotente (`eventos_procesados`):
  - Al recibir `OfertaAceptada`, crea la beca `Otorgada` con el `becaId` del evento (unicidad por `ofertaId`), publica `BecaOtorgada` y, si el programa no exige compromiso, la activa de inmediato publicando también `BecaActivada`.
  - Al recibir `CompromisoAprobado`, activa la beca `Otorgada` por `becaId` y publica `BecaActivada` (idempotente si ya está `Activa`; reintenta si la beca aún no existe por entrega fuera de orden).
- Se exponen las consultas de lectura de estado de la beca para Desembolsos (Área 4) preservando las rutas vigentes durante la transición.
- Se integra `GestionDeBecas` en `docker-compose.yml` (puerto `5005`) para probar junto a `Programas` los dos casos de otorgamiento y activación.

## Capabilities

### New Capabilities

- `seguimiento`: ciclo de vida de la beca, seguimiento académico, permanencia, renovación, pausa y línea de tiempo (Área 5). Este change inicial establece el servicio base, el nacimiento y activación de la beca desde eventos de Programas, la bitácora inmutable con outbox y la consulta de estado para pagos; HU-51 a HU-61 ampliarán esta misma capability.

### Modified Capabilities

(ninguna)

## Impact

- **Trazabilidad:** RN-03, RN-19, RN-26, RD-15, RD-16 · INV-BEC-01, 02, 12, 13, 14 · Decisiones 13, 14, 15 y 18 (`docs/ddd/area-5/15-decisiones-y-supuestos.md`).
- **Microservicios:**
  - `Ascenso.GestionDeBecas` (Área 5, nuevo): aloja el agregado `Beca`, el receptor de eventos, la bitácora, el outbox y las lecturas de estado para pagos.
  - `Ascenso.Programas` (Área 3): conserva Otorgamiento durante la primera etapa y garantiza la emisión de `OfertaAceptada` y `CompromisoAprobado` con el contrato acordado y el mismo `becaId` hacia `EVENTOS_DESTINOS`.
  - `Ascenso.Desembolsos` (Área 4): consume `BecaOtorgada` y `BecaActivada` y consulta `estado-para-pagos` y el detalle de la beca.
  - Identidad (Área 7 / Keycloak): autenticación JWT y rol/política `Integracion`.
- **Infraestructura local:** `docker-compose.yml`, `.env.example` y base `ascenso_seguimiento` en `deploy/postgres/init.sql`.
- **Fuera de alcance en este change:** traslado de Otorgamiento (HU-34 a HU-39) desde Programas, comandos directos de HU-45 a HU-48, seguimiento académico (HU-51 a HU-61) y pantallas de Next.js.
- **Documentación de referencia:** `docs/ddd/area-5/` (`01`, `03`, `06`, `08`, `10`, `12`, `14`, `15`), `docs/acuerdos/base-comun-docker-compose.md`.
