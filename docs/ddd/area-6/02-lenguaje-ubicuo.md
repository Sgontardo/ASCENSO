# 02 · Lenguaje ubicuo

Regla de la clase: **una palabra, un significado, el mismo en la conversación, el documento y el código**.
Cada término indica su contexto (BC). Un mismo término puede significar cosas distintas en contextos distintos; eso está marcado.
La columna "En código" es el nombre que deben usar las clases, tablas y eventos (sin traducir al inglés, para no crear una segunda lengua).

Los términos de Identidad y Acceso y de Calendario Académico (usuario, tipo de usuario, permiso, alcance, conflicto de interés, periodo académico…) están en [`docs/ddd/area-7/02-lenguaje-ubicuo.md`](../area-7/02-lenguaje-ubicuo.md).

## 1. Términos del PRD que reutilizamos tal cual

Postulante, Becario/a, Programa de beca, Donante, Universidad aliada, Comité evaluador, Ciclo de postulación, Desembolso, Renovación, Estatus académico, Suspensión, Revocación, Lista de espera (ver Glosario del PRD). Estados de la postulación y de la beca según las Reglas Transversales del PRD y RD-15/RD-16 del equipo.

## 2. Contexto Comunicaciones

| Término | Definición | En código |
|---|---|---|
| Hito | Hecho del proceso que la persona afectada debe conocer (por ejemplo, documento rechazado). Corresponde a un evento de integración publicado por otra área | `EventoDeIntegracion` |
| Catálogo de notificaciones | Lista cerrada de hitos que generan aviso, con su destinatario, el texto de "qué ocurrió" y la acción esperada. Es el contrato entre las áreas que publican eventos y este contexto | `CatalogoDeNotificaciones` |
| Notificación | Aviso dirigido a **un** destinatario por **un** hito. Dice qué ocurrió, qué acción se espera (o "ninguna"), la fecha límite si existe y un enlace | `Notificacion` |
| Destinatario | Persona que recibe la notificación: Postulante, Becario, personal interno o Donante | `Destinatario` (VO) |
| Acción esperada | Lo que la persona debe hacer tras el aviso, con fecha límite opcional. "Ninguna" es un valor explícito, no un vacío | `AccionEsperada` (VO) |
| Canal | Vía de entrega: Correo (obligatorio), Plataforma (centro de notificaciones, siempre), otros canales activados por programa (por ejemplo, SMS) | `Canal` (enum) |
| Centro de notificaciones | Bandeja dentro de la plataforma donde aparecen las notificaciones en tiempo real | — (vista) |
| Entrega | Intento de hacer llegar una notificación por un canal; tiene estado y número de intentos | `Entrega` (entidad) |
| Estado de la notificación | **Pendiente** (creada, sin enviar), **Enviada** (el correo salió), **Fallida** (el correo falló tras agotar reintentos; sigue visible en la plataforma), **Leída** (el destinatario la abrió) | `EstadoDeNotificacion` |
| Envío masivo | Conjunto grande de notificaciones originado por un hito de ciclo (por ejemplo, cierre con miles de postulaciones). Se procesa por lotes en segundo plano | — |
| Plazo | Fecha y hora límite de una tarea que una persona tiene pendiente (responder una oferta, entregar un reporte…) | `Plazo` |
| Tarea cumplida | Un plazo cuya tarea ya se hizo; no recibe más recordatorios (RD-21) | `EstadoDePlazo.Cumplido` |
| Recordatorio | Aviso **antes** de que venza un plazo. Distinto de la **alerta**, que es **después** de vencer y pertenece a la HU de origen (HU-36, HU-46, HU-53) | `Recordatorio` |
| Antelación | Cuántos días (u horas, para el comité) antes del vencimiento se envía un recordatorio. Por defecto 7 y 2 días; comité 72 y 24 horas | `Antelacion` (VO) |
| Política de comunicación del programa | Configuración por programa: antelaciones, canales adicionales, tiempo máximo sin respuesta de una consulta | `PoliticaDeComunicacion` |
| Consulta | Conversación iniciada por un Postulante o Becario sobre **una** postulación o beca suya, atendida por el Coordinador del programa | `Consulta` |
| Mensaje | Cada texto de una consulta, con autor, fecha y hora y adjunto opcional | `Mensaje` |
| Estado de la consulta | **Abierta** (espera respuesta de la Fundación), **Respondida** (la Fundación respondió), **Cerrada** (resuelta; no admite mensajes) | `EstadoDeConsulta` |
| Derivar una consulta | El Coordinador pide al Administrador financiero que responda una consulta sobre pagos; sigue ligada al mismo expediente | `Derivar` |
| Consulta sin respuesta | Consulta Abierta por más del tiempo configurado (por defecto 2 días hábiles) | — |

## 3. Contexto Reportería e Indicadores

| Término | Definición | En código |
|---|---|---|
| Reporte de impacto | Documento para **un donante** y **un periodo** con número de becarios, perfil general, ejecución de su aporte y resultados académicos **agregados** | `ReporteDeImpacto` |
| Dato agregado | Valor calculado sobre un grupo (conteo, promedio, tasa) que no permite identificar a una persona | — |
| Grupo pequeño | Grupo (carrera, universidad) con menos becarios que el umbral (por defecto 5). Se muestra dentro de "Otras" para evitar identificar por descarte | `UmbralDeGrupoPequeno` |
| Consentimiento de presentación | Autorización explícita de un becario para aparecer de forma individual en el reporte a su donante. Sin decisión = **sin consentimiento** | `ConsentimientoDePresentacion` |
| Datos autorizados | Lo que el becario permite mostrar: nombre, universidad, carrera, promedio, testimonio. **Nunca**: ingreso familiar, composición familiar, identificación | `DatoAutorizado` (enum) |
| Perfil individual | Sección del reporte de impacto con los becarios que tienen consentimiento Otorgado, solo con sus datos autorizados | — |
| Fecha de corte | Momento al que corresponden los datos de un reporte o vista | `FechaDeCorte` |
| Reporte consolidado institucional | Vista de Dirección con postulantes, becarios activos, presupuesto gestionado y desembolsado de **todos** los programas, por periodo, universidad, carrera y programa | — (modelo de lectura) |
| Presupuesto gestionado | Suma de los aportes de los programas (RD-09) | — |
| Modelo de lectura | Copia de los datos preparada para consultar, alimentada por eventos y separada de los datos transaccionales (CQRS) | `Proyeccion…` |

Los términos del panel de indicadores (postulantes activos por ciclo, tasa de aprobación, becario en riesgo) son del Área 7: ver [`area-7/02-lenguaje-ubicuo.md`](../area-7/02-lenguaje-ubicuo.md) §4.

## 4. Contexto Auditoría y Cumplimiento

| Término | Definición | En código |
|---|---|---|
| Bitácora (de auditoría) | Registro permanente, solo de agregar, de cada decisión o cambio de estado | `Bitacora` |
| Registro de bitácora | Una entrada: fecha y hora del servidor, actor, rol, acción, entidad afectada, estado anterior y nuevo, justificación, datos relevantes enmascarados | `RegistroDeBitacora` |
| Actor | Quién hizo la acción: un usuario autenticado, o **Sistema** con el nombre del proceso programado | `Actor` (VO) |
| Acción | Nombre del evento de dominio que se registra (por ejemplo, `BecaRevocada`) | `Accion` |
| Entidad afectada | Tipo e identificador de lo que cambió (Postulación, Beca, Usuario…) | `EntidadAfectada` (VO) |
| Resumen encadenado (hash) | Resumen criptográfico de un registro que incluye el del registro anterior; si alguien altera un registro, la cadena se rompe | `Sello` |
| Verificación de integridad | Proceso diario que recalcula la cadena y alerta a Dirección si no coincide | — |
| Intento de alteración | Cualquier intento de editar o borrar un registro; se rechaza y se registra | `IntentoDeAlteracionDeBitacora` |
| Paquete de auditoría | Archivo comprimido con resumen financiero, desembolsos, aportes y documentos de soporte de un programa y periodo, para un ente externo | `ExportacionParaAuditoria` |
| Enmascarar | Mostrar solo parte de un dato sensible (por ejemplo, los últimos 4 dígitos de una cuenta) | `PoliticaDeEnmascaramiento` |

## 5. Palabras que NO se usan (y por qué)

| No usar | Usar | Motivo |
|---|---|---|
| "Log" | **Bitácora** | El log técnico (errores) es otra cosa y no es inmutable |
| "Alerta" para avisos antes del vencimiento | **Recordatorio** | Alerta es después de vencer |
| "Chat" | **Consulta** | El PRD habla de consultas con estado; el canal de tiempo real es un detalle técnico |
| "Rol" para lo que configura Dirección | **Tipo de usuario** | "Rol" se reserva para los roles fijos externos (Postulante, Becario) y para el rol del actor en la bitácora (ver Área 7) |
| "Admin" | **Dirección** o **Administrador financiero** | Son dos actores distintos del PRD |
