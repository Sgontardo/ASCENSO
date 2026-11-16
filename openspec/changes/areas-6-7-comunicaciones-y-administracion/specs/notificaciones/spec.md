# Spec Delta: notificaciones

## Purpose

Avisar automáticamente a postulantes, becarios, personal de la Fundación y miembros del comité cada hito del proceso de becas, indicando qué ocurrió y qué acción se espera, sin bloquear la plataforma (RF-29, RF-31; HU-62, HU-64).

## ADDED Requirements

### Requirement: Notificación por cada hito del catálogo
Por cada evento del catálogo de notificaciones publicado por las Áreas 1 a 7, el sistema MUST crear una notificación para cada destinatario definido en el catálogo para ese evento, ligada al evento de origen. (HU-62)

#### Scenario: Documento rechazado genera notificación al postulante
- **GIVEN** una postulación En verificación del postulante Ana
- **WHEN** el Coordinador rechaza su constancia de ingresos con el motivo "ilegible" y fecha límite de subsanación 2026-12-10
- **THEN** el sistema crea una notificación para Ana del tipo "Documento rechazado"

#### Scenario: Evento con varios destinatarios
- **GIVEN** una beca Activa
- **WHEN** se revoca la beca
- **THEN** el sistema crea una notificación para el Becario, otra para el Administrador financiero y otra para la Dirección

### Requirement: Contenido de la notificación
Cada notificación MUST indicar qué ocurrió, la acción esperada de la persona (o "Ninguna" de forma explícita), la fecha límite si la acción la tiene y un enlace a la pantalla correspondiente. Las notificaciones MUST NOT incluir datos socioeconómicos. (RF-29, CA-62.1)

#### Scenario: Notificación con acción y fecha límite
- **GIVEN** un documento rechazado con motivo "ilegible" y fecha límite 2026-12-10
- **WHEN** el postulante recibe el correo de la notificación
- **THEN** el correo indica qué documento se rechazó, el motivo, la acción esperada "reemplazarlo", la fecha límite 2026-12-10 y el enlace a la postulación

#### Scenario: Notificación sin acción esperada
- **GIVEN** un desembolso confirmado como Pagado
- **WHEN** el becario recibe la notificación
- **THEN** la notificación indica el desembolso realizado y la acción esperada "Ninguna"

### Requirement: Canales de entrega
El sistema MUST entregar cada notificación por correo electrónico y en el centro de notificaciones de la plataforma; si el programa del caso tiene otro canal activado, MUST entregarla también por ese canal. (RF-29, HU-62 FA-3)

#### Scenario: Canal mínimo
- **GIVEN** un programa sin canales adicionales
- **WHEN** se crea una notificación para un becario de ese programa
- **THEN** se envía por correo y aparece en su centro de notificaciones

#### Scenario: Canal adicional del programa
- **GIVEN** un programa con SMS activado
- **WHEN** se crea una notificación para un becario de ese programa
- **THEN** se envía también por SMS

### Requirement: Envío en segundo plano
El sistema MUST procesar los envíos en segundo plano, de modo que la operación que originó el evento termine sin esperar el envío y los demás usuarios no perciban lentitud, aun cuando un hito genere miles de notificaciones. (RF-29, HU-62 FA-2, CA-62.2)

#### Scenario: Cierre de ciclo masivo
- **GIVEN** un ciclo con 5.000 postulaciones
- **WHEN** el ciclo se cierra y se generan 5.000 notificaciones
- **THEN** el cierre termina sin esperar los envíos
- **AND** las pantallas de los demás usuarios responden con normalidad mientras se envían por lotes

### Requirement: Falla de envío sin reversión
Una falla de envío MUST NOT revertir ni modificar el hecho que originó la notificación. El sistema MUST reintentar el envío por correo hasta 3 veces (configurable), registrar el error y, al agotar los reintentos, dejar la notificación Fallida y visible en la plataforma. (RD-20, CA-62.3)

#### Scenario: Correo que rebota
- **GIVEN** un documento rechazado cuyo correo de notificación rebota
- **WHEN** el sistema agota los 3 reintentos
- **THEN** el documento sigue Rechazado
- **AND** la notificación queda Fallida, con el error registrado y visible en el centro de notificaciones del postulante

### Requirement: Destinatario sin correo válido
Si el destinatario no tiene un correo válido, el sistema MUST dejar la notificación solo en la plataforma y MUST avisar al Coordinador del programa del caso. (HU-62 FA-4)

#### Scenario: Postulante sin correo válido
- **GIVEN** un postulante cuyo correo registrado es inválido
- **WHEN** se genera una notificación para él
- **THEN** la notificación aparece solo en su centro de notificaciones
- **AND** el Coordinador del programa recibe un aviso

### Requirement: Sin notificaciones duplicadas
El sistema MUST crear a lo sumo una notificación por evento de origen, destinatario y tipo, aunque el mismo evento llegue más de una vez. (HU-62 FA-5, CA-62.5)

#### Scenario: Evento recibido dos veces
- **GIVEN** el evento DesembolsoPagado con identificador E1 ya procesado
- **WHEN** el evento E1 llega de nuevo
- **THEN** el becario sigue teniendo una sola notificación de ese desembolso

### Requirement: Notificación en tiempo real
Si el destinatario tiene una sesión abierta, la notificación MUST aparecer en su centro de notificaciones sin que recargue la página. (RNF actualizaciones en tiempo real, CA-62.4)

#### Scenario: Becario conectado
- **GIVEN** un becario con la plataforma abierta
- **WHEN** se registra un DesembolsoPagado de su beca
- **THEN** la notificación aparece en su pantalla sin recargar

### Requirement: Estado de la notificación
El sistema MUST registrar el estado de cada notificación como Pendiente, Enviada, Fallida o Leída, y MUST marcarla Leída cuando su destinatario la abre. (HU-62 pasos 2 a 6)

#### Scenario: Notificación leída
- **GIVEN** una notificación Enviada
- **WHEN** su destinatario la abre en el centro de notificaciones
- **THEN** la notificación queda Leída

#### Scenario: Solo el destinatario la ve
- **GIVEN** una notificación de la becaria Luisa
- **WHEN** otro becario intenta abrirla
- **THEN** el sistema le niega el acceso

### Requirement: Aviso de asignaciones al comité
Al registrarse asignaciones de evaluadores, el sistema MUST enviar a cada evaluador un único aviso por lote con el programa, el ciclo, la cantidad de postulaciones asignadas, la fecha límite de revisión y el enlace a su bandeja, sin datos de los postulantes. (RF-31, HU-64, CA-64.1)

#### Scenario: Ocho asignaciones en un lote
- **GIVEN** un ciclo con fecha límite de revisión 2026-11-30
- **WHEN** el Coordinador asigna 8 postulaciones a la evaluadora Marta
- **THEN** Marta recibe un solo correo con la cantidad 8 y la fecha límite 2026-11-30
- **AND** el correo no contiene datos socioeconómicos ni nombres de postulantes

#### Scenario: Evaluador sustituto
- **GIVEN** una postulación reasignada por conflicto de interés
- **WHEN** se asigna al evaluador sustituto
- **THEN** el sustituto recibe su propio aviso con la fecha límite de revisión
