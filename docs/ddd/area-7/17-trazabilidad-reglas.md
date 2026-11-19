# 17 · Trazabilidad de reglas

Se usa la numeración del documento del equipo (RN = regla del negocio derivada del PRD; RD = regla de diseño decidida por el equipo). Para cada regla: **dónde se protege** (agregado o servicio) y **con qué invariante**. Una regla que no tiene dueño en el modelo es una regla que nadie cumple.

## 1. Reglas que aplican al Área 7

| ID | Regla | Fuente | Dónde se protege | Invariantes |
|---|---|---|---|---|
| RN-02 | Quien declara conflicto con un postulante no participa en su evaluación ni decide sobre su caso | PRD (reglas transversales), RF-39 | `ConflictoDeInteres` + `ServicioDeAutorizacion` paso 6 | I-CI1 a I-CI4 (y I-C6 en las consultas del Área 6) |
| RN-03 | Toda decisión o cambio de estado queda en la bitácora | PRD, RF-35 | Cada caso de uso llama `IBitacora.Registrar` (núcleo compartido del Área 6) | I-B1 a I-B5 (Área 6) |
| RN-12 | Coordinadores, finanzas, Dirección y comité verifican su identidad con un segundo factor al iniciar sesión | Restricción técnica del cliente | `TipoDeUsuario.RequiereSegundoFactor` + `ServicioDeAutorizacion` paso 2 + proveedor de identidad | `RequiereSegundoFactor` no editable (D-A7-07) |
| RN-23 | Las consultas pesadas (panel) no afectan las operaciones diarias | RF-40, RNF procesamiento en segundo plano | `ProyeccionDeIndicadores` separada de los datos transaccionales | — |
| RN-24 | Solo un periodo es el actual; los anteriores siguen consultables; cambiar de periodo no interrumpe renovaciones en curso | RF-38 | `CalendarioAcademico` + obligación de consumidores | I-CA1 a I-CA5 |
| RN-25 | Un evaluador no ve puntuaciones de otros evaluadores; el equipo financiero no modifica rúbricas | RF-37 | `ServicioDeAutorizacion` (campos visibles) + `CatalogoDeIncompatibilidades` | I-T1 |
| RD-15 | Estado activo = Otorgada, Activa, Suspendida, Renovada | Equipo (Área 4) | `ProyeccionDeIndicadores` (becarios en riesgo) | — |
| RD-23 | Cada solicitud al servidor verifica identidad, rol y alcance; lo que la interfaz oculta también se rechaza en el servidor | Equipo (Área 7) | `ServicioDeAutorizacion` llamado por todo caso de uso | — |
| RD-24 | Hay permisos incompatibles que ningún tipo de usuario puede combinar | Equipo (Área 7) | `TipoDeUsuario` + `CatalogoDeIncompatibilidades` | I-T1 |
| RD-25 | Los datos socioeconómicos solo los ven el propio postulante y quien evalúa o decide sobre su postulación | Equipo (Área 7), RNF confidencialidad | `PoliticaDeCamposSensibles` | — |

Las reglas de bitácora, notificaciones, recordatorios y reportes (RN-13, RN-14, RN-22, RD-05, RD-20 a RD-22) son del Área 6: ver [`area-6/18-trazabilidad-reglas.md`](../area-6/18-trazabilidad-reglas.md).

## 2. Reglas nuevas propuestas (RD-32 a RD-35)

Salen de decisiones tomadas al modelar; conviene agregarlas al catálogo del documento del equipo. (RD-26 a RD-31 son del Área 6.)

| ID | Regla propuesta | Origen | Dónde se protege |
|---|---|---|---|
| RD-32 | Un conflicto de interés es entre personas, es irreversible y vale para los ciclos siguientes | HU-79, HU-17 | `ConflictoDeInteres` (I-CI1, I-CI3) |
| RD-33 | Siempre existe al menos un usuario Activo de Dirección, y el tipo Dirección conserva gestionar usuarios y tipos | HU-75 FA-5, HU-76 FA-4 | `GuardianDeDireccion`, `TipoDeUsuario` (I-U4, I-T2) |
| RD-34 | Un acceso denegado responde igual exista o no el recurso | HU-77 FA-2, CA-77.4 | `ServicioDeAutorizacion` |
| RD-35 | Los periodos académicos tienen código `AAAA-N` único y no se solapan | HU-78 | `CalendarioAcademico` (I-CA2) |

## 3. Acciones del Área 7 que exigen justificación en la bitácora

`PermisosDeUsuarioCambiados` (motivo opcional, pero se guarda anterior y nuevo), `UsuarioDesactivado` (motivo), `ConflictoDeInteresDeclarado` (causa y explicación), `ResponsableReasignado`, `PeriodoActualCambiado` (solo si es anticipado). La lista completa de todas las áreas está en [`area-6/18`](../area-6/18-trazabilidad-reglas.md) §3.

## 4. Datos sensibles que protege la autorización

| Dato | Puede verlo | Cómo lo garantiza el Área 7 |
|---|---|---|
| Ingreso familiar, composición familiar | Propio postulante; quien evalúa o decide (RD-25) | `PoliticaDeCamposSensibles` en el paso 7 de `Autorizar` |
| Puntuaciones de otros evaluadores | Coordinador; evaluadores tras el cierre de la revisión | Campos visibles: un evaluador solo recibe **su** evaluación (CA-77.7) |
| Contraseña, secreto 2FA | Nadie (proveedor de identidad) | Nunca entran al modelo ni a los eventos |

## 5. Invariante → prueba

Cada criterio de aceptación tiene una prueba nombrada con su número (por ejemplo `CA_75_7_No_se_desactiva_al_ultimo_usuario_de_Direccion`). Las invariantes I-U*, I-T*, I-CI* e I-CA* se prueban en el dominio sin infraestructura (ver [18](18-arquitectura-hexagonal-y-antipatrones.md) §5).
