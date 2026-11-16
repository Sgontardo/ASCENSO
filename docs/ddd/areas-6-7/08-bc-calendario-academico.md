# 08 · BC-7.2 Calendario Académico (modelo táctico)

**RF:** RF-38 · **HU:** HU-78
**Propósito:** definir la secuencia de periodos académicos a los que se ligan programas, ciclos, reportes y renovaciones, con un único periodo actual, sin interrumpir el trabajo en curso al cambiar de periodo.

## 1. Agregado `CalendarioAcademico`

Las reglas cruzan periodos (no solaparse, uno solo Actual), por eso la raíz es el **calendario** y los periodos son entidades internas. Hay **una sola instancia** (`CalendarioId` fijo). Concurrencia optimista por versión.

| Elemento | Tipo | Notas |
|---|---|---|
| `CalendarioAcademico` | Raíz | `Version` para concurrencia optimista |
| `PeriodoAcademico` | Entidad | `Codigo`, `Rango`, `Estado`, `LigadoAOtrasAreas` (consultado al eliminar) |
| `CodigoDePeriodo` | VO | Formato `AAAA-N` (N = 1, 2 o 3 si hay intensivo); único |
| `RangoDeFechas` | VO | `Inicio < Fin`; `SeSolapaCon(otro)` |
| `EstadoDePeriodo` | enum | `Futuro`, `Actual`, `Anterior` |

**Comportamiento:**

| Método | Regla | Evento |
|---|---|---|
| `CrearPeriodo(codigo, rango)` | Código no repetido; inicio < fin; sin solaparse; queda `Futuro` | `PeriodoAcademicoCreado` |
| `EditarFechas(codigo, rango)` | Solo `Futuro` (cualquier fecha) o la **fecha de fin** del `Actual` si no se solapa con el siguiente; un `Anterior` no se edita | `PeriodoAcademicoModificado` |
| `EliminarPeriodo(codigo, estaLigado)` | Solo `Futuro` y sin programas, ciclos ni becas ligados | `PeriodoAcademicoEliminado` |
| `ActivarPeriodosQueInician(hoy)` | Si un `Futuro` inicia hoy: ese → `Actual`, el `Actual` → `Anterior` | `PeriodoActualCambiado` (actor Sistema) |
| `ActivarAnticipadamente(codigo, justificacion)` | `Futuro` → `Actual` antes de su fecha, con justificación y confirmación | `PeriodoActualCambiado` (actor Dirección) |
| `VerificarPeriodoSiguiente(hoy)` | Si faltan 30 días o menos para el fin del `Actual` y no hay `Futuro` | `PeriodoSiguienteFaltante` |

```mermaid
stateDiagram-v2
    [*] --> Futuro: CrearPeriodo
    Futuro --> Actual: llega su fecha de inicio / activación anticipada
    Actual --> Anterior: otro periodo pasa a Actual
    Futuro --> [*]: EliminarPeriodo (sin nada ligado)
```

**Invariantes:**

- **I-CA1** En todo momento hay **exactamente un** periodo `Actual` (una vez creado el primero). (RN-24, CA-78.3)
- **I-CA2** Los periodos no se solapan y sus códigos son únicos. (CA-78.2)
- **I-CA3** Los periodos `Anterior` siguen consultables y no se editan. (CA-78.5)
- **I-CA4** No se elimina un periodo con algo ligado. (CA-78.6)
- **I-CA5** El cambio de periodo **no cancela ni mueve** renovaciones pendientes, reportes por evaluar ni desembolsos programados del periodo anterior. (RN-24, HU-78 FA-5, CA-78.4) — es una obligación de los **consumidores** de `PeriodoActualCambiado`: ningún manejador de las Áreas 1–5 puede cerrar trabajo en curso por este evento.

**Primer periodo:** si el calendario está vacío, el primer periodo creado cuya fecha de inicio ya pasó queda `Actual` directamente (arranque del sistema). Es una decisión del equipo (D67-9).

## 2. Servicio abierto (consumido por todos los contextos)

| Operación | Respuesta |
|---|---|
| `ObtenerPeriodoActual()` | Código, inicio, fin |
| `ObtenerPeriodo(codigo)` | Datos y estado |
| `ListarPeriodos(desde?, hasta?)` | Ordenados por inicio |
| `PeriodoQueContiene(fecha)` | Código o nada |

Evento publicado: `PeriodoActualCambiado { anterior, actual, ocurridoEn, actor }`.
Lenguaje publicado: el código `AAAA-N` es el identificador del periodo en todos los contextos.

## 3. Comandos

| Comando | Actor | Eventos |
|---|---|---|
| `CrearPeriodoAcademico(codigo, inicio, fin)` | Dirección | `PeriodoAcademicoCreado` |
| `EditarPeriodoAcademico(codigo, inicio, fin)` | Dirección | `PeriodoAcademicoModificado` |
| `EliminarPeriodoAcademico(codigo)` | Dirección | `PeriodoAcademicoEliminado` |
| `ActivarPeriodoAnticipadamente(codigo, justificacion)` | Dirección | `PeriodoActualCambiado` |
| `CambiarPeriodoSegunFecha()` | Sistema (diario, 00:05 hora de la Fundación) | `PeriodoActualCambiado` |
| `VerificarPeriodoSiguiente()` | Sistema (diario) | `PeriodoSiguienteFaltante` → aviso a Dirección |

## 4. Puertos de salida

| Puerto | Implementación prevista |
|---|---|
| `ICalendarioRepository` | PostgreSQL, esquema `calendario` |
| `IConsultaDeUsoDePeriodo` | Pregunta a las Áreas 1, 3 y 5 si hay programas, ciclos o becas ligados a un código |
| `IPublicadorDeEventos` | Outbox |
| `INotificador`, `IBitacora`, `IReloj` | |
