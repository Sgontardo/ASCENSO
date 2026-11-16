# 13 · Decisiones de modelado y pendientes

Decisiones que se tomaron al modelar las Áreas 6 y 7 donde el PRD o las HU no lo dejaban claro. Cada una dice qué se eligió, por qué y qué alternativa se descartó. Las marcadas con **⚠️ Validar** conviene confirmarlas con el profesor o con el dueño del área vecina antes de implementar.
Se numeran D67-n para no confundirlas con las decisiones D-01, D-02… del documento del equipo.

## 1. Decisiones

| ID | Decisión | Por qué | Alternativa descartada |
|---|---|---|---|
| D67-1 | Las Áreas 6 y 7 se dividen en 5 bounded contexts: Comunicaciones, Reportería e Indicadores, Auditoría y Cumplimiento, Identidad y Acceso, Calendario Académico | Cada uno tiene lenguaje y reglas propios (ver `03`) | Un contexto por área (Área 6 mezclaría bitácora inmutable con mensajería en tiempo real) |
| D67-2 | El panel de indicadores (RF-40, Área 7) vive en Reportería e Indicadores | Es un modelo de lectura igual al consolidado institucional (RF-34); la nota de diseño de HU-80 ya lo sugiere | Ponerlo en Identidad o en un contexto propio |
| D67-3 | La bitácora es un **núcleo compartido** escrito en la misma transacción, no un suscriptor de eventos | HU-70 FA-1: "la decisión no se confirma" si el registro falla. Un evento asíncrono no lo garantiza | Bitácora alimentada por eventos (más desacoplada, pero puede perder registros) |
| D67-4 | Cadena de resúmenes **global** (una sola secuencia) con candado al insertar | A la escala de la Fundación (9 personas, ~800 becarios, picos de miles de eventos por cierre) el costo es bajo y la verificación es simple | Cadena por entidad (más paralela, verificación más compleja) |
| D67-5 | Un solo registro de conflictos de interés en Identidad y Acceso, compartido con Evaluación (HU-17) | El profesor pidió "unificar el mecanismo" del conflicto; la autorización necesita verlo para bloquear el acceso | Un registro por área ⚠️ **Validar con el dueño del Área 2** |
| D67-6 | El catálogo inicial de incompatibilidades **no** incluye "registrar desembolsos + confirmar desembolsos" | El Administrador financiero base programa (HU-42) y confirma (HU-43); con esa incompatibilidad el tipo base violaría RD-24 | Mantenerla y crear dos tipos financieros (programador y confirmador) ⚠️ **Validar con el dueño del Área 4 y el profesor** |
| D67-7 | Comunicaciones es dueño de la **política de comunicación por programa** (antelaciones, canales, tiempo sin respuesta) | HU-63 FA-2 la cambia el Coordinador desde el Área 6; HU-27 (Área 3) puede fijar valores iniciales llamando a este contexto | Guardarla en el programa (Área 3) y consultarla |
| D67-8 | Los recordatorios se calculan con un agregado `Plazo` alimentado por eventos, no consultando las bases de otras áreas | Respeta los límites de contexto y permite saber si la tarea ya se cumplió sin acoplarse | Consulta diaria a cada área |
| D67-9 | Si el calendario está vacío, el primer periodo creado cuya fecha de inicio ya pasó queda Actual | Sin esto, nunca habría un periodo Actual al arrancar | Exigir activación manual del primero |
| D67-10 | La autorización lee permisos y alcance del modelo en cada operación (con caché corta invalidada por evento), no solo del token | CA-75.4 y CA-76.1: el cambio aplica "desde la siguiente operación, sin esperar a que cierre sesión" | Permisos en el token JWT (cambios tardan hasta que expire) |
| D67-11 | El consentimiento de presentación es **por beca** | HU-67 paso 4 registra "beca"; una persona con dos becas en distintos programas puede decidir distinto para cada donante | Por persona |
| D67-12 | Umbral de grupo pequeño = 5, con supresión complementaria si "Otras" queda por debajo | HU-68 FA-1 fija 5; sin supresión complementaria "Otras" con 1 becario identificaría a esa persona | Solo el umbral simple |
| D67-13 | El Administrador financiero puede responder una consulta solo si el Coordinador se la derivó | HU-66 FA-3 | Bandeja propia de finanzas |
| D67-14 | Una consulta la pueden cerrar el solicitante (HU-65 FA-2) o el Coordinador (HU-66 paso 6) | Ambas HU lo dicen | — |
| D67-15 | `TipoDeUsuario.RequiereSegundoFactor` es siempre verdadero para tipos internos y no se puede apagar, aunque Dirección cree tipos nuevos | Restricción del cliente: "cualquier persona con acceso a información financiera o de decisión" | Configurable por tipo (permitiría saltarse la restricción) |
| D67-16 | La lista de permisos de las Áreas 1–5 se propone en `07` §2 | Hace falta una lista fija (HU-76) para implementar el control de acceso | Dejarla abierta ⚠️ **Validar con cada dueño de área** |

## 2. Inconsistencias encontradas en el documento del equipo

| # | Dónde | Qué pasa | Propuesta |
|---|---|---|---|
| 1 | HU-76 FA-1 vs. HU-42/HU-43 | "Registrar + confirmar desembolsos" incompatibles, pero el mismo actor hace ambas | D67-6 |
| 2 | Catálogo RN del Área 7 | RN-03 resumida como "Toda decisión queda en la bitácora"; en el Área 6 dice "…con actor, fecha y hora, acción y justificación; no se edita ni se elimina" | Usar la redacción completa en todas las áreas |
| 3 | HU-63 "Plazos cubiertos" | "Cierre del ciclo con postulación en preparación" requiere saber que existe una postulación en borrador; el Área 1 no publica ese evento | Pedir `PostulacionIniciada` (ver `09` §4) |
| 4 | HU-63 | Reporte académico y ventana de renovación no tienen evento de apertura en el Área 5 | Pedir `PeriodoDeReporteAbierto` y `VentanaDeRenovacionAbierta` |
| 5 | HU-80 "Reglas: RD-15, RD-25" | No cita RN-23 (no competir con lo transaccional), que es su requisito principal | Agregar RN-23 |
| 6 | HU-69 "Reglas: RN-23, RN-12" | No cita RN-03 aunque la exportación se registra (`ReporteInstitucionalExportado`) | Agregar RN-03 |
| 7 | HU-17 vs. HU-79 | Mismas causas y misma irreversibilidad, pero dos mecanismos | D67-5 |
| 8 | Épicas 6 y 7 (sección de épicas) | Todavía usan la numeración vieja de HU (HU-42, HU-43, HU-44…) | Actualizar a HU-62…HU-80 |
| 9 | HU-73 | Los detalles técnicos (Keycloak) aparecen en notas de diseño; está bien, pero el profesor pidió que no estén en los flujos | Mantenerlos solo en notas y en `design.md` (así se hizo en los specs) |

## 3. Pendientes con otras áreas (contratos)

| Con | Qué necesitamos | Detalle |
|---|---|---|
| Todas (1–5) | Llamar `IBitacora.Registrar` en la misma transacción de cada decisión | Contrato del núcleo compartido (`06` §1) |
| Todas (1–5) | Llamar `ServicioDeAutorizacion.Autorizar` en cada caso de uso | `07` §6 |
| Todas (1–5) | Publicar eventos con `eventoId`, `programaId`, `personaId` y fechas límite | `09` §1 y §4 |
| Todas (1–5) | No cancelar trabajo en curso al recibir `PeriodoActualCambiado` | RN-24 |
| Área 2 | Usar `DeclararConflictoDeInteres` de Identidad y Acceso en la HU-17; reaccionar a `UsuarioDesactivado` anulando evaluaciones | D67-5 |
| Área 3 | Consulta de responsable(s) de programa, donantes, aportes y correo del contacto del donante | Cliente/Proveedor |
| Área 4 | Decidir dónde vive el OTP de operaciones sensibles. **Propuesta:** Identidad y Acceso ofrece `SolicitarCodigoDeOperacion(usuario, operacion)` y `VerificarCodigoDeOperacion(...)`; el Área 4 lo usa en HU-41, HU-43, HU-48 | Hoy no hay HU en el Área 7 que lo cubra; no se especificó para no invadir el Área 4 |

## 4. Preguntas abiertas que no cambian los specs

- Proveedor de correo concreto y dominio remitente.
- Si se activa SMS en la primera versión (el modelo ya lo soporta como canal adicional por programa).
- Feriados que cuentan como días no hábiles para "consulta sin respuesta".
- Retención de notificaciones leídas en el centro de notificaciones (propuesta: 12 meses visibles; el registro técnico se conserva).
