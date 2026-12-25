# Índice maestro de trazabilidad — RF, HU, OpenSpec y microservicios

> Índice unificado de trazabilidad de ASCENSO verificado contra las fuentes reales del repositorio: `docker-compose.yml`, `docs/historias-de-usuario-completas-ascenso.md`, `deploy/demo/excel/generar_certificacion.py`, `openspec/specs/`, `docs/arquitectura/arquitectura-general.md`, `docs/ddd/README.md`, `docs/seguridad/matriz-roles.md` y las rutas reales de `src/Web/src/app/**/page.tsx`. No contiene secretos ni credenciales.

## 1. Resumen cuantitativo verificado

- **7 áreas funcionales** → **8 microservicios .NET 8** (`:5001` a `:5008`) + **1 API Gateway YARP** (`:5000`) + **1 Portal Web React 19 / Next.js 16** (`:3000`, **76 rutas `page.tsx`** en `src/Web/src/app/`).
- **40 Requisitos Funcionales** (`RF-01` a `RF-40`) → **80 Historias de Usuario** (`HU-01` a `HU-80`) → **25 especificaciones OpenSpec** vigentes en `openspec/specs/`.
- **321 acciones HTTP** en los 8 microservicios, **0 endpoints internos anónimos** y **0 endpoints con solo `[Authorize]`** (ver [matriz de roles, endpoints y menú](seguridad/matriz-roles.md)).
- Los RF `RF-01`, `RF-16`, `RF-25`, `RF-26`, `RF-27` y `RF-39` aparecen en más de un área; los **40 RF únicos quedan cubiertos** entre las 80 HU. `HU-41` se asocia a `RF-19`/`RF-20` por la restricción técnica de OTP y `HU-74` a `RF-37` por la restricción técnica de 2FA.

### Tabla resumen por área (Áreas 1 a 7)

| Área funcional | RF cubiertos | Rango / HUs | Microservicio(s) y puerto | Specs OpenSpec | Documentación DDD |
|---|---|---|---|---|---|
| **Área 1 · Postulaciones** | `RF-01`–`RF-05` | `HU-01`–`HU-13` (13) | Postulaciones `:5001` | [postulaciones](../openspec/specs/postulaciones/spec.md) | [README Área 1](ddd/area-1/README.md) |
| **Área 2 · Evaluación y Comité** | `RF-06`–`RF-10`, `RF-16`, `RF-39` | `HU-14`–`HU-25` (12) | Evaluación `:5002` | [evaluacion](../openspec/specs/evaluacion/spec.md) | [README Área 2](ddd/area-2/README.md) |
| **Área 3 · Programas, Fondos y Otorgamiento** | `RF-11`–`RF-18`, `RF-25`–`RF-27` | `HU-26`–`HU-39` (14) | Programas `:5003` | [programas-y-fondos](../openspec/specs/programas-y-fondos/spec.md) | [README Área 3](ddd/area-3/README.md) |
| **Área 4 · Desembolsos y Pagos** | `RF-19`, `RF-20`, `RF-23` | `HU-40`–`HU-44`, `HU-49`–`HU-50` (7) | Desembolsos `:5004` | [desembolsos](../openspec/specs/desembolsos/spec.md) | [README Área 4](ddd/area-4/README.md) |
| **Área 5 · Gestión de la Beca** | `RF-21`, `RF-22`, `RF-24`–`RF-28` | `HU-45`–`HU-48`, `HU-51`–`HU-61` (15) | Gestión de Becas `:5005` (HU-46 en Desembolsos `:5004`) | [seguimiento](../openspec/specs/seguimiento/spec.md), [desembolsos](../openspec/specs/desembolsos/spec.md) | [README Área 5](ddd/area-5/README.md) |
| **Área 6 · Comunicaciones, Reportería y Cumplimiento** | `RF-29`–`RF-36` | `HU-62`–`HU-72` (11) | Comunicaciones `:5006` y Reportería `:5008` | [notificaciones](../openspec/specs/notificaciones/spec.md), [recordatorios](../openspec/specs/recordatorios/spec.md), [consultas](../openspec/specs/consultas/spec.md), [consentimiento-de-presentacion](../openspec/specs/consentimiento-de-presentacion/spec.md), [reporte-de-impacto](../openspec/specs/reporte-de-impacto/spec.md), [reporte-institucional](../openspec/specs/reporte-institucional/spec.md), [bitacora-de-auditoria](../openspec/specs/bitacora-de-auditoria/spec.md), [exportacion-para-auditoria](../openspec/specs/exportacion-para-auditoria/spec.md) | [README Área 6](ddd/area-6/README.md) |
| **Área 7 · Administración General** | `RF-01`, `RF-37`–`RF-40` | `HU-73`–`HU-80` (8) | Administración `:5007` (HU-80 en Reportería `:5008`) | [cuentas-y-autenticacion](../openspec/specs/cuentas-y-autenticacion/spec.md), [identidad-y-acceso](../openspec/specs/identidad-y-acceso/spec.md), [usuarios-internos](../openspec/specs/usuarios-internos/spec.md), [tipos-de-usuario](../openspec/specs/tipos-de-usuario/spec.md), [control-de-acceso](../openspec/specs/control-de-acceso/spec.md), [calendario-academico](../openspec/specs/calendario-academico/spec.md), [conflictos-de-interes](../openspec/specs/conflictos-de-interes/spec.md), [panel-de-indicadores](../openspec/specs/panel-de-indicadores/spec.md) | [README Área 7](ddd/area-7/README.md) |

> Las 25 spec de `openspec/specs/` quedan cubiertas entre las tablas de áreas y la sección 3 de capacidades transversales (`api-gateway`, `contratos-interareas-areas6-7`, `demo-seed-negocio`, `web-frontend`).

## 2. Matriz maestra de las 80 Historias de Usuario (HU-01 a HU-80)

Cada fila enlaza a la **spec OpenSpec principal** de la HU. La columna **Pantalla / Ruta Web** usa rutas reales verificadas en `src/Web/src/app/`; cuando la capacidad es una integración interna, un job o una validación transversal se indica **Backend / API / Proceso programado**.

### Área 1 · Postulaciones (`HU-01` a `HU-13`)

| HU | RF | Título / Capacidad | Spec OpenSpec | Microservicio | Pantalla / Ruta Web |
|---|---|---|---|---|---|
| HU-01 | RF-01 | Registrar el perfil de postulante | [postulaciones](../openspec/specs/postulaciones/spec.md) | Postulaciones `:5001` | `/mi-perfil` |
| HU-02 | RF-01 | Verificar el no doble beneficio al iniciar una postulación | [postulaciones](../openspec/specs/postulaciones/spec.md) | Postulaciones `:5001` | `/convocatorias/[id]` (acción Postular) |
| HU-03 | RF-02 | Publicar la convocatoria de un ciclo de postulación | [postulaciones](../openspec/specs/postulaciones/spec.md) | Postulaciones `:5001` | `/programas/[id]/nuevo-ciclo` |
| HU-04 | RF-02 | Consultar las convocatorias abiertas | [postulaciones](../openspec/specs/postulaciones/spec.md) | Postulaciones `:5001` | `/convocatorias` · `/convocatorias/[id]` |
| HU-05 | RF-02, RF-03 | Crear y enviar una postulación dentro de la ventana | [postulaciones](../openspec/specs/postulaciones/spec.md) | Postulaciones `:5001` | `/postulacion/[id]` (envío) |
| HU-06 | RF-03 | Cargar los documentos de soporte | [postulaciones](../openspec/specs/postulaciones/spec.md) | Postulaciones `:5001` | `/postulacion/[id]` |
| HU-07 | RF-03, RF-04 | Pasar las postulaciones a En verificación al cerrar el ciclo | [postulaciones](../openspec/specs/postulaciones/spec.md) | Postulaciones `:5001` | Backend / API / Proceso programado (Hangfire `abrir-y-cerrar-ciclos`; reproceso M2M) |
| HU-08 | RF-03 | Verificar los documentos de una postulación | [postulaciones](../openspec/specs/postulaciones/spec.md) | Postulaciones `:5001` | `/postulacion/verificacion` |
| HU-09 | RF-03 | Reemplazar un documento rechazado | [postulaciones](../openspec/specs/postulaciones/spec.md) | Postulaciones `:5001` | `/postulacion/[id]` |
| HU-10 | RF-03, RF-04 | Verificar automáticamente la completitud documental | [postulaciones](../openspec/specs/postulaciones/spec.md) | Postulaciones `:5001` | Backend / API / Proceso programado (Hangfire `resolver-completitud-vencida`) |
| HU-11 | RF-04 | Anular el resultado No elegible en un caso límite | [postulaciones](../openspec/specs/postulaciones/spec.md) | Postulaciones `:5001` | `/postulacion/verificacion` |
| HU-12 | RF-01, RF-03, RF-04 | Consultar el estado de mi postulación | [postulaciones](../openspec/specs/postulaciones/spec.md) | Postulaciones `:5001` | `/postulacion` · `/postulacion/[id]` |
| HU-13 | RF-05 | Retirar voluntariamente una postulación | [postulaciones](../openspec/specs/postulaciones/spec.md) | Postulaciones `:5001` | `/postulacion/[id]` |

### Área 2 · Evaluación y Comité (`HU-14` a `HU-25`)

| HU | RF | Título / Capacidad | Spec OpenSpec | Microservicio | Pantalla / Ruta Web |
|---|---|---|---|---|---|
| HU-14 | RF-06 | Conformar el comité evaluador del programa | [evaluacion](../openspec/specs/evaluacion/spec.md) | Evaluación `:5002` | `/evaluacion/comite` |
| HU-15 | RF-07 | Configurar la rúbrica de evaluación del ciclo | [evaluacion](../openspec/specs/evaluacion/spec.md) | Evaluación `:5002` | `/evaluacion/rubrica` |
| HU-16 | RF-06 | Asignar postulaciones a evaluadores | [evaluacion](../openspec/specs/evaluacion/spec.md) | Evaluación `:5002` | `/evaluacion/asignaciones` |
| HU-17 | RF-06, RF-39 | Declarar conflicto de interés antes de evaluar | [evaluacion](../openspec/specs/evaluacion/spec.md) | Evaluación `:5002` | `/evaluacion/mis-evaluaciones` |
| HU-18 | RF-08 | Registrar la evaluación de una postulación | [evaluacion](../openspec/specs/evaluacion/spec.md) | Evaluación `:5002` | `/evaluacion/mis-evaluaciones/[evaluacionId]` |
| HU-19 | RF-08 | Cerrar el periodo de revisión del ciclo | [evaluacion](../openspec/specs/evaluacion/spec.md) | Evaluación `:5002` | `/evaluacion/revision` |
| HU-20 | RF-09 | Consolidar las puntuaciones y emitir el ranking | [evaluacion](../openspec/specs/evaluacion/spec.md) | Evaluación `:5002` | `/evaluacion/ranking` |
| HU-21 | RF-09 | Detectar discrepancia entre evaluadores | [evaluacion](../openspec/specs/evaluacion/spec.md) | Evaluación `:5002` | `/evaluacion/ranking` |
| HU-22 | RF-09 | Resolver una discrepancia | [evaluacion](../openspec/specs/evaluacion/spec.md) | Evaluación `:5002` | `/evaluacion/ranking` |
| HU-23 | RF-10 | Resolver empates y casos límite en la línea de corte | [evaluacion](../openspec/specs/evaluacion/spec.md) | Evaluación `:5002` | `/evaluacion/ranking` |
| HU-24 | RF-10, RF-16 | Conformar y usar la lista de espera | [evaluacion](../openspec/specs/evaluacion/spec.md) | Evaluación `:5002` | `/evaluacion/lista-de-espera` |
| HU-25 | RF-10 | Cerrar la lista de espera y pasar a Rechazada | [evaluacion](../openspec/specs/evaluacion/spec.md) | Evaluación `:5002` | Backend / API / Proceso programado (Hangfire `evaluacion-cerrar-listas-espera-vencidas`) · `/evaluacion/lista-de-espera` |

### Área 3 · Programas, Fondos y Otorgamiento (`HU-26` a `HU-39`)

| HU | RF | Título / Capacidad | Spec OpenSpec | Microservicio | Pantalla / Ruta Web |
|---|---|---|---|---|---|
| HU-26 | RF-11 | Registrar un programa de becas | [programas-y-fondos](../openspec/specs/programas-y-fondos/spec.md) | Programas `:5003` | `/programas/nuevo` · `/programas/[id]/editar` |
| HU-27 | RF-11, RF-14, RF-25, RF-26, RF-27 | Configurar elegibilidad, permanencia y renovación del programa | [programas-y-fondos](../openspec/specs/programas-y-fondos/spec.md) | Programas `:5003` | `/programas/[id]/configuracion` |
| HU-28 | RF-11 | Aprobar la configuración del programa | [programas-y-fondos](../openspec/specs/programas-y-fondos/spec.md) | Programas `:5003` | `/programas/aprobaciones` · `/programas/aprobaciones/[id]` |
| HU-29 | RF-13 | Registrar donantes y sus aportes | [programas-y-fondos](../openspec/specs/programas-y-fondos/spec.md) | Programas `:5003` | `/programas/donantes` · `/programas/donantes/[id]` · `/programas/[id]` |
| HU-30 | RF-14 | Registrar una universidad aliada y su convenio | [programas-y-fondos](../openspec/specs/programas-y-fondos/spec.md) | Programas `:5003` | `/programas/universidades` · `/programas/universidades/nueva` · `/programas/universidades/[id]` |
| HU-31 | RF-14 | Actualizar el costo de matrícula de referencia por periodo | [programas-y-fondos](../openspec/specs/programas-y-fondos/spec.md) | Programas `:5003` | `/programas/universidades/[id]` |
| HU-32 | RF-12 | Consultar el presupuesto y el cupo disponibles del programa | [programas-y-fondos](../openspec/specs/programas-y-fondos/spec.md) | Programas `:5003` | `/programas/[id]` |
| HU-33 | RF-11, RF-12 | Validar y reservar presupuesto y cupo antes de comprometer | [programas-y-fondos](../openspec/specs/programas-y-fondos/spec.md) | Programas `:5003` | Backend / API (M2M) · `/programas/[id]` |
| HU-34 | RF-15 | Emitir la oferta y la carta de otorgamiento | [programas-y-fondos](../openspec/specs/programas-y-fondos/spec.md) | Programas `:5003` | `/programas/[id]/ofertas` · `/programas/[id]` |
| HU-35 | RF-16 | Responder la oferta de beca | [programas-y-fondos](../openspec/specs/programas-y-fondos/spec.md) | Programas `:5003` | `/programas/mi-oferta` · `/programas/mi-oferta/[id]` |
| HU-36 | RF-15, RF-16 | Expirar la oferta no respondida | [programas-y-fondos](../openspec/specs/programas-y-fondos/spec.md) | Programas `:5003` | Backend / API / Proceso programado (Hangfire `programas-expirar-ofertas`) |
| HU-37 | RF-17 | Cargar el compromiso firmado | [programas-y-fondos](../openspec/specs/programas-y-fondos/spec.md) | Programas `:5003` | `/programas/mi-compromiso/[becaId]` |
| HU-38 | RF-17 | Revisar el compromiso firmado | [programas-y-fondos](../openspec/specs/programas-y-fondos/spec.md) | Programas `:5003` | `/programas/compromisos` |
| HU-39 | RF-18 | Consultar el historial de becas | [programas-y-fondos](../openspec/specs/programas-y-fondos/spec.md) | Programas `:5003` | `/programas/historial` |

### Área 4 · Desembolsos y Pagos (`HU-40` a `HU-44`, `HU-49`, `HU-50`)

| HU | RF | Título / Capacidad | Spec OpenSpec | Microservicio | Pantalla / Ruta Web |
|---|---|---|---|---|---|
| HU-40 | RF-19, RF-20 | Registrar los datos de pago del becario | [desembolsos](../openspec/specs/desembolsos/spec.md) | Desembolsos `:5004` | `/desembolsos/mi-beca/datos-de-pago` |
| HU-41 | RF-19, RF-20 (restricción técnica OTP) | Modificar los datos de pago con código de un solo uso | [desembolsos](../openspec/specs/desembolsos/spec.md) | Desembolsos `:5004` | `/desembolsos/mi-beca/datos-de-pago` · `/desembolsos/becarios/[becarioId]/datos-de-pago` |
| HU-42 | RF-19 | Programar el calendario de desembolsos | [desembolsos](../openspec/specs/desembolsos/spec.md) | Desembolsos `:5004` | `/desembolsos` |
| HU-43 | RF-20 | Confirmar un desembolso pagado con código de un solo uso | [desembolsos](../openspec/specs/desembolsos/spec.md) | Desembolsos `:5004` | `/desembolsos` |
| HU-44 | RF-20 | Registrar un desembolso fallido o devuelto y reprogramarlo | [desembolsos](../openspec/specs/desembolsos/spec.md) | Desembolsos `:5004` | `/desembolsos` |
| HU-49 | RF-19, RF-20 | Consultar mi calendario y el estado de mis desembolsos | [desembolsos](../openspec/specs/desembolsos/spec.md) | Desembolsos `:5004` | `/desembolsos/mi-beca` |
| HU-50 | RF-23 | Generar el reporte de estado financiero por programa | [desembolsos](../openspec/specs/desembolsos/spec.md) | Desembolsos `:5004` | `/desembolsos/reportes` |

### Área 5 · Gestión de la Beca (`HU-45` a `HU-48`, `HU-51` a `HU-61`)

| HU | RF | Título / Capacidad | Spec OpenSpec | Microservicio | Pantalla / Ruta Web |
|---|---|---|---|---|---|
| HU-45 | RF-21 | Suspender una beca | [seguimiento](../openspec/specs/seguimiento/spec.md) | Gestión de Becas `:5005` (eventos a Desembolsos `:5004`) | `/seguimiento/becas/[becaId]` |
| HU-46 | RF-21 | Alertar la fecha de revisión de una suspensión | [desembolsos](../openspec/specs/desembolsos/spec.md) | Desembolsos `:5004` | `/desembolsos/alertas-suspension` |
| HU-47 | RF-21, RF-27 | Reactivar una beca suspendida | [seguimiento](../openspec/specs/seguimiento/spec.md) | Gestión de Becas `:5005` (+ Desembolsos `:5004`) | `/seguimiento/becas/[becaId]` |
| HU-48 | RF-22 | Revocar una beca con código de un solo uso | [seguimiento](../openspec/specs/seguimiento/spec.md) | Gestión de Becas `:5005` (+ Desembolsos `:5004`) | `/seguimiento/becas/[becaId]` |
| HU-51 | RF-24 | Entregar el reporte académico del periodo | [seguimiento](../openspec/specs/seguimiento/spec.md) | Gestión de Becas `:5005` | `/seguimiento/mi-beca/reportes` |
| HU-52 | RF-24 | Recibir el reporte académico desde la universidad aliada | [seguimiento](../openspec/specs/seguimiento/spec.md) | Gestión de Becas `:5005` | Backend / API (Push M2M directo a `:5005`, Mock Universidad Aliada) |
| HU-53 | RF-24 | Alertar el reporte académico no entregado | [seguimiento](../openspec/specs/seguimiento/spec.md) | Gestión de Becas `:5005` | Backend / API / Proceso programado (Hangfire diario de alertas de reporte) · `/seguimiento/mi-beca/reportes` |
| HU-54 | RF-25 | Evaluar el cumplimiento de las condiciones de permanencia | [seguimiento](../openspec/specs/seguimiento/spec.md) | Gestión de Becas `:5005` | `/seguimiento/mi-beca/permanencia` · `/seguimiento/becas/[becaId]` |
| HU-55 | RF-25 | Aplicar la consecuencia por incumplimiento | [seguimiento](../openspec/specs/seguimiento/spec.md) | Gestión de Becas `:5005` | `/seguimiento/incumplimientos` |
| HU-56 | RF-26 | Solicitar la renovación de la beca | [seguimiento](../openspec/specs/seguimiento/spec.md) | Gestión de Becas `:5005` | `/seguimiento/mi-beca/renovaciones` |
| HU-57 | RF-26 | Evaluar la solicitud de renovación | [seguimiento](../openspec/specs/seguimiento/spec.md) | Gestión de Becas `:5005` | `/seguimiento/renovaciones` |
| HU-58 | RF-26 | Concluir las becas sin renovación o con la duración cumplida | [seguimiento](../openspec/specs/seguimiento/spec.md) | Gestión de Becas `:5005` | Backend / API / Proceso programado (Hangfire de cierre de renovaciones) · `/seguimiento/becas/[becaId]` |
| HU-59 | RF-27 | Solicitar una pausa de la beca | [seguimiento](../openspec/specs/seguimiento/spec.md) | Gestión de Becas `:5005` | `/seguimiento/mi-beca/pausas` |
| HU-60 | RF-27 | Evaluar la solicitud de pausa | [seguimiento](../openspec/specs/seguimiento/spec.md) | Gestión de Becas `:5005` | `/seguimiento/pausas` |
| HU-61 | RF-28 | Consultar la línea de tiempo de la beca | [seguimiento](../openspec/specs/seguimiento/spec.md) | Gestión de Becas `:5005` | `/seguimiento/becas/[becaId]/linea-de-tiempo` · `/seguimiento` |

### Área 6 · Comunicaciones, Reportería y Cumplimiento (`HU-62` a `HU-72`)

| HU | RF | Título / Capacidad | Spec OpenSpec | Microservicio | Pantalla / Ruta Web |
|---|---|---|---|---|---|
| HU-62 | RF-29 | Notificar automáticamente los hitos del proceso | [notificaciones](../openspec/specs/notificaciones/spec.md) | Comunicaciones `:5006` | `/comunicaciones/notificaciones` (SignalR `/hubs/notificaciones`) |
| HU-63 | RF-30 | Enviar recordatorios antes de un vencimiento | [recordatorios](../openspec/specs/recordatorios/spec.md) | Comunicaciones `:5006` | `/comunicaciones/recordatorios` |
| HU-64 | RF-31 | Notificar al comité sus asignaciones y plazos | [recordatorios](../openspec/specs/recordatorios/spec.md) | Comunicaciones `:5006` | Backend / API / Proceso programado (Hangfire `comunicaciones-avisos-y-recordatorios-del-comite`) · `/comunicaciones/recordatorios` |
| HU-65 | RF-32 | Hacer una consulta a la Fundación | [consultas](../openspec/specs/consultas/spec.md) | Comunicaciones `:5006` | `/comunicaciones/consultas` · `/comunicaciones/consultas/[id]` |
| HU-66 | RF-32 | Responder y dar seguimiento a las consultas | [consultas](../openspec/specs/consultas/spec.md) | Comunicaciones `:5006` | `/comunicaciones/bandeja` · `/comunicaciones/bandeja/[id]` |
| HU-67 | RF-33 | Dar o retirar el consentimiento de presentación al donante | [consentimiento-de-presentacion](../openspec/specs/consentimiento-de-presentacion/spec.md) | Reportería `:5008` | `/reporteria/privacidad` |
| HU-68 | RF-33 | Generar y compartir el reporte de impacto para un donante | [reporte-de-impacto](../openspec/specs/reporte-de-impacto/spec.md) | Reportería `:5008` | `/reporteria/impacto` |
| HU-69 | RF-34 | Consultar el reporte consolidado institucional | [reporte-institucional](../openspec/specs/reporte-institucional/spec.md) | Reportería `:5008` | `/reporteria/consolidado` |
| HU-70 | RF-35 | Registrar la bitácora de auditoría | [bitacora-de-auditoria](../openspec/specs/bitacora-de-auditoria/spec.md) | Transversal · Reportería `:5008` | Backend / API / Proceso programado (Hangfire `reporteria-verificar-integridad-de-la-bitacora`) · `/reporteria/bitacora` |
| HU-71 | RF-35 | Consultar la bitácora de auditoría | [bitacora-de-auditoria](../openspec/specs/bitacora-de-auditoria/spec.md) | Reportería `:5008` | `/reporteria/bitacora` |
| HU-72 | RF-36 | Exportar información para auditorías externas | [exportacion-para-auditoria](../openspec/specs/exportacion-para-auditoria/spec.md) | Reportería `:5008` | `/reporteria/auditoria` |

### Área 7 · Administración General (`HU-73` a `HU-80`)

| HU | RF | Título / Capacidad | Spec OpenSpec | Microservicio | Pantalla / Ruta Web |
|---|---|---|---|---|---|
| HU-73 | RF-01, RF-37 | Crear mi cuenta e iniciar sesión | [cuentas-y-autenticacion](../openspec/specs/cuentas-y-autenticacion/spec.md) | Administración `:5007` + Keycloak `:8080` | `/crear-cuenta` · `/login` · `/recuperar-contrasena` |
| HU-74 | RF-37 (restricción técnica 2FA) | Iniciar sesión con verificación en dos pasos | [cuentas-y-autenticacion](../openspec/specs/cuentas-y-autenticacion/spec.md) | Administración `:5007` + Keycloak `:8080` | `/login` · `/identidad/seguridad` |
| HU-75 | RF-37 | Gestionar usuarios internos y evaluadores externos | [usuarios-internos](../openspec/specs/usuarios-internos/spec.md) | Administración `:5007` | `/identidad/usuarios` |
| HU-76 | RF-37 | Gestionar tipos de usuario y permisos | [tipos-de-usuario](../openspec/specs/tipos-de-usuario/spec.md) | Administración `:5007` | `/identidad/tipos-de-usuario` |
| HU-77 | RF-37 | Controlar el acceso a cada operación y dato | [control-de-acceso](../openspec/specs/control-de-acceso/spec.md) | Todos los microservicios · Administración `:5007` | Backend / API (transversal; JWT, 2FA, permiso, alcance y conflictos en todas las APIs) |
| HU-78 | RF-38 | Gestionar el calendario académico | [calendario-academico](../openspec/specs/calendario-academico/spec.md) | Administración `:5007` | `/identidad/calendario` |
| HU-79 | RF-39 | Declarar un conflicto de interés como Coordinador o Dirección | [conflictos-de-interes](../openspec/specs/conflictos-de-interes/spec.md) | Administración `:5007` | `/identidad/conflictos` · `/identidad/reasignaciones` |
| HU-80 | RF-40 | Consultar el panel de indicadores | [panel-de-indicadores](../openspec/specs/panel-de-indicadores/spec.md) | Reportería `:5008` (modelo de lectura del Área 7) | `/reporteria/indicadores` |

## 3. Capacidades transversales fuera de HU individuales

| Capacidad transversal | Spec OpenSpec | Documentación y código | Alcance |
|---|---|---|---|
| `api-gateway` | [api-gateway](../openspec/specs/api-gateway/spec.md) | [Arquitectura general](arquitectura/arquitectura-general.md) · `src/Gateway/Ascenso.Gateway.Api/` | Borde público YARP en `:5000`: enruta `/api/*` y los 3 hubs SignalR, aplica CORS, propaga `X-Correlation-Id`, expone `GET /salud` y bloquea la superficie interna/M2M/OTP con `404`. |
| `contratos-interareas-areas6-7` | [contratos-interareas-areas6-7](../openspec/specs/contratos-interareas-areas6-7/spec.md) | [Contratos y acuerdos interáreas](acuerdos/contratos-interareas-areas6-7.md) · `src/Comunicaciones/`, `src/Reporteria/`, `src/Administracion/` | Eventos, clientes M2M, rutas internas, autorización dinámica y bitácora consolidada entre las Áreas 6 y 7 y las Áreas 1 a 5. |
| `demo-seed-negocio` | [demo-seed-negocio](../openspec/specs/demo-seed-negocio/spec.md) | [Guía de preparación y semilla demo](../deploy/demo/README.md) · `deploy/demo/` | Orquestador, siembras idempotentes y verificadores de las 7 áreas, más el libro maestro de certificación de 80 HU. |
| `web-frontend` | [web-frontend](../openspec/specs/web-frontend/spec.md) | [Despliegue web](operacion/despliegue-web.md) · `src/Web/` | Portal React 19 + Next.js 16 con 76 rutas `page.tsx`, Design System, sesión Keycloak PKCE, guardias por rol/2FA, cliente HTTP tipado y pantallas de las 7 áreas. |
