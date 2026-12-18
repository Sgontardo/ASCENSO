# seguimiento Specification

## Purpose

TBD - created by archiving change area5-primera-etapa-receptor-otorgamiento. Update Purpose after archive.

## Requirements

### Requirement: Otorgamiento de la beca al recibir OfertaAceptada
El sistema MUST crear una beca en estado Otorgada al recibir `OfertaAceptada` desde Programas con el mismo `becaId`, registrando `BecaOtorgada` con su universidad y periodo. Si `exigeCompromiso = false`, la beca MUST pasar de inmediato a Activa y registrar `BecaActivada`. Repetir el evento o la oferta MUST NOT crear otra beca ni duplicar eventos. (INV-BEC-13, INV-BEC-14, RN-03)

#### Scenario: Oferta aceptada de un programa con compromiso obligatorio
- **GIVEN** un evento `OfertaAceptada` de un programa con `exigeCompromiso = true` y un `becaId` asignado
- **WHEN** Gestión de la Beca recibe el evento en el receptor de integración
- **THEN** se crea una beca en estado Otorgada con ese mismo `becaId`
- **AND** se registra `BecaOtorgada` en bitácora y outbox con su universidad y su periodo
- **AND** la beca no pasa a Activa todavía

#### Scenario: Oferta aceptada de un programa sin compromiso obligatorio
- **GIVEN** un evento `OfertaAceptada` de un programa con `exigeCompromiso = false` y un `becaId` asignado
- **WHEN** Gestión de la Beca recibe el evento en el receptor de integración
- **THEN** la beca queda en estado Activa de inmediato con ese mismo `becaId` y 1 periodo cubierto
- **AND** se registran `BecaOtorgada` y `BecaActivada` con versiones de estado crecientes

#### Scenario: Recepción repetida de OfertaAceptada
- **GIVEN** una beca ya creada para un `ofertaId`
- **WHEN** se recibe nuevamente `OfertaAceptada` (con el mismo o distinto `eventoId`)
- **THEN** no se crea otra beca y no se repite ningún evento

#### Scenario: OfertaAceptada con datos obligatorios incompletos
- **GIVEN** un evento `OfertaAceptada` al que le faltan datos obligatorios como universidad o periodo
- **WHEN** Gestión de la Beca recibe el evento
- **THEN** no crea una beca incompleta ni da el evento por procesado, y responde error para permitir corrección y reintento

### Requirement: Activación de la beca al recibir CompromisoAprobado
El sistema MUST activar una beca Otorgada al recibir `CompromisoAprobado` desde Programas con el mismo `becaId`, contando la activación como el primer periodo cubierto. Activar una beca ya Activa MUST NOT cambiar estado ni repetir `BecaActivada`. Si la beca aún no existe, el sistema MUST responder fallo transitorio sin marcar el evento procesado. (INV-BEC-14)

#### Scenario: Compromiso aprobado para beca otorgada
- **GIVEN** una beca en estado Otorgada creada desde `OfertaAceptada` con un `becaId`
- **WHEN** Gestión de la Beca recibe `CompromisoAprobado` con ese mismo `becaId`
- **THEN** la beca pasa a estado Activa
- **AND** se registra `BecaActivada` en bitácora y outbox

#### Scenario: Primer periodo cubierto al activar
- **GIVEN** una beca de 4 periodos que se activa
- **WHEN** queda Activa
- **THEN** cuenta 1 periodo cubierto y admite hasta 3 renovaciones

#### Scenario: Recepción repetida de CompromisoAprobado
- **GIVEN** una beca que ya está en estado Activa
- **WHEN** se vuelve a recibir `CompromisoAprobado` para su `becaId`
- **THEN** no cambia nada y no se registra otro evento `BecaActivada`

#### Scenario: CompromisoAprobado recibido antes que OfertaAceptada
- **GIVEN** un evento `CompromisoAprobado` cuyo `becaId` aún no existe en Gestión de la Beca
- **WHEN** el receptor recibe el evento
- **THEN** no lo marca como procesado y responde fallo transitorio para que Programas reintente hasta que exista la beca

### Requirement: Estado de la beca para los demás servicios
El sistema MUST informar a los servicios autorizados el becario y el estado vigente de una beca, con el nombre exacto del estado (`Otorgada`, `Activa`, `Renovada`, `Suspendida`, `Concluida` o `Revocada`), y MUST NOT modificar nada al consultarlo. Si la beca no existe MUST informarlo sin inventar un estado. (RN-26)

#### Scenario: Consulta de una beca activa
- **GIVEN** una beca Activa
- **WHEN** el servicio de pagos consulta su estado
- **THEN** recibe el becario y el estado `"Activa"`

#### Scenario: Beca inexistente
- **GIVEN** un identificador de beca que no existe
- **WHEN** se consulta su estado
- **THEN** el sistema informa que no existe

#### Scenario: Consulta sin autorización
- **GIVEN** un cliente que no es un servicio autorizado
- **WHEN** consulta el estado de una beca
- **THEN** el sistema le niega el acceso

### Requirement: Cambios de estado de la beca con registro y orden
Todo cambio de estado de la beca MUST registrarse en la bitácora inmutable en la misma transacción que el cambio con actor u origen, fecha y hora, y MUST publicarse por outbox con un número de versión creciente por beca para que los consumidores descarten avisos fuera de orden. Si falla la bitácora, el cambio MUST NOT confirmarse. Las becas Concluida y Revocada MUST NOT admitir ninguna transición posterior. (INV-BEC-01, INV-BEC-02, INV-BEC-12, RN-03, RN-19)

#### Scenario: Aviso con versión creciente
- **GIVEN** una beca que pasa de Otorgada a Activa
- **WHEN** se publica el cambio
- **THEN** `BecaActivada` lleva una `versionDeEstado` mayor que `BecaOtorgada` de esa beca

#### Scenario: Estado final inmodificable
- **GIVEN** una beca Concluida o Revocada
- **WHEN** cualquier operación intenta cambiar su estado
- **THEN** el sistema la rechaza y la beca no cambia

#### Scenario: Atomicidad entre cambio y bitácora
- **GIVEN** una operación que crea o activa una beca
- **WHEN** falla el guardado en la bitácora inmutable
- **THEN** la transacción se revierte y no queda persistida ni la beca ni el mensaje de outbox

### Requirement: Entrega autenticada de la activación al historial de Programas

Con el destino dedicado habilitado, el outbox de Gestión de Becas SHALL enviar `BecaActivada` a Programas con un JWT de servicio de Keycloak de rol `Integracion` y audiencia `programas-api`. SHALL conservar el `eventoId` y el `becaId` de la activación, y marcar el evento entregado tras una respuesta exitosa.

#### Scenario: Activación con o sin compromiso

- **WHEN** la beca pasa a Activa al aceptar una oferta sin compromiso o después de aprobar un compromiso obligatorio
- **THEN** Programas recibe el evento automáticamente y muestra Activa en el historial para el mismo `becaId`

#### Scenario: Fallo de autenticación o entrega

- **WHEN** Keycloak o Programas no confirma la solicitud
- **THEN** el evento conserva su estado pendiente y el despachador reintenta con el mismo `eventoId`

#### Scenario: Destino dedicado de Programas

- **WHEN** la URL de Programas también figura entre los destinos generales
- **THEN** esa URL recibe una sola entrega autenticada de `BecaActivada` por intento

### Requirement: Apertura del seguimiento académico de cada periodo
Al abrirse el periodo de reporte, el sistema MUST abrir un seguimiento académico con su fecha límite de entrega por cada beca Activa, Renovada o Suspendida que cubre ese periodo. MUST abrir uno solo por beca y periodo, aunque la apertura se repita. (INV-SEG, RN-14)

#### Scenario: Apertura del periodo
- **GIVEN** becas Activa, Renovada y Suspendida que cubren 2026-2 y una beca Concluida
- **WHEN** se abre el periodo de reporte de 2026-2
- **THEN** cada una de las tres becas tiene su seguimiento con la fecha límite
- **AND** la Concluida no tiene seguimiento

#### Scenario: Apertura repetida
- **GIVEN** un seguimiento ya abierto para una beca y un periodo
- **WHEN** llega otra vez la apertura de ese periodo
- **THEN** no se crea otro seguimiento

### Requirement: Reporte académico completo del becario
El sistema MUST registrar el reporte de un periodo solo con promedio dentro de la escala de su universidad, materias aprobadas y reprobadas enteras no negativas, estado de matrícula (inscrito, no inscrito o retirado), todas las condiciones obligatorias del programa con su valor según su tipo, y las constancias de notas y de inscripción. El reporte MUST quedar Recibido con origen Becario. (RF-24, INV-SEG-01, RD-01)

#### Scenario: CA-51.1 Entrega a tiempo
- **GIVEN** una fecha límite 2027-02-15
- **WHEN** el Becario entrega el 2027-02-10 promedio 16,5/20, 6 aprobadas, 0 reprobadas, inscrito, con sus constancias
- **THEN** el reporte queda Recibido sin marca de tardía
- **AND** se registra ReporteAcademicoRecibido

#### Scenario: CA-51.3 Promedio fuera de rango
- **GIVEN** una escala 0–20
- **WHEN** el Becario ingresa promedio 21
- **THEN** el sistema lo rechaza y señala el rango esperado

#### Scenario: CA-51.4 Condición obligatoria faltante
- **GIVEN** un programa que exige 40 horas de servicio como condición obligatoria
- **WHEN** el Becario no las informa
- **THEN** el reporte no se guarda y se señala la condición faltante

#### Scenario: FA-2 Varios campos inválidos
- **GIVEN** un reporte con materias reprobadas negativas y sin constancia de inscripción
- **WHEN** el Becario lo envía
- **THEN** el sistema señala cada campo con el tipo o el rango esperado y no guarda nada

#### Scenario: Sin beca que cubra el periodo
- **GIVEN** un Becario cuya beca no cubrió el periodo elegido
- **WHEN** intenta entregar el reporte de ese periodo
- **THEN** el sistema lo rechaza e informa el motivo

### Requirement: Entrega tardía
El sistema MUST aceptar el reporte entregado después de la fecha límite, MUST marcarlo con Entrega tardía, MUST registrar ReporteAcademicoTardio y MUST alertar al Coordinador. La fecha límite MUST compararse con la hora del servidor. (RN-14, INV-SEG-02)

#### Scenario: CA-51.2 Entrega tardía
- **GIVEN** una fecha límite 2027-02-15
- **WHEN** el Becario entrega el 2027-02-18
- **THEN** el reporte se acepta con la marca Entrega tardía
- **AND** el Coordinador recibe la alerta

### Requirement: Reporte ya certificado por la universidad
Si la universidad ya certificó el reporte del periodo, el sistema MUST mostrar al Becario el reporte certificado, MUST NOT pedirle uno nuevo y MUST pedirle solo las condiciones propias del programa que la universidad no informa. (RD-17)

#### Scenario: FA-3 Complementar lo que la universidad no informa
- **GIVEN** un reporte certificado por la universidad y un programa que exige horas de servicio
- **WHEN** el Becario abre su reporte del periodo
- **THEN** ve el reporte certificado y solo se le piden las horas de servicio

### Requirement: Corrección del reporte antes de la evaluación
El sistema MUST permitir al Becario reemplazar su reporte mientras no haya sido evaluado y MUST conservar la versión anterior. Después de evaluado MUST NOT permitir el reemplazo: la corrección se pide al Coordinador. (INV-SEG-04)

#### Scenario: FA-4 Reemplazo antes de evaluar
- **GIVEN** un reporte Recibido que aún no fue evaluado
- **WHEN** el Becario entrega uno corregido
- **THEN** el nuevo reporte es el vigente y el anterior se conserva

#### Scenario: Reemplazo después de evaluar
- **GIVEN** un reporte ya evaluado
- **WHEN** el Becario intenta reemplazarlo
- **THEN** el sistema no lo permite e indica que lo pida al Coordinador

### Requirement: Constancias en el almacenamiento de la Fundación
Las constancias MUST guardarse en el servicio de archivos de la Fundación asociadas a la beca y al periodo; el reporte MUST guardar solo su referencia. Un archivo con formato inválido MUST rechazarse sin guardar el reporte. (CA-51.5, RD-01)

#### Scenario: CA-51.5 Constancias guardadas
- **GIVEN** un reporte recibido
- **WHEN** se revisan sus constancias
- **THEN** están en el servicio de archivos asociadas a la beca y al periodo

#### Scenario: Archivo con formato inválido
- **GIVEN** una constancia con un formato no permitido
- **WHEN** el Becario envía el reporte
- **THEN** el sistema lo rechaza e indica los formatos admitidos

### Requirement: Acceso del Becario únicamente a su beca
El sistema MUST permitir entregar y consultar el reporte solo al Becario titular de la beca, a partir de su sesión, y MUST negar cualquier otro acceso sin modificar nada. (RD-23, RNF de confidencialidad)

#### Scenario: Reporte de la beca de otra persona
- **GIVEN** un Becario autenticado
- **WHEN** intenta entregar o consultar el reporte de la beca de otro becario
- **THEN** el sistema le niega el acceso

### Requirement: Bitácora y notificación de la entrega
Cada entrega MUST registrarse en la bitácora inmutable junto con el cambio mediante ReporteAcademicoRecibido (y ReporteAcademicoTardio si aplica); si la bitácora falla, la entrega MUST NOT confirmarse. El sistema MUST confirmar al Becario, notificar al Coordinador si fue tardía (sin revertir la entrega si falla el aviso) y dejar el reporte disponible para evaluación. (RN-03)

#### Scenario: Registro en bitácora
- **GIVEN** un Becario que entrega su reporte
- **WHEN** el reporte se guarda
- **THEN** la bitácora contiene ReporteAcademicoRecibido con el Becario, la beca, el periodo, la fecha y la hora

#### Scenario: Falla al registrar en bitácora
- **GIVEN** un Becario que entrega su reporte
- **WHEN** el registro en la bitácora no puede guardarse
- **THEN** el reporte no queda guardado y la operación informa el error

#### Scenario: Entrega rechazada no deja rastro
- **GIVEN** un reporte rechazado por un campo inválido
- **WHEN** termina la operación
- **THEN** no hay fila de bitácora ni notificación

#### Scenario: Falla de la notificación
- **GIVEN** un Becario que entrega su reporte
- **WHEN** falla el envío de la confirmación o de la alerta
- **THEN** el reporte queda guardado y la notificación se reintenta

### Requirement: Obtención del reporte desde la universidad
Para cada universidad con convenio de intercambio de datos vigente, el sistema MUST obtener por su API el reporte académico de los becarios con beca que cubrió el periodo, una vez abierto el seguimiento, y MUST registrarlo con origen Universidad. MUST obtener un solo reporte por beca y periodo aunque el proceso se repita. (RF-24, CA-52.1)

#### Scenario: CA-52.1 Certificación
- **GIVEN** una universidad con intercambio de datos y un becario con beca en 2026-2
- **WHEN** termina 2026-2 y se ejecuta la consulta
- **THEN** existe un reporte de ese periodo con origen Universidad
- **AND** se registra ReporteAcademicoCertificadoPorUniversidad

#### Scenario: Proceso repetido
- **GIVEN** un becario cuyo reporte de la universidad ya fue registrado
- **WHEN** el proceso se ejecuta otra vez
- **THEN** no se registra otro reporte

#### Scenario: Universidad sin intercambio de datos
- **GIVEN** una universidad sin intercambio de datos activado
- **WHEN** se ejecuta el proceso
- **THEN** no se consulta y el becario entrega su reporte por la vía de HU-51

### Requirement: Normalización a una escala común
El sistema MUST traducir cada respuesta al formato común de la Fundación sin importar el de la universidad, conservando la proporción del promedio sobre la escala común de 0 a 20. MUST validar rangos y campos obligatorios antes de registrar. (CA-52.2, RD-01)

#### Scenario: CA-52.2 Normalización
- **GIVEN** dos universidades que responden promedio 8,4 en escala 0–10 y 16,8 en escala 0–20
- **WHEN** se registran los reportes
- **THEN** ambos quedan con promedio 16,8 en la escala común

#### Scenario: FA-3 Datos inválidos
- **GIVEN** una respuesta con un valor fuera de rango o incompleta
- **WHEN** el sistema la valida
- **THEN** no registra el reporte, guarda la respuesta para revisión y alerta al Coordinador
- **AND** continúa con el siguiente becario

### Requirement: Prevalencia del reporte de la universidad
Si existen un reporte del becario y uno de la universidad, el vigente MUST ser el de la universidad y el del becario MUST conservarse. Si difieren, el caso MUST marcarse "Discrepancia de reporte" y MUST alertarse al Coordinador. (RD-17, INV-SEG-03)

#### Scenario: CA-52.3 Prevalece la universidad
- **GIVEN** un reporte del becario con promedio 17
- **WHEN** la universidad certifica promedio 15
- **THEN** el reporte vigente es el de 15 y el del becario se conserva
- **AND** el caso queda marcado para el Coordinador y se registra DiscrepanciaDeReporteDetectada

#### Scenario: Reportes que coinciden
- **GIVEN** un reporte del becario idéntico en sus valores al de la universidad
- **WHEN** la universidad lo certifica
- **THEN** el de la universidad es el vigente y el caso no se marca

### Requirement: Fallas de la API de la universidad
Si la API no está disponible, el sistema MUST reintentar en segundo plano 3 veces espaciadas (configurable), MUST NOT bloquear al resto de becarios y, si sigue fallando, MUST alertar al Coordinador y a la Dirección. El becario MUST conservar la vía de HU-51. (CA-52.4, FA-1)

#### Scenario: CA-52.4 API caída
- **GIVEN** una API que falla en los 3 intentos
- **WHEN** termina el último intento
- **THEN** el Coordinador y la Dirección reciben la alerta y se registra ConsultaAUniversidadFallida
- **AND** el becario puede entregar su reporte por HU-51

#### Scenario: La falla de una universidad no detiene a las demás
- **GIVEN** dos universidades y una API caída
- **WHEN** se ejecuta el proceso
- **THEN** los becarios de la otra universidad se procesan normalmente

### Requirement: Becario no reconocido y retiro informado
Si la universidad no reconoce al becario, el sistema MUST marcarlo "sin certificación de la universidad" y alertar al Coordinador. Si informa que el becario se retiró, MUST registrarlo y alertar al Coordinador como posible causa de revocación, sin cambiar el estado de la beca. (FA-2, FA-5, CA-52.6, INV-SEG-10)

#### Scenario: Becario no encontrado
- **GIVEN** una universidad que no reconoce la identificación de un becario
- **WHEN** responde la consulta
- **THEN** el becario queda marcado sin certificación y el Coordinador recibe la alerta
- **AND** el proceso continúa con el siguiente

#### Scenario: CA-52.6 Retiro informado
- **GIVEN** una respuesta con estado de matrícula "retirado"
- **WHEN** el sistema la registra
- **THEN** el Coordinador recibe la alerta de posible revocación
- **AND** la beca conserva su estado

### Requirement: Notificación al becario y evaluación
Al registrarse el reporte certificado, el sistema MUST notificar al Becario que su universidad lo certificó y qué condiciones propias del programa debe completar. Cuando el reporte quede completo MUST dejarlo disponible para la evaluación de permanencia. (HU-52 pasos 7 y 8)

#### Scenario: Reporte completo
- **GIVEN** un programa cuyas condiciones informa íntegramente la universidad
- **WHEN** se registra el reporte certificado
- **THEN** el Becario es notificado y el reporte queda disponible para evaluar

#### Scenario: Faltan condiciones propias del programa
- **GIVEN** un programa que exige horas de servicio que la universidad no informa
- **WHEN** se registra el reporte certificado
- **THEN** el Becario es notificado de que debe completar las horas de servicio
- **AND** la evaluación espera a que las complete

### Requirement: Credenciales fuera del código
Las credenciales y la dirección de la API de cada universidad MUST leerse de la configuración del entorno y MUST NOT aparecer en el repositorio, en la bitácora ni en los registros técnicos. (CA-52.5)

#### Scenario: CA-52.5 Sin credenciales en el código
- **GIVEN** la configuración de una universidad
- **WHEN** se revisa el repositorio y los registros
- **THEN** sus credenciales se leen de variables de entorno y no aparecen

### Requirement: Bitácora de la certificación
Cada reporte certificado, discrepancia y consulta fallida MUST quedar en la bitácora con el origen, la beca, el periodo, la fecha y la hora, guardada junto con el cambio. Los registros MUST NOT poder editarse ni eliminarse. La falla de una notificación MUST NOT revertir el registro. (RN-03)

#### Scenario: Registro en bitácora
- **GIVEN** un reporte certificado por la universidad
- **WHEN** se guarda
- **THEN** la bitácora contiene ReporteAcademicoCertificadoPorUniversidad con la universidad como origen, la beca, el periodo, la fecha y la hora

#### Scenario: Falla de la notificación
- **GIVEN** un reporte certificado registrado
- **WHEN** falla el envío de la notificación
- **THEN** el reporte queda guardado y la notificación se reintenta

### Requirement: Alerta al vencer la fecha límite del reporte
Al vencer la fecha límite del reporte de un periodo, el sistema MUST identificar cada beca Activa, Renovada o Suspendida que cubrió el periodo y no tiene reporte (ni del becario ni de la universidad), MUST registrar ReporteAcademicoNoEntregado, MUST notificar al Becario que su reporte está vencido y qué debe hacer, y MUST enviar al Coordinador responsable un resumen con los becarios sin reporte, los días de atraso y el enlace a cada beca. (RF-24, RN-14, CA-53.1)

#### Scenario: CA-53.1 Alerta
- **GIVEN** una beca Activa que cubrió 2026-2 sin reporte
- **WHEN** vence la fecha límite
- **THEN** el Becario y el Coordinador reciben la alerta
- **AND** se registra ReporteAcademicoNoEntregado

#### Scenario: CA-53.2 Con reporte no alerta
- **GIVEN** una beca con reporte de la universidad
- **WHEN** vence la fecha límite
- **THEN** no hay alerta

#### Scenario: Beca de un periodo que no cubrió
- **GIVEN** una beca Concluida antes del periodo
- **WHEN** vence la fecha límite del periodo
- **THEN** no hay alerta

### Requirement: Repetición del aviso y propuesta de consecuencia
Mientras no llegue el reporte, el sistema MUST repetir el aviso al Becario y al Coordinador cada 7 días (configurable) y, en el tercer aviso, MUST proponer al Coordinador aplicar la consecuencia del programa por incumplimiento, sin cambiar la beca. (FA-1, RD-19)

#### Scenario: CA-53.3 Repetición
- **GIVEN** una beca sin reporte 14 días después del vencimiento
- **WHEN** se ejecuta el proceso
- **THEN** se enviaron 3 avisos y el Coordinador recibió la propuesta de consecuencia

#### Scenario: La propuesta no cambia la beca
- **GIVEN** una propuesta de consecuencia por reporte no entregado
- **WHEN** el Coordinador aún no decide
- **THEN** la beca conserva su estado

### Requirement: Becas en pausa
El sistema MUST NOT alertar el reporte de una beca Suspendida por pausa solicitada que no cursó el periodo. (FA-2, RN-21)

#### Scenario: CA-53.4 Pausa
- **GIVEN** una beca en pausa durante todo el periodo
- **WHEN** vence la fecha límite
- **THEN** no se alerta

### Requirement: Fin de las alertas cuando llega el reporte
Cuando se reciba el reporte, aun tarde y de cualquier origen, el sistema MUST detener las alertas de esa beca y ese periodo. (FA-3)

#### Scenario: Reporte tardío detiene las alertas
- **GIVEN** una beca con dos avisos enviados
- **WHEN** el Becario entrega su reporte con marca de tardía
- **THEN** no se envían más avisos de ese periodo

### Requirement: Proceso interrumpido sin duplicados
Si el proceso se interrumpe, al reanudarse MUST NOT repetir los avisos ya enviados el mismo día para una beca y periodo. (FA-4)

#### Scenario: Reanudación
- **GIVEN** un proceso interrumpido tras avisar a una parte de las becas
- **WHEN** se reanuda el mismo día
- **THEN** solo avisa a las becas pendientes

### Requirement: Bitácora de la alerta
Cada ReporteAcademicoNoEntregado MUST quedar en la bitácora con la beca, el periodo, el número de aviso, la fecha y la hora, guardado junto con el cambio. Los registros MUST NOT poder editarse ni eliminarse. Una falla al notificar MUST NOT revertir el registro. (RN-03)

#### Scenario: Registro en bitácora
- **GIVEN** una beca sin reporte vencido
- **WHEN** se envía el aviso
- **THEN** la bitácora contiene ReporteAcademicoNoEntregado con la beca, el periodo, el número de aviso, la fecha y la hora

#### Scenario: Falla de la notificación
- **GIVEN** un aviso registrado
- **WHEN** falla el envío
- **THEN** el registro permanece y el envío se reintenta
