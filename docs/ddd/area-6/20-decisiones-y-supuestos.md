# 20 · Decisiones y supuestos

Decisiones que se tomaron al modelar el Área 6 donde el PRD o las HU no lo dejaban claro. Cada una dice qué se eligió, por qué y qué alternativa se descartó. Las marcadas con **⚠️ Validar** conviene confirmarlas con el profesor o con el dueño del área vecina antes de implementar.

Se numeran **D-A6-nn** (como D-A2-nn del Área 2). La columna "Antes" indica el número que tenían en la documentación conjunta de las Áreas 6 y 7 (D67-n), para no perder la trazabilidad con el change de OpenSpec.

Los contratos con las demás áreas están congelados en [Contratos y acuerdos interáreas de las Áreas 6 y 7](../../acuerdos/contratos-interareas-areas6-7.md) (2026-12-20); ese documento es la fuente única para eventos, payloads, endpoints, clientes M2M, permisos D-A7-08 y criterios de verificación.

## 1. Decisiones

| ID | Antes | Decisión | Por qué | Alternativa descartada |
|---|---|---|---|---|
| D-A6-01 | D67-1, D67-2 | El Área 6 se divide en 3 bounded contexts: Comunicaciones, Reportería e Indicadores, Auditoría y Cumplimiento. El panel de indicadores (RF-40, Área 7) se implementa con las proyecciones de Reportería e Indicadores | Cada contexto tiene lenguaje y reglas propios (ver [03](03-bounded-context-y-context-map.md)); el panel es un modelo de lectura igual al consolidado institucional (RF-34), como sugiere la nota de diseño de HU-80 | Un solo contexto para el Área 6 (mezclaría bitácora inmutable con mensajería en tiempo real) |
| D-A6-02 | D67-3 | **(Actualizada el 2026-12-10)** La bitácora se escribe en la misma transacción que la decisión, en la base de cada servicio, y Auditoría la consolida con el evento `RegistroDeBitacora`. Antes decía: la bitácora es un **núcleo compartido** escrito en la misma transacción, no un suscriptor de eventos | HU-70 FA-1: "la decisión no se confirma" si el registro falla. Un evento asíncrono no lo garantiza | Bitácora alimentada por eventos (más desacoplada, pero puede perder registros) |
| D-A6-03 | D67-4 | Cadena de resúmenes **global** (una sola secuencia) con candado al insertar | A la escala de la Fundación (9 personas, ~800 becarios, picos de miles de eventos por cierre) el costo es bajo y la verificación es simple | Cadena por entidad (más paralela, verificación más compleja) |
| D-A6-04 | D67-7 | Comunicaciones es dueño de la **política de comunicación por programa** (antelaciones, canales, tiempo sin respuesta) | HU-63 FA-2 la cambia el Coordinador desde el Área 6; HU-27 (Área 3) puede fijar valores iniciales llamando a este contexto | Guardarla en el programa (Área 3) y consultarla |
| D-A6-05 | D67-8 | Los recordatorios se calculan con un agregado `Plazo` alimentado por eventos, no consultando las bases de otras áreas | Respeta los límites de contexto y permite saber si la tarea ya se cumplió sin acoplarse | Consulta diaria a cada área |
| D-A6-06 | D67-11 | El consentimiento de presentación es **por beca** | HU-67 paso 4 registra "beca"; una persona con dos becas en distintos programas puede decidir distinto para cada donante | Por persona |
| D-A6-07 | D67-12 | Umbral de grupo pequeño = 5, con supresión complementaria si "Otras" queda por debajo | HU-68 FA-1 fija 5; sin supresión complementaria "Otras" con 1 becario identificaría a esa persona | Solo el umbral simple |
| D-A6-08 | D67-13 | El Administrador financiero puede responder una consulta solo si el Coordinador se la derivó | HU-66 FA-3 | Bandeja propia de finanzas |
| D-A6-09 | D67-14 | Una consulta la pueden cerrar el solicitante (HU-65 FA-2) o el Coordinador (HU-66 paso 6) | Ambas HU lo dicen | — |
| D-A6-10 | — | Las Áreas 6 y 7 se despliegan en **tres microservicios**: Comunicaciones (5006), Reportería y Cumplimiento (5008, con Reportería, Auditoría y el panel del Área 7) y Administración (5007, Identidad y Acceso + Calendario del Área 7). Decisión del equipo del 2026-12-06 | `CLAUDE.md` y `openspec/config.yaml` exigen microservicios; tres servicios evitan uno por contexto (cinco) sin mezclar responsabilidades | Monolito modular (modelo original); un microservicio por bounded context |

Las decisiones D67-5, D67-6, D67-9, D67-10, D67-15 y D67-16 pasaron al Área 7: ver [`area-7/19-decisiones-y-supuestos.md`](../area-7/19-decisiones-y-supuestos.md).

## 2. Inconsistencias encontradas en el documento del equipo

| # | Dónde | Qué pasa | Propuesta |
|---|---|---|---|
| 1 | HU-63 "Plazos cubiertos" | "Cierre del ciclo con postulación en preparación" requiere saber que existe una postulación en borrador; el Área 1 no publica ese evento | Pedir `PostulacionIniciada` (ver [15](15-eventos-de-dominio.md) §4) |
| 2 | HU-63 | Reporte académico y ventana de renovación no tenían evento de apertura | ✅ **Resuelta por el acuerdo interáreas (2026-12-20):** el emisor único es el Área 3 (`Programas`) con `PeriodoDeReporteAbierto` y `VentanaDeRenovacionAbierta`; `Gestión de Becas` ya los consume. Ver §2.2 del [contrato interáreas](../../acuerdos/contratos-interareas-areas6-7.md) |
| 3 | HU-69 "Reglas: RN-23, RN-12" | No cita RN-03 aunque la exportación se registra (`ReporteInstitucionalExportado`) | Agregar RN-03 |
| 4 | Catálogo RN del Área 7 | RN-03 resumida como "Toda decisión queda en la bitácora"; en el Área 6 dice "…con actor, fecha y hora, acción y justificación; no se edita ni se elimina" | Usar la redacción completa en todas las áreas |
| 5 | Épica 6 (sección de épicas) | Todavía usa la numeración vieja de HU (HU-42, HU-43, HU-44…) | Actualizar a HU-62…HU-72 |
| 6 | Despliegue | Este modelo describía un **monolito modular**; `CLAUDE.md` y `openspec/config.yaml` exigen **microservicios** | ✅ **Resuelta el 2026-12-06** (D-A6-10): tres microservicios. La bitácora pasó a ser local por servicio, consolidada por el Área 6 (D-A6-02 actualizada) |

## 3. Pendientes con otras áreas (contratos)

| Con | Qué necesitamos | Detalle |
|---|---|---|
| Todas (1–5 y 7) | Escribir la bitácora local en la misma transacción de cada decisión y publicarla como `RegistroDeBitacora`. **Corrección verificada contra el código (2026-12-20):** `Comunicaciones` y `Administracion` aún deben publicar `RegistroDeBitacora` desde su `UnidadDeTrabajo` (hoy solo escriben la fila local y encolan el evento de dominio); `GestionDeBecas` publica ya parcialmente (HU-51..56) y las demás áreas están pendientes. Ver §10 del [contrato interáreas](../../acuerdos/contratos-interareas-areas6-7.md) | [11](11-agregado-registro-de-bitacora.md) y README de `src/Reporteria` |
| Todas (1–5) | Publicar eventos con `eventoId`, `programaId`, `personaId` y fechas límite | [15](15-eventos-de-dominio.md) §1 y §4; [contrato interáreas](../../acuerdos/contratos-interareas-areas6-7.md) §2 y §10 |
| Área 1 | `PostulacionIniciada` | [15](15-eventos-de-dominio.md) §4 |
| Área 5 | Eventos reales de seguimiento académico y renovación tras HU-51..56: `ReporteAcademicoRecibido`, `ReporteAcademicoTardio`, `ReporteAcademicoCertificadoPorUniversidad`, `RenovacionSolicitada`, `RenovacionAprobada`, `ReservaDePresupuestoRechazada`, `BecaRevocada` y `BecaReactivada` (con `PeriodoDeReporteAbierto` y `VentanaDeRenovacionAbierta` como entradas). Consumidores: Comunicaciones (plazos/avisos; incluye `ReporteAcademicoCertificadoPorUniversidad` en CA-63.5) y Reportería (promedio con `escalaMaxima`, riesgo, apagado de `ReporteVencido` y bitácora). Brechas: `ReporteAcademicoTardio` aún no se despacha a Reportería y Gestión de Becas publica `RegistroDeBitacora` solo parcialmente | Payloads exactos y regla de `escalaMaxima` en §2 del [contrato interáreas](../../acuerdos/contratos-interareas-areas6-7.md) |
| Área 3 | Emitir `PeriodoDeReporteAbierto` y `VentanaDeRenovacionAbierta` como emisor único acordado (Programas), con outbox, idempotencia y versión; `GestionDeBecas` ya los consume | §2.2 del [contrato interáreas](../../acuerdos/contratos-interareas-areas6-7.md) |
| Área 3 | Consulta de responsable(s) de programa (`GET /internos/programas/{programaId}/responsables`), donantes, aportes y correo del contacto del donante; `BecarioHabilitado` con `nombre` para Reportería (HU-68) | §3 y §11 del [contrato interáreas](../../acuerdos/contratos-interareas-areas6-7.md) |
| Áreas 3 y 4 | Resumen financiero, desembolsos, aportes y documentos para el paquete de auditoría (`GET /internos/auditoria/documentos/{documentoId}`, fail-soft a `faltantes.csv`) | §7 del [contrato interáreas](../../acuerdos/contratos-interareas-areas6-7.md) |
| Área 7 | `ServicioDeAutorizacion.Autorizar`, responsable alterno y eventos de acceso; contactos (`/internos/usuarios/{id}/contacto`), `identificacion` en Keycloak y transición OTP/M2M | [`area-7/09-servicio-de-autorizacion.md`](../area-7/09-servicio-de-autorizacion.md) y §3, §4 y §5 del [contrato interáreas](../../acuerdos/contratos-interareas-areas6-7.md) |

## 4. Preguntas abiertas que no cambian los specs

- Proveedor de correo concreto y dominio remitente.
- Si se activa SMS en la primera versión (el modelo ya lo soporta como canal adicional por programa).
- Feriados que cuentan como días no hábiles para "consulta sin respuesta".
- Retención de notificaciones leídas en el centro de notificaciones (propuesta: 12 meses visibles; el registro técnico se conserva).
