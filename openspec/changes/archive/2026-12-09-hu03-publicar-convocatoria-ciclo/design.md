# Design: HU-03 Publicar la convocatoria de un ciclo de postulación

## Context

Ver `proposal.md` (Why) y `specs/postulaciones/spec.md` (requisitos). Depende de HU-01 (servicio y decisiones D-A1) y la usan HU-04, HU-05 y HU-07.

Modelo de referencia:
- `docs/ddd/area-1/07-agregado-ciclo-de-postulacion.md` (agregado `CicloPostulacion`, estados Programado, Abierto y Cerrado, invariantes 1 a 8).
- `09-procesos-programados-y-verificacion-documental.md` (planificador), `11-value-objects.md` (`VentanaCiclo`, `Cupo`, `CriteriosAdicionales`, `DocumentoRequerido`), `15-consistencia-y-concurrencia.md` y la decisión D-07 (estado del ciclo derivado por el planificador y persistido).

## Goals / Non-Goals

**Goals:**
- Agregado `CicloPostulacion` con publicación, edición en Programado, apertura y cierre.
- Política `PoliticaVentanaSinSuperposicion` respaldada por una restricción de exclusión en PostgreSQL.
- Trabajo de Hangfire que abre y cierra ciclos a su hora.
- Endpoint interno `GET /ciclos/{id}` para el Área 2.
- Pantalla de publicación para el Coordinador responsable, con elegibilidad aprobada de solo lectura.

**Non-Goals:**
- Pasar las postulaciones a En verificación al cerrar (HU-07) y la completitud al vencer la subsanación (HU-10): esta HU cambia el estado del ciclo y deja el cierre en bitácora. HU-07 publica `CicloDePostulacionCerrado` con los totales.
- Recordatorios de cierre (Área 6).
- Configurar el programa, sus universidades y carreras o su cupo (Área 3).

## Decisions

### 1. Agregado `CicloPostulacion`

- Identidad `CicloId` (Guid); `ProgramaId`, `PeriodoAcademico`, `VentanaCiclo { Apertura, Cierre, LimiteSubsanacion }`, `Cupo`, `DocumentosRequeridos` (1..n `DocumentoRequerido { TipoDocumento, Obligatorio }`), `CriteriosAdicionales { PromedioMinimo?, UmbralIngreso? }`, `Estado`, `ElegibilidadHeredada { Universidades, Carreras, Cobertura, Duracion, Permanencia }`.
- Fábrica `CicloPostulacion.Publicar(datos, programa, cupoDisponible, ahora)`; métodos `Modificar(...)`, `Abrir(ahora)`, `Cerrar(ahora)` y `AdmiteEnvio(ahora)` (apertura ≤ ahora < cierre, RD-113).
- `ElegibilidadHeredada` es una copia de la configuración aprobada al publicar, para que la convocatoria muestre lo mismo aunque el Área 3 cambie después su vista (CA-03.9).
- `Abrir` y `Cerrar` son idempotentes: si el ciclo ya está en el estado destino, no emiten evento.

**Patrones:** Aggregate, Value Object, Factory Method, State (máquina de estados del ciclo).

| Error | HTTP |
|---|---|
| `Ciclo.FechasIncoherentes` (con el campo que falla) | 400 |
| `Ciclo.CupoInvalido` (con el desglose) | 422 |
| `Ciclo.SinDocumentoObligatorio`, `Ciclo.TipoDocumentoRepetido` | 400 |
| `Ciclo.VentanaSuperpuesta` (con el ciclo en conflicto) | 422 |
| `Ciclo.ProgramaNoVigente` (con el estado) | 422 |
| `Ciclo.NoEditable` (Abierto o Cerrado) | 422 |

### 2. Datos del programa (ACL hacia el Área 3)

- `IProgramasParaCiclos` consulta `GET /api/programas/{id}/condiciones-para-ciclo` con el token de servicio. Programas devuelve el estado, el coordinador responsable, la configuración aprobada y el desglose del cupo.
- `IPeriodosParaCiclos` consulta `GET /api/calendario/periodos/{id}` para obtener el identificador y el código del periodo (Área 7, HU-78).
- La pantalla carga el catálogo con `GET /api/calendario/periodos` a través de Postulaciones. El adaptador espera una lista JSON de objetos con `id` y `codigo`; la publicación vuelve a validar el periodo elegido por identificador.
- `GestionDeCiclos` comprueba que el `sub` del token coincide con el coordinador responsable que devuelve Programas (CA-03.7).

### 3. Sin superposición (RD-110)

- `PoliticaVentanaSinSuperposicion` en el dominio da el mensaje con el ciclo en conflicto.
- Respaldo en base de datos: restricción `EXCLUDE USING gist (programa_id WITH =, tstzrange(apertura, cierre, '[)') WITH &&)` sobre `ciclos`. Dos publicaciones simultáneas no pasan ambas; la violación se traduce a `Ciclo.VentanaSuperpuesta`.

### 4. Planificador de apertura y cierre

- Trabajo recurrente de Hangfire `AbrirYCerrarCiclos` cada minuto: busca ciclos Programados con apertura ≤ ahora y Abiertos con cierre ≤ ahora y ejecuta `AbrirCiclo` y `CerrarCiclo` (uno por transacción, actor Sistema).
- HU-03 registra `CicloDePostulacionCerrado` en bitácora y emite `CierreDeCicloRegistrado` por outbox. HU-07 publica el evento de integración `CicloDePostulacionCerrado` con los totales después de procesar las postulaciones.
- La ventana es la fuente de verdad para admitir envíos (RD-113); el estado persistido sirve para listados, eventos y bitácora (D-07).

### 5. Endpoints

| Método y ruta | Política | Respuestas |
|---|---|---|
| `GET /programas/{programaId}/nuevo-ciclo` | `CoordinadorDelPrograma` | 200 datos heredados y cupo disponible precargado; 422 programa no vigente |
| `GET /programas/{programaId}/nuevo-ciclo/periodos` | `CoordinadorDelPrograma` | 200 catálogo de periodos registrados, 503 Calendario no disponible |
| `POST /programas/{programaId}/ciclos` | `CoordinadorDelPrograma` | 201, 400, 403, 409, 422, 503 |
| `PUT /ciclos/{cicloId}` | `CoordinadorDelPrograma` | 200, 400, 403, 409 concurrencia (`xmin`), 422 |
| `GET /ciclos/{cicloId}` | `ServicioInterno` o `CoordinadorDelPrograma` | 200 `{ Id, ProgramaId, Periodo, Apertura, Cierre, LimiteSubsanacion, Estado }`, 404 |

## Risks / Trade-offs

- [El cupo disponible cambia entre la publicación y el otorgamiento] → Mitigación: se valida al publicar y modificar (RD-112); el Área 3 controla el cupo real al emitir ofertas.
- [Retraso del planificador] → Mitigación: la admisión usa la ventana y la hora del servidor (RD-113).
- [Zona horaria] → Mitigación: se guarda en UTC y la interfaz muestra la hora de la Fundación (America/Caracas).

## Migration Plan

- Tabla `ciclos` con la restricción de exclusión (`btree_gist`). Los documentos requeridos y la elegibilidad se guardan como columnas `jsonb` del ciclo.
- Registro del trabajo recurrente de Hangfire.

## Open Questions

- Punto abierto 5 del modelo: si se permite editar el cupo de un ciclo Programado cuando el disponible del programa bajó por debajo del cupo publicado; se asume que la siguiente modificación obliga a ajustarlo.
- Si el Área 3 publica un evento al cambiar el coordinador responsable o basta la consulta en línea.
