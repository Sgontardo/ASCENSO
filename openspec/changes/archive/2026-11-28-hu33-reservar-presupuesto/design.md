# Design: HU-33 Validar y reservar presupuesto y cupo

## Contexto

El modelo DDD (`docs/ddd/area-3/06-agregado-programa-de-beca.md`) define que el **Programa de beca custodia el invariante** del presupuesto: toda reserva o liberación pasa por el agregado. Esta HU implementa esa parte del agregado y los casos de uso que la exponen.

## Decisiones

### 1. La reserva es una entidad del agregado `ProgramaDeBeca`
- `ReservaDePresupuesto`: `Id`, `ProgramaId`, `Origen` (`Oferta`, `Beca`, `Renovacion`), `OrigenId`, `PeriodoAcademicoId`, `MontoReservado`, `MontoDesembolsado` (0 hasta el Área 4), `OcupaCupo`, `OperacionId`, `Estado` (`Vigente`, `Liberada`), `ReservadaEn`, `LiberadaEn`, `OperacionDeLiberacionId`.
- **Cálculos (sin setter):** `Comprometido` = Σ (reservado − desembolsado) de las Vigentes; `Desembolsado` = Σ desembolsado de todas; `Disponible` = total − comprometido − desembolsado; `CupoDisponible` = cupo − reservas Vigentes que ocupan cupo.
- **Una oferta ocupa cupo; una renovación no** (la beca ya lo ocupa). Lo decide el agregado a partir del origen, no quien llama.

### 2. `Reservar` devuelve un resultado, no un error, cuando el negocio rechaza
- `ResultadoDeReserva`: aceptada (reserva, disponible y cupo disponible después) o rechazada (motivo, monto solicitado, disponible y cupo disponible).
- Motivos: `PresupuestoInsuficiente` (FA-1), `SinCupoDisponible` (FA-2).
- El rechazo **sí se confirma** en la transacción: así `ReservaDePresupuestoRechazada` queda en la bitácora y el outbox (D-A3-08). El handler devuelve `Result.Success(resultado)`; la API traduce el rechazo a 422 `Reserva.Rechazada` con `motivo`, `montoSolicitado`, `disponible` y `cupoDisponible`.
- **Errores de entrada** (`Result.Failure`, sin evento): programa no Vigente (`Programa.NoVigente`), monto ≤ 0 o con más de dos decimales (`Reserva.MontoInvalido`), origen no reservable (`Reserva.OrigenInvalido`: solo se piden `Oferta` y `Renovacion`; `Beca` nace al aceptar la oferta, HU-35), periodo vacío (`Reserva.PeriodoRequerido`), un origen que ya tiene otra reserva Vigente (`Reserva.OrigenYaReservado`, RI-33.1).

### 3. Idempotencia por `OperacionId`
- Si llega otra vez la misma `OperacionId`, se devuelve la reserva ya hecha sin otro evento (reintentos de la HU-34 y del Área 5).
- `Liberar(origenId, operacionId)`: si la reserva del origen ya está Liberada, éxito sin evento (CA-36.4). Si el origen no tiene reserva: `Reserva.NoEncontrada`.

### 4. Bloqueo pesimista sobre los datos transaccionales (FA-3, CA-33.4)
- `IProgramaRepository.ObtenerParaReservarAsync(id)`: dentro de la transacción del `TransaccionBehavior`, primero `SELECT id FROM programas.programas_de_beca WHERE id = @id FOR UPDATE`, luego carga el agregado con aportes, ajustes y reservas.
- Los comandos de reserva **no** implementan `IOperacionDelPrograma`: el `AlcanceDelProgramaBehavior` cargaría el programa antes del bloqueo y EF devolvería esa instancia ya rastreada (datos viejos). No hace falta: el actor es un servicio, no un Coordinador.
- Red de seguridad: `VersionDeRevision` sigue siendo token de concurrencia y sube con cada reserva o liberación.

### 5. Casos de uso y autorización
- `ReservarPresupuestoCommand(ProgramaId, Origen, OrigenId, PeriodoAcademicoId, Monto, OperacionId)` y `LiberarReservaCommand(ProgramaId, OrigenId, OperacionId)`: tipo de usuario `Integracion` (cuenta de servicio, sin 2FA).
- `ReservasDelProgramaQuery(ProgramaId)`: Dirección, Administrador financiero y Coordinador responsable (es `IOperacionDelPrograma`); devuelve las cifras y las reservas.
- Bitácora: `PresupuestoReservado`, `ReservaDePresupuestoRechazada`, `PresupuestoLiberado` con programa, monto y operación de origen.

### 6. API
| Ruta | Respuestas |
|---|---|
| `POST /api/programas/{id}/reservas` | 201 aceptada (`reservaId`, `disponible`, `cupoDisponible`) · 422 `Reserva.Rechazada` con `motivo`, `montoSolicitado`, `disponible`, `cupoDisponible` · 400 formato · 404 programa · 409 concurrencia u origen ya reservado · 422 programa no Vigente |
| `POST /api/programas/{id}/reservas/{origenId}/liberacion` | 200 con el monto liberado · 404 reserva o programa |
| `GET /api/programas/{id}/reservas` | 200 con cifras y reservas · 403 Coordinador de otro programa |

## Reglas implícitas

- **RI-33.1** Un mismo origen (oferta o renovación) tiene a lo sumo una reserva Vigente.
- **RI-33.2** El rechazo se registra aunque no cambie el presupuesto (trazabilidad, RN-03).
- **RI-33.3** Liberar devuelve solo lo no desembolsado; lo desembolsado sigue contando en `Desembolsado`.

## Riesgos

- El bloqueo serializa las reservas del **mismo** programa; programas distintos no se esperan.
- El modelo de lectura de la HU-32 se actualizará por eventos; ninguna decisión se toma con él.
