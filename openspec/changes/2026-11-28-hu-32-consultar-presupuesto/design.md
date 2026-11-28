# Design: HU-32 Consultar el presupuesto y el cupo disponibles

## Decisiones

### 1. Cálculos en el agregado, vista para leer (CQRS)
- Las fórmulas viven en `ProgramaDeBeca` (HU-33): total, comprometido, desembolsado, disponible y cupo disponible. Esta HU agrega `ComprometidoPor(OrigenDeReserva)` para el desglose: ofertas emitidas (`Oferta`), becas sin desembolsar (`Beca`) y renovaciones pendientes (`Renovacion`).
- La pantalla lee de `programas.vista_presupuesto_de_programas` (una fila por programa). Ninguna decisión se toma con ella (nota de la HU): la HU-33 reserva sobre los datos transaccionales con bloqueo.

### 2. Proyección en la misma transacción
- `ProyectorDelPresupuesto` (aplicación) atiende los eventos que cambian cifras o visibilidad: `ProgramaDeBecaRegistrado`, `ProgramaDeBecaModificado`, `CoordinadorDeProgramaAsignado`, `ProgramaDeBecaAprobado`, `AporteRegistrado`, `AporteAjustado`, `PresupuestoReservado`, `PresupuestoLiberado`.
- Llama a `IVistaDePresupuesto.ProyectarAsync(programaId, ahora)`. El adaptador busca el agregado primero entre los rastreados por el contexto (un programa recién registrado aún no está en la base), calcula la fila y la inserta o actualiza. Al confirmarse la transacción del comando, la vista y el dato transaccional quedan iguales; si se revierte, la vista tampoco cambia.
- Después agrega a la bandeja de salida `PresupuestoDelProgramaActualizado` (cifras nuevas) para la actualización en vivo.
- Carga inicial: la migración llena la vista con los programas existentes calculando con SQL las mismas fórmulas.

### 3. Actualización en vivo (CA-32.4)
- El stack fija SignalR en un servicio de notificaciones **separado**. El Área 3 publica por outbox `PresupuestoDelProgramaActualizado(ProgramaId, CoordinadorId, PresupuestoTotal, Comprometido, Desembolsado, Disponible, Cupo, CupoDisponible, CalculadoEn)`; ese servicio lo envía al grupo del programa. Así la pantalla no recarga.
- Los eventos futuros (ofertas, desembolsos, revocaciones) pasan por el mismo proyector al cambiar reservas.

### 4. Alcance y autorización (CA-32.5, FA-3, RN-12)
- Lista: Dirección y Administrador financiero ven todos; el Coordinador, los que tiene como responsable (filtro por `CoordinadorId` del token). Requiere 2FA.
- Detalle: `IOperacionDelPrograma` → el `AlcanceDelProgramaBehavior` niega al Coordinador de otro programa (403).
- FA-1: sin programas, lista vacía (200 `[]`); el cliente muestra el aviso. FA-2: `SinPresupuestoDisponible = Disponible == 0`.
- FA-4 (exportar) es el reporte financiero del Área 4 (RF-23): fuera de alcance.

### 5. Detalle
- Desde la vista: cifras, desglose y `CalculadoEn`.
- Aportes por donante: neto (aporte + ajustes) agrupado por donante con su nombre, leídos del lado transaccional sin rastreo (solo lectura). Desembolsos pagados: el total `Desembolsado`; la lista llegará con los eventos del Área 4.

### 6. API
| Ruta | Respuestas |
|---|---|
| `GET /api/programas/presupuesto` | 200 lista (puede ser vacía) |
| `GET /api/programas/{id}/presupuesto` | 200 detalle · 403 Coordinador de otro programa · 404 |

## Riesgos
- Una vista desfasada solo afecta lo que se muestra; nunca una reserva.
