# Design: HU-56 Solicitar la renovación de la beca

## Context

Ver `proposal.md` y `specs/seguimiento/spec.md`. `Renovacion` es una entidad interna del agregado `Beca` (`06`).

## Goals / Non-Goals

**Goals:** `Beca.SolicitarRenovacion`, `RegistrarResultadoDeReserva`, ventana por evento, idempotencia y reserva HTTP.
**Non-Goals:** aprobar o rechazar (HU-57); concluir (HU-58); el cálculo del compromiso del programa (Área 3).

## Decisions

El plan adopta HTTP para reservar en Programas. La solicitud persiste con o sin reserva. D6 debe cerrar el momento exacto del primer intento, el reintento y la liberación.

### 1. `Beca.SolicitarRenovacion(periodoSiguiente, ventana, contexto)`
Exige estado `Activa`/`Renovada`, ventana abierta con la hora del servidor (`IReloj`), `PeriodosCubiertos < DuracionEnPeriodos` (la activación inicial cuenta como el primer periodo) y ninguna otra solicitud para el siguiente periodo (INV-BEC-07). La reserva nace `ReservaSolicitada` (INV-BEC-15) y se publica `RenovacionSolicitada`.

### 2. Reserva HTTP a Programas

Usar `POST /api/programas/{id}/reservas` con origen `Renovacion`, `origenId = renovacionId`, monto, periodo y `OperacionId`. Registrar el resultado explícito de forma idempotente. Una respuesta satisfactoria confirma la reserva y un rechazo de presupuesto marca `SinReserva` y advierte al Coordinador. Ante timeout, conservar el resultado pendiente y reconciliar el mismo intento con la misma clave. Si falta el costo, conservar `MontoPendienteDeCalcular` y avisar a Dirección. D6 propone iniciar el intento al registrar la solicitud cuando haya monto.

### 3. Ventana de renovación
El manejador de `VentanaDeRenovacionAbierta` guarda `VentanaDeRenovacion` (programa, periodo, desde, hasta) en `ventanas_de_renovacion`; el emisor (Área 3 o Área 7) queda por confirmar. La solicitud valida contra esa ventana.

### 4. API
| Método y ruta (prefijo objetivo `/api/becas`, sujeto a D13) | Caso de uso | Autorización |
|---|---|---|
| `GET /mi-beca/renovacion` | estado de la ventana, periodo siguiente, monto estimado, periodos restantes, solicitud existente | `Becario` |
| `POST /mi-beca/renovacion` | `SolicitarRenovacion` | `Becario` |

El `becarioId` sale del token. 409 si la solicitud ya existe devuelve la existente.

La API de transición usa `GET` y `POST /api/seguimiento/becas/{becaId}/renovaciones`. Exige el rol `Becario` y coteja el sujeto del JWT con la persona titular de la beca. La lectura devuelve las solicitudes persistidas, el estado de la beca y los periodos restantes. La creación toma la ventana y el monto del contexto registrado por la fuente autorizada, persiste la solicitud y utiliza su identificador para pedir la reserva a Programas. Repetir la solicitud durante el mismo periodo reutiliza su identificador.

La fuente registra el contexto mediante `PUT /internos/renovaciones/{becaId}/contexto`. Se exige un JWT de integración con el identificador de cliente configurado en `GESTION_BECAS_RENOVACIONES_FUENTE_CLIENT_ID`. El contexto versionado contiene el periodo vigente, el siguiente, la ventana, el monto, el promedio mínimo, el coordinador autorizado y la indicación de si hay consecuencias pendientes. Una versión anterior o una versión repetida con datos distintos se rechaza. La universidad registra el reporte certificado por separado, con un cliente vinculado a su identificador. Queda conectar los productores de ambos contratos.

### 5. Eventos
`RenovacionSolicitada`: `renovacionId`, `becaId`, `becarioId`, `personaId`, `programaId`, `periodo` (código del periodo siguiente), `periodoAcademicoId`, `montoSolicitado`, `instante` (alineado con `docs/ddd/area-5/10-eventos-de-dominio.md`). Se conserva como hecho de negocio. HU-57 reintenta la reserva por HTTP.

## Risks / Trade-offs

- [El monto estimado depende de un dato del Área 3] → se consulta por `IConfiguracionDelPrograma`; si falta, queda pendiente de calcular.
- [Dos solicitudes simultáneas] → bloqueo de la beca; la segunda ve la existente.

## Migration Plan

Migración con `renovaciones` y `ventanas_de_renovacion`. Rollback: revertirla.

## Open Questions

- Origen del monto estimado y del costo de matrícula de referencia (Área 3).
- Emisor de `VentanaDeRenovacionAbierta` (Área 3 o Área 7) y su payload.
- Acordar el momento del primer intento, la recuperación y la liberación con Programas según D6.
