# 07 · Agregados `Plazo` y `PoliticaDeComunicacion` (recordatorios)

**BC:** Comunicaciones · **RF:** RF-30, RF-31 · **HU:** HU-63, HU-64 (recordatorios al comité), HU-66 FA-1 (tiempo sin respuesta)
**Propósito:** recordar a cada persona sus tareas pendientes **antes** de que venzan, sin recordar lo que ya hizo.

## 1. Agregado `PoliticaDeComunicacion` (por programa)

| Atributo | Tipo | Defecto | Fuente |
|---|---|---|---|
| `ProgramaId` | identidad | | |
| `AntelacionesDeRecordatorio` | lista de `Antelacion` en días | 7, 2 | RF-30, HU-63 |
| `AntelacionesDelComite` | lista de `Antelacion` en horas | 72, 24 | HU-64 |
| `CanalesAdicionales` | conjunto de `Canal` | vacío | RF-29 |
| `TiempoMaximoSinRespuesta` | días hábiles | 2 | HU-66 FA-1 |

**Comportamiento:** `CambiarAntelaciones(lista)`, `ActivarCanal(canal)`, `DesactivarCanal(canal)`, `CambiarTiempoMaximoSinRespuesta(dias)`.
**Invariantes:** antelaciones positivas, sin repetidos, ordenadas de mayor a menor, máximo 5; un cambio aplica desde el día siguiente (HU-63 FA-2); el canal Correo no se puede desactivar.
Solo el Coordinador responsable del programa o la Dirección pueden cambiarla.

## 2. Agregado `Plazo`

Representa una tarea pendiente de **una** persona con fecha límite. Se abre y se cumple **por eventos** de otras áreas, sin consultar sus bases de datos.

| Atributo | Tipo | Notas |
|---|---|---|
| `Id` | `PlazoId` | |
| `Tipo` | `TipoDePlazo` | `CierreDeCiclo`, `Subsanacion`, `RespuestaAOferta`, `Compromiso`, `ReporteAcademico`, `VentanaDeRenovacion`, `RevisionDelComite` |
| `Responsable` | `Destinatario` | Quien debe cumplir |
| `Referencia` | `ReferenciaDeExpediente` (tipo + id) | Postulación, oferta, beca, ciclo de evaluación |
| `ProgramaId` | `ProgramaId` | Para leer la política |
| `FechaLimite` | `DateTimeOffset` | Zona horaria de la Fundación |
| `Pendientes` | int | Solo `RevisionDelComite`: evaluaciones Asignadas o En borrador del evaluador |
| `Estado` | `EstadoDePlazo` | Pendiente, Cumplido, Anulado |
| `RecordatoriosEnviados` | conjunto de `Antelacion` | Evita duplicados (HU-63 FA-4) |

**Comportamiento:**

| Método | Qué hace |
|---|---|
| `Abrir(tipo, responsable, referencia, fechaLimite)` (fábrica) | Crea el plazo Pendiente; si ya existe uno abierto para la misma referencia y tipo, actualiza la fecha (por ejemplo, nueva fecha límite tras anular un No elegible) |
| `Cumplir(motivo)` | Pasa a Cumplido (tarea hecha) |
| `Anular(motivo)` | Pasa a Anulado (la tarea dejó de existir: postulación retirada, beca revocada, usuario desactivado) |
| `AjustarPendientes(delta)` | Solo comité: suma asignaciones, resta envíos o anulaciones; si llega a 0 → Cumplido |
| `DebeRecordarse(hoy, antelaciones)` → `Antelacion?` | Devuelve la antelación que corresponde hoy si el plazo sigue Pendiente, aún no se envió y cae en el futuro |
| `RegistrarRecordatorio(antelacion)` | Agrega la antelación a `RecordatoriosEnviados` |

```mermaid
stateDiagram-v2
    [*] --> Pendiente: Abrir
    Pendiente --> Pendiente: RegistrarRecordatorio / AjustarPendientes (> 0)
    Pendiente --> Cumplido: Cumplir / pendientes llegan a 0
    Pendiente --> Anulado: Anular
    Cumplido --> [*]
    Anulado --> [*]
```

**Invariantes:**

- **I-P1** No se envía recordatorio de un plazo Cumplido o Anulado. (RD-21)
- **I-P2** A lo sumo un recordatorio por `(plazo, antelación)`. (HU-63 FA-4)
- **I-P3** Solo se envían recordatorios cuyo momento cae en el futuro respecto de la creación del plazo. (HU-63 FA-3)
- **I-P4** El recordatorio del comité solo se envía si `Pendientes > 0`; el de 24 horas lleva copia al Coordinador. (HU-64)
- **I-P5** El reporte académico se cumple con el del becario **o** con el de la universidad. (CA-63.5)

## 3. Qué evento abre y qué evento cumple cada plazo (contrato con otras áreas)

| Tipo de plazo | Destinatario | Se abre con | Se cumple con | Se anula con |
|---|---|---|---|---|
| CierreDeCiclo | Postulante | `PostulacionIniciada` (borrador) ⚠️ | `PostulacionRecibida` | `CicloDePostulacionCerrado` (sin enviar) |
| Subsanacion | Postulante | `DocumentoRechazado` (fecha límite de subsanación) | `DocumentoReemplazado` | `PostulacionRetirada`, `PostulacionNoElegible` |
| RespuestaAOferta | Postulante | `OfertaDeBecaEmitida` | `OfertaDeBecaAceptada`, `OfertaDeBecaRechazada` | `OfertaDeBecaExpirada` |
| Compromiso | Becario | `CompromisoRequerido`, `CompromisoRechazado` | `CompromisoCargado` | `BecaRevocada` |
| ReporteAcademico | Becario | `PeriodoDeReporteAbierto` ⚠️ (fecha límite por periodo) | `ReporteAcademicoRecibido`, `ReporteAcademicoCertificadoPorUniversidad` | `BecaSuspendida` (tipo pausa), `BecaConcluida`, `BecaRevocada` |
| VentanaDeRenovacion | Becario | `VentanaDeRenovacionAbierta` ⚠️ | `RenovacionSolicitada` | Duración cumplida (RD-18), `BecaConcluida`, `BecaRevocada` |
| RevisionDelComite | Miembro del comité | `EvaluadorAsignado` (+1) | `EvaluacionEnviada` (−1) hasta 0 | `EvaluacionAnulada` (−1), `UsuarioDesactivado` (Área 7) |

⚠️ = evento que las HU de las Áreas 1 y 5 no declaran todavía. Ver [15](15-eventos-de-dominio.md) §4 y [20](20-decisiones-y-supuestos.md).

## 4. Servicios de dominio que lo usan

| Servicio | Responsabilidad |
|---|---|
| `ProgramadorDeRecordatorios` | Cada día: por cada `Plazo` Pendiente, con la `PoliticaDeComunicacion` de su programa, decide qué recordatorio corresponde (I-P1 a I-P4) |
| `CalendarioDeDiasHabiles` | Cuenta días hábiles (lunes a viernes, feriados configurables) |

## 5. Políticas

| Cuando | Entonces |
|---|---|
| Llega un evento de la tabla §3 | Abrir, cumplir o anular el plazo correspondiente |
| `UsuarioDesactivado` (Área 7) | Anular sus plazos de comité |
