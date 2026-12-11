# 19 · Decisiones y supuestos

Decisiones que se tomaron al modelar el Área 7 donde el PRD o las HU no lo dejaban claro. Cada una dice qué se eligió, por qué y qué alternativa se descartó. Las marcadas con **⚠️ Validar** conviene confirmarlas con el profesor o con el dueño del área vecina antes de implementar.

Se numeran **D-A7-nn** (como D-A2-nn del Área 2). La columna "Antes" indica el número que tenían en la documentación conjunta de las Áreas 6 y 7 (D67-n), para no perder la trazabilidad con el change de OpenSpec.

## 1. Decisiones

| ID | Antes | Decisión | Por qué | Alternativa descartada |
|---|---|---|---|---|
| D-A7-01 | D67-1 | El Área 7 se divide en 2 bounded contexts (Identidad y Acceso, Calendario Académico) más el modelo de lectura del panel | Cada uno tiene lenguaje y reglas propios (ver [03](03-bounded-context-y-context-map.md)) | Un solo contexto para el Área 7 |
| D-A7-02 | D67-2 | El panel de indicadores (RF-40) se implementa con las proyecciones de Reportería e Indicadores (Área 6); su definición sigue siendo del Área 7 | Es un modelo de lectura igual al consolidado institucional (RF-34); la nota de diseño de HU-80 ya lo sugiere | Ponerlo en Identidad o en un contexto propio |
| D-A7-03 | D67-5 | Un solo registro de conflictos de interés en Identidad y Acceso, compartido con Evaluación (HU-17) | El profesor pidió "unificar el mecanismo" del conflicto; la autorización necesita verlo para bloquear el acceso | Un registro por área ⚠️ **Validar con el dueño del Área 2** |
| D-A7-04 | D67-6 | El catálogo inicial de incompatibilidades **no** incluye "registrar desembolsos + confirmar desembolsos" | El Administrador financiero base programa (HU-42) y confirma (HU-43); con esa incompatibilidad el tipo base violaría RD-24 | Mantenerla y crear dos tipos financieros (programador y confirmador) ⚠️ **Validar con el dueño del Área 4 y el profesor** |
| D-A7-05 | D67-9 | Si el calendario está vacío, el primer periodo creado cuya fecha de inicio ya pasó queda Actual | Sin esto, nunca habría un periodo Actual al arrancar | Exigir activación manual del primero |
| D-A7-06 | D67-10 | La autorización lee permisos y alcance del modelo en cada operación (con caché corta invalidada por evento), no solo del token | CA-75.4 y CA-76.1: el cambio aplica "desde la siguiente operación, sin esperar a que cierre sesión" | Permisos en el token JWT (cambios tardan hasta que expire) |
| D-A7-07 | D67-15 | `TipoDeUsuario.RequiereSegundoFactor` es siempre verdadero para tipos internos y no se puede apagar, aunque Dirección cree tipos nuevos | Restricción del cliente: "cualquier persona con acceso a información financiera o de decisión" | Configurable por tipo (permitiría saltarse la restricción) |
| D-A7-08 | D67-16 | La lista de permisos de las Áreas 1–5 se propone en [07](07-agregado-tipo-de-usuario.md) §2 | Hace falta una lista fija (HU-76) para implementar el control de acceso | Dejarla abierta ⚠️ **Validar con cada dueño de área** |
| D-A7-09 | — | Identidad y Acceso y Calendario Académico se despliegan juntos en el microservicio **Administración** (5007); el panel de indicadores vive en **Reportería y Cumplimiento** (5008). Decisión del equipo del 2026-12-06 (ver D-A6-10) | Tres microservicios para las Áreas 6 y 7 cumplen `CLAUDE.md` sin crear un servicio por contexto | Monolito modular (modelo original); servicios separados de Identidad y de Calendario |

Las decisiones D67-3, D67-4, D67-7, D67-8 y D67-11 a D67-14 pasaron al Área 6: ver [`area-6/20-decisiones-y-supuestos.md`](../area-6/20-decisiones-y-supuestos.md).

## 2. Inconsistencias encontradas en el documento del equipo

| # | Dónde | Qué pasa | Propuesta |
|---|---|---|---|
| 1 | HU-76 FA-1 vs. HU-42/HU-43 | "Registrar + confirmar desembolsos" incompatibles, pero el mismo actor hace ambas | D-A7-04 |
| 2 | Catálogo RN del Área 7 | RN-03 resumida como "Toda decisión queda en la bitácora"; en el Área 6 dice "…con actor, fecha y hora, acción y justificación; no se edita ni se elimina" | Usar la redacción completa en todas las áreas |
| 3 | HU-80 "Reglas: RD-15, RD-25" | No cita RN-23 (no competir con lo transaccional), que es su requisito principal | Agregar RN-23 |
| 4 | HU-17 vs. HU-79 | Mismas causas y misma irreversibilidad, pero dos mecanismos | D-A7-03 |
| 5 | Épica 7 (sección de épicas) | Todavía usa la numeración vieja de HU | Actualizar a HU-73…HU-80 |
| 6 | HU-73 | Los detalles técnicos (Keycloak) aparecen en notas de diseño; está bien, pero el profesor pidió que no estén en los flujos | Mantenerlos solo en notas y en `design.md` (así se hizo en los specs) |
| 7 | Despliegue | Este modelo describía un **monolito modular**; `CLAUDE.md` y `openspec/config.yaml` exigen **microservicios** | ✅ **Resuelta el 2026-12-06** (D-A7-09): Administración agrupa Identidad y Acceso y Calendario. `Autorizar` es la validación del JWT en cada API más la consulta a `/internos/autorizacion` de Administración |

## 3. Pendientes con otras áreas (contratos)

| Con | Qué necesitamos | Detalle |
|---|---|---|
| Todas (1–6) | Llamar `ServicioDeAutorizacion.Autorizar` en cada caso de uso | [09](09-servicio-de-autorizacion.md) |
| Todas (1–5) | No cancelar trabajo en curso al recibir `PeriodoActualCambiado` | RN-24, I-CA5 |
| Área 2 | Usar `DeclararConflictoDeInteres` de Identidad y Acceso en la HU-17; reaccionar a `UsuarioDesactivado` anulando evaluaciones | D-A7-03 |
| Área 3 | Consulta de programa de un recurso y su responsable; publicar `OfertaDeBecaAceptada` | `IConsultaDeProgramas` |
| Áreas 1, 3, 5 | Responder si un periodo tiene programas, ciclos o becas ligados | `IConsultaDeUsoDePeriodo` |
| Área 4 | Decidir dónde vive el OTP de operaciones sensibles. **Propuesta:** Identidad y Acceso ofrece `SolicitarCodigoDeOperacion(usuario, operacion)` y `VerificarCodigoDeOperacion(...)`; el Área 4 lo usa en HU-41, HU-43, HU-48 | Hoy no hay HU en el Área 7 que lo cubra; no se especificó para no invadir el Área 4 |
| Área 6 | Alojar la `ProyeccionDeIndicadores`; enviar los avisos de cuenta; registrar en la bitácora | D-A7-02 |
| Todas | Nombres de los claims de Keycloak que viajan en el JWT (el Área 2 lo dejó pendiente en D-A2) | — |

## 4. Preguntas abiertas

- Cómo impedir que dos desactivaciones simultáneas dejen a la Fundación sin Dirección (son dos agregados `Usuario` distintos; ver [16](16-consistencia-y-concurrencia.md)).
- Cómo reintentar una llamada fallida a Keycloak (cerrar sesiones, invitar, restablecer el segundo factor).
- Procedimiento de recuperación si se pierde el dispositivo del segundo factor de la única Dirección (el `design.md` recomienda mantener al menos dos usuarios de Dirección).
