# 10 · Reglas de negocio e invariantes

Se usa la numeración del documento del equipo (RN = regla del negocio derivada del PRD; RD = regla de diseño decidida por el equipo). Para cada regla: **dónde se protege** (agregado o servicio) y **con qué invariante**. Una regla que no tiene dueño en el modelo es una regla que nadie cumple.

## 1. Reglas que aplican a las Áreas 6 y 7

| ID | Regla | Fuente | Dónde se protege | Invariantes |
|---|---|---|---|---|
| RN-02 | Quien declara conflicto con un postulante no participa en su evaluación ni decide sobre su caso | PRD (reglas transversales), RF-39 | `ConflictoDeInteres` + `ServicioDeAutorizacion` paso 6 | I-CI1 a I-CI4, I-C6 |
| RN-03 | Toda decisión o cambio de estado queda en la bitácora con actor, fecha y hora, acción y justificación; no se edita ni se elimina | PRD (reglas transversales, RNF trazabilidad), RF-35 | `RegistroDeBitacora` (núcleo compartido) | I-B1 a I-B5 |
| RN-12 | Coordinadores, finanzas, Dirección y comité verifican su identidad con un segundo factor al iniciar sesión | Restricción técnica del cliente | `TipoDeUsuario.RequiereSegundoFactor` + `ServicioDeAutorizacion` paso 2 + proveedor de identidad | I-T (RequiereSegundoFactor no editable) |
| RN-13 | Los documentos se guardan en el servicio de archivos existente (Firebase) | Restricción del cliente | Puerto `IAlmacenDeArchivos` (adjuntos de consultas, PDF de impacto, ZIP de auditoría) | — |
| RN-14 | Las tareas con fecha límite no se extienden | PRD RF-02, RF-24, RF-26 | Los plazos los define el área de origen; Comunicaciones solo recuerda | I-P1 a I-P3 |
| RN-22 | Los reportes a donantes usan datos agregados o anonimizados, salvo consentimiento explícito del becario | RF-33 | `ConsentimientoDePresentacion`, `ReporteDeImpacto`, `PoliticaDeAnonimizacion` | I-CO1 a I-CO5, I-RI1 a I-RI3 |
| RN-23 | Las consultas pesadas (consolidado, panel, exportaciones) no afectan las operaciones diarias | RF-34, RF-40, RNF procesamiento en segundo plano | Proyecciones CQRS separadas; exportaciones en segundo plano | I-E1 |
| RN-24 | Solo un periodo es el actual; los anteriores siguen consultables; cambiar de periodo no interrumpe renovaciones en curso | RF-38 | `CalendarioAcademico` + obligación de consumidores | I-CA1 a I-CA5 |
| RN-25 | Un evaluador no ve puntuaciones de otros evaluadores; el equipo financiero no modifica rúbricas | RF-37 | `ServicioDeAutorizacion` (campos visibles) + `CatalogoDeIncompatibilidades` | I-T1 |
| RD-05 | Una beca cuenta como vigente si está Otorgada, Activa, Suspendida o Renovada | Equipo (Área 1) | `ConsentimientoDePresentacion` (quién puede otorgar) | I-CO3 |
| RD-15 | Estado activo = Otorgada, Activa, Suspendida, Renovada | Equipo (Área 4) | `ProyeccionDeIndicadores` (becarios en riesgo) | — |
| RD-20 | Una falla de envío nunca revierte el cambio que originó la notificación; se reintenta en segundo plano | Equipo (Área 6) | `Notificacion` (envío fuera de la transacción de origen, vía outbox) | I-N3 |
| RD-21 | No se envía un recordatorio de una tarea ya cumplida | Equipo (Área 6) | `Plazo` | I-P1 |
| RD-22 | La bitácora solo admite agregar registros; un intento de editar o borrar se rechaza y queda como evento de seguridad | Equipo (Área 6) | `RegistroDeBitacora` + permisos de base de datos | I-B1, I-B5 |
| RD-23 | Cada solicitud al servidor verifica identidad, rol y alcance; lo que la interfaz oculta también se rechaza en el servidor | Equipo (Área 7) | `ServicioDeAutorizacion` llamado por todo caso de uso | — |
| RD-24 | Hay permisos incompatibles que ningún tipo de usuario puede combinar | Equipo (Área 7) | `TipoDeUsuario` + `CatalogoDeIncompatibilidades` | I-T1 |
| RD-25 | Los datos socioeconómicos solo los ven el propio postulante y quien evalúa o decide sobre su postulación | Equipo (Área 7), RNF confidencialidad | `PoliticaDeCamposSensibles` | — |

## 2. Reglas nuevas propuestas en este paquete (RD-26 en adelante)

Salen de decisiones tomadas al modelar; conviene agregarlas al catálogo del documento del equipo.

| ID | Regla propuesta | Origen | Dónde se protege |
|---|---|---|---|
| RD-26 | Una notificación por evento, destinatario y tipo; un evento repetido no genera otra | HU-62 FA-5 | `Notificacion` (I-N2) |
| RD-27 | Toda notificación indica qué ocurrió y la acción esperada; "Ninguna" es un valor explícito | RF-29 | `Notificacion` (I-N1) |
| RD-28 | Una consulta Cerrada no admite mensajes; se abre una nueva sobre el mismo expediente | HU-65 FA-3 | `Consulta` (I-C2) |
| RD-29 | Un grupo con menos de 5 becarios (configurable) se agrupa en "Otras" en todo reporte para donantes | HU-68 FA-1 | `PoliticaDeAnonimizacion` (I-RI3) |
| RD-30 | La bitácora encadena un resumen criptográfico de cada registro con el anterior y se verifica a diario | HU-70 paso 3, FA-3 | `SelladorDeBitacora`, `VerificadorDeIntegridad` (I-B3) |
| RD-31 | Una decisión cuyo registro de bitácora no pudo guardarse no se confirma | HU-70 FA-1 | Transacción única (I-B2) |
| RD-32 | Un conflicto de interés es entre personas, es irreversible y vale para los ciclos siguientes | HU-79, HU-17 | `ConflictoDeInteres` (I-CI1, I-CI3) |
| RD-33 | Siempre existe al menos un usuario Activo de Dirección, y el tipo Dirección conserva gestionar usuarios y tipos | HU-75 FA-5, HU-76 FA-4 | `GuardianDeDireccion`, `TipoDeUsuario` (I-U4, I-T2) |
| RD-34 | Un acceso denegado responde igual exista o no el recurso | HU-77 FA-2, CA-77.4 | `ServicioDeAutorizacion` |
| RD-35 | Los periodos académicos tienen código `AAAA-N` único y no se solapan | HU-78 | `CalendarioAcademico` (I-CA2) |

## 3. Acciones que exigen justificación en la bitácora

La fábrica de `RegistroDeBitacora` rechaza estas acciones sin `Justificacion`:

- Áreas 6 y 7: `PermisosDeUsuarioCambiados` (motivo opcional, pero se guarda anterior y nuevo), `UsuarioDesactivado` (motivo), `ConflictoDeInteresDeclarado` (causa y explicación), `ResponsableReasignado`, `PeriodoActualCambiado` (solo si es anticipado), `AporteAjustado`.
- Áreas 1–5 (según sus HU): `ResultadoNoElegibleAnulado`, `ExcepcionDeEvaluadorUnicoAutorizada`, `CasoLimiteResuelto`, `DiscrepanciaResuelta`, `BecaSuspendida`, `BecaRevocada`, `BecaReactivada`, `ConsecuenciaAjustada`, `ConsecuenciaDescartada`, `RenovacionRechazada`, `PausaRechazada`, `SolicitudTardiaAutorizada`, `DocumentoRechazado`, `CompromisoRechazado`, `ProgramaDeBecaDevuelto`.

## 4. Datos sensibles: qué nunca sale de su contexto

| Dato | Puede verlo | Nunca aparece en |
|---|---|---|
| Ingreso familiar, composición familiar | Propio postulante; quien evalúa o decide (RD-25) | Notificaciones, reportes de impacto, consolidado, panel (salvo detalle con permiso), bitácora, paquete de auditoría, eventos |
| Identificación (cédula) | Personal con alcance | Reportes de impacto (aun con consentimiento) |
| Número de cuenta bancaria | Becario, Administrador financiero | Bitácora y paquete de auditoría (solo últimos 4 dígitos) |
| Contraseña, secreto 2FA, código OTP | Nadie (proveedor de identidad) | Cualquier registro o evento |
| Puntuaciones de otros evaluadores | Coordinador; evaluadores tras el cierre de la revisión | Vista del evaluador antes del cierre |
