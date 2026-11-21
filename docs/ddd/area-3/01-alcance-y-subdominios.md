# 01 · Alcance y subdominios

## Alcance del área

El Área 3 gestiona **el dinero y la promesa** de la Fundación: con qué programas cuenta, quién los financia, en qué universidades aplican, y cómo una postulación seleccionada se convierte en una beca aceptada.

- **Antes de las postulaciones:** la Dirección registra el programa con sus aportes (presupuesto), el Coordinador lo configura (elegibilidad, permanencia, renovación, plazos) y la Dirección lo aprueba. Solo un programa **Vigente** admite ciclos de postulación (Área 1).
- **Durante toda la vida del programa:** el presupuesto total, comprometido, desembolsado y disponible, y el cupo libre, se calculan aquí. Cualquier compromiso de dinero (oferta, renovación) **reserva** primero en este contexto.
- **Al seleccionar postulantes:** con el ranking emitido (Área 2), el Coordinador emite la oferta y su carta de otorgamiento; el postulante la acepta o rechaza; si nadie responde, expira. Al aceptar nace el **Becario** y la **Beca** (cuyo dueño es el Área 5).
- **Antes del primer desembolso:** si el programa lo exige, el becario carga el compromiso firmado y el Coordinador lo aprueba. Sin compromiso aprobado no hay desembolsos (Área 4).

**La postulación no es de esta área.** El estado `Otorgada` de la postulación lo cambia el contexto de Postulación (Área 1) al recibir `OfertaDeBecaEmitida`. **La beca tampoco:** este contexto publica los hechos que la crean y la activan.

| HU | Requirement OpenSpec | RF |
|---|---|---|
| HU-26 | Registrar un programa de becas | RF-11 |
| HU-27 | Configurar elegibilidad, permanencia y renovación del programa | RF-11 (y RF-14, RF-25, RF-26, RF-27) |
| HU-28 | Aprobar la configuración del programa | RF-11 |
| HU-29 | Registrar donantes y sus aportes | RF-13 |
| HU-30 | Registrar una universidad aliada y su convenio | RF-14 |
| HU-31 | Actualizar el costo de matrícula de referencia por periodo | RF-14 |
| HU-32 | Consultar el presupuesto y el cupo disponibles del programa | RF-12 |
| HU-33 | Validar y reservar presupuesto y cupo antes de comprometer | RF-12 (y RF-11) |
| HU-34 | Emitir la oferta y la carta de otorgamiento | RF-15 |
| HU-35 | Responder la oferta de beca | RF-16 |
| HU-36 | Expirar la oferta no respondida | RF-15, RF-16 |
| HU-37 | Cargar el compromiso firmado | RF-17 |
| HU-38 | Revisar el compromiso firmado | RF-17 |
| HU-39 | Consultar el historial de becas | RF-18 |

Fuera de esta área: publicar el ciclo de postulación (HU-03, Área 1, que gana la precondición "programa Vigente"), la regla de no doble beneficio al postular (HU-02, Área 1), el ranking y la lista de espera (HU-20 a HU-25, Área 2), la programación y el pago de desembolsos y los datos de pago del becario (Área 4), los estados de la beca después de Activa, la renovación y la permanencia (Área 5), los recordatorios previos a los vencimientos (RF-30, Área 6) y las cuentas, tipos de usuario y conflictos de interés del Coordinador (Área 7).

## Subdominios

*Pregunta guía de la clase: si esta pieza fuera igual a la de la competencia, ¿el negocio perdería algo?*

| Pieza | Tipo | Por qué | Qué hacer |
|---|---|---|---|
| Presupuesto del programa: total derivado de aportes, comprometido, desembolsado, disponible y cupo; reserva atómica | **Core** | Es la promesa a los donantes: "visibilidad en tiempo real del presupuesto" (objetivo del PRD) y "ningún otorgamiento ni desembolso supera el presupuesto" (RN-04). Un error aquí compromete dinero que no existe. | Modelo rico en `ProgramaDeBeca`, invariante "disponible ≥ 0" protegida en un solo lugar, pruebas por CA y de concurrencia. |
| Otorgamiento: oferta, carta, aceptación, expiración | **Core** | Es el momento en que la Fundación se compromete legalmente con un estudiante. Reglas de plazo (hora del servidor), no doble beneficio y todo-o-nada. | Agregado `OfertaDeBeca` con máquina de estados. |
| Compromiso del becario | **Core** | Habilita o bloquea el dinero (RN-17). Es simple, pero su ausencia rompe el control de desembolsos. | Agregado chico con máquina de estados; sin firma electrónica ni lectura de PDF (directriz del 22-oct). |
| Configuración del programa (elegibilidad, permanencia, renovación, plazos) | **Core** | Define a quién se otorga y qué debe cumplir el becario; la consumen las Áreas 1, 4 y 5. | Parte del agregado `ProgramaDeBeca`, publicada como lenguaje publicado (`IConfiguracionDelPrograma`). |
| Donantes | **Soporte** | Registro con identificación única y contacto; necesario para el reporte de impacto (Área 6), pero no diferencia. | Agregado simple. |
| Universidades aliadas, convenios y costos de matrícula de referencia | **Soporte** | Catálogo con vigencia y valores históricos por periodo. Importa no reescribir el pasado (RD-10). | Agregado simple con historial; proceso programado de vencimiento. |
| Historial de becas | **Soporte** | Consulta para trayectorias y no doble beneficio; sin reglas que cambien estado. | Modelo de lectura (CQRS), sin agregado. |
| Carta de otorgamiento en PDF y almacenamiento | **Genérico** | Lo resuelve cualquier generador de PDF; los archivos van a Firebase (RN-13). | Puertos `IGeneradorDeCartaDeOtorgamiento` e `IAlmacenDeDocumentos`. |
| Notificaciones | **Genérico** | Correo y avisos. | Se delega a Comunicaciones (Área 6) por outbox. |
| Identidad, roles, 2FA y OTP | **Genérico** | Inicio de sesión con segundo factor. | Keycloak (Área 7); aquí solo se consume el JWT. |
| Bitácora de auditoría | **Soporte** | Exigida (RN-03, RF-35), pero no diferencia. | Bitácora del servicio en la misma transacción; el Área 6 la consolida. |

> La clasificación depende de la estrategia, no de la tecnología (Clase 08, slide 8).
