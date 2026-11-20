# 18 · Trazabilidad de reglas

Se usa la numeración del documento del equipo (RN = regla del negocio derivada del PRD; RD = regla de diseño decidida por el equipo). Para cada regla: **dónde se protege** (agregado o servicio) y **con qué invariante**. Una regla que no tiene dueño en el modelo es una regla que nadie cumple.

## 1. Reglas que aplican al Área 6

| ID | Regla | Fuente | Dónde se protege | Invariantes |
|---|---|---|---|---|
| RN-03 | Toda decisión o cambio de estado queda en la bitácora con actor, fecha y hora, acción y justificación; no se edita ni se elimina | PRD (reglas transversales, RNF trazabilidad), RF-35 | `RegistroDeBitacora` (núcleo compartido) | I-B1 a I-B5 |
| RN-13 | Los documentos se guardan en el servicio de archivos existente (Firebase) | Restricción del cliente | Puerto `IAlmacenDeArchivos` (adjuntos de consultas, PDF de impacto, ZIP de auditoría) | — |
| RN-14 | Las tareas con fecha límite no se extienden | PRD RF-02, RF-24, RF-26 | Los plazos los define el área de origen; Comunicaciones solo recuerda | I-P1 a I-P3 |
| RN-22 | Los reportes a donantes usan datos agregados o anonimizados, salvo consentimiento explícito del becario | RF-33 | `ConsentimientoDePresentacion`, `ReporteDeImpacto`, `PoliticaDeAnonimizacion` | I-CO1 a I-CO5, I-RI1 a I-RI3 |
| RN-23 | Las consultas pesadas (consolidado, exportaciones) no afectan las operaciones diarias | RF-34, RNF procesamiento en segundo plano | Proyecciones CQRS separadas; exportaciones en segundo plano | I-E1 |
| RD-05 | Una beca cuenta como vigente si está Otorgada, Activa, Suspendida o Renovada | Equipo (Área 1) | `ConsentimientoDePresentacion` (quién puede otorgar) | I-CO3 |
| RD-20 | Una falla de envío nunca revierte el cambio que originó la notificación; se reintenta en segundo plano | Equipo (Área 6) | `Notificacion` (envío fuera de la transacción de origen, vía outbox) | I-N3 |
| RD-21 | No se envía un recordatorio de una tarea ya cumplida | Equipo (Área 6) | `Plazo` | I-P1 |
| RD-22 | La bitácora solo admite agregar registros; un intento de editar o borrar se rechaza y queda como evento de seguridad | Equipo (Área 6) | `RegistroDeBitacora` + permisos de base de datos | I-B1, I-B5 |

Las reglas de acceso, conflictos, segundo factor y calendario (RN-02, RN-12, RN-24, RN-25, RD-23 a RD-25) son del Área 7: ver [`area-7/17-trazabilidad-reglas.md`](../area-7/17-trazabilidad-reglas.md).

## 2. Reglas nuevas propuestas (RD-26 a RD-31)

Salen de decisiones tomadas al modelar; conviene agregarlas al catálogo del documento del equipo. (RD-32 a RD-35 son del Área 7.)

| ID | Regla propuesta | Origen | Dónde se protege |
|---|---|---|---|
| RD-26 | Una notificación por evento, destinatario y tipo; un evento repetido no genera otra | HU-62 FA-5 | `Notificacion` (I-N2) |
| RD-27 | Toda notificación indica qué ocurrió y la acción esperada; "Ninguna" es un valor explícito | RF-29 | `Notificacion` (I-N1) |
| RD-28 | Una consulta Cerrada no admite mensajes; se abre una nueva sobre el mismo expediente | HU-65 FA-3 | `Consulta` (I-C2) |
| RD-29 | Un grupo con menos de 5 becarios (configurable) se agrupa en "Otras" en todo reporte para donantes | HU-68 FA-1 | `PoliticaDeAnonimizacion` (I-RI3) |
| RD-30 | La bitácora encadena un resumen criptográfico de cada registro con el anterior y se verifica a diario | HU-70 paso 3, FA-3 | `SelladorDeBitacora`, `VerificadorDeIntegridad` (I-B3) |
| RD-31 | Una decisión cuyo registro de bitácora no pudo guardarse no se confirma | HU-70 FA-1 | Transacción única (I-B2) |

## 3. Acciones que exigen justificación en la bitácora

La fábrica de `RegistroDeBitacora` rechaza estas acciones sin `Justificacion`:

- Área 7: `PermisosDeUsuarioCambiados` (motivo opcional, pero se guarda anterior y nuevo), `UsuarioDesactivado` (motivo), `ConflictoDeInteresDeclarado` (causa y explicación), `ResponsableReasignado`, `PeriodoActualCambiado` (solo si es anticipado).
- Área 3: `AporteAjustado`.
- Áreas 1–5 (según sus HU): `ResultadoNoElegibleAnulado`, `ExcepcionDeEvaluadorUnicoAutorizada`, `CasoLimiteResuelto`, `DiscrepanciaResuelta`, `BecaSuspendida`, `BecaRevocada`, `BecaReactivada`, `ConsecuenciaAjustada`, `ConsecuenciaDescartada`, `RenovacionRechazada`, `PausaRechazada`, `SolicitudTardiaAutorizada`, `DocumentoRechazado`, `CompromisoRechazado`, `ProgramaDeBecaDevuelto`.

## 4. Datos sensibles: qué nunca sale de su contexto

| Dato | Puede verlo | Nunca aparece en |
|---|---|---|
| Ingreso familiar, composición familiar | Propio postulante; quien evalúa o decide (RD-25, Área 7) | Notificaciones, reportes de impacto, consolidado, panel (salvo detalle con permiso), bitácora, paquete de auditoría, eventos |
| Identificación (cédula) | Personal con alcance | Reportes de impacto (aun con consentimiento) |
| Número de cuenta bancaria | Becario, Administrador financiero | Bitácora y paquete de auditoría (solo últimos 4 dígitos) |
| Contraseña, secreto 2FA, código OTP | Nadie (proveedor de identidad) | Cualquier registro o evento |
| Puntuaciones de otros evaluadores | Coordinador; evaluadores tras el cierre de la revisión | Vista del evaluador antes del cierre |

## 5. Invariante → prueba

Cada criterio de aceptación tiene una prueba nombrada con su número (por ejemplo `CA_70_4_Falla_al_guardar_el_registro_no_confirma_la_decision`). Las invariantes I-N*, I-P*, I-C*, I-CO*, I-RI*, I-B* e I-E* se prueban en el dominio sin infraestructura (ver [19](19-arquitectura-hexagonal-y-antipatrones.md) §5).
