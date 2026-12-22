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

### Requirement: Evaluación de todas las condiciones de permanencia
Con cada reporte académico completo, el sistema MUST evaluar todas las condiciones de permanencia configuradas en el programa según su tipo, MUST registrar el resultado Cumple o No cumple con la lista de condiciones incumplidas (valor esperado y obtenido) y MUST cambiar el reporte a Evaluado. El resultado MUST ser Cumple si y solo si todas las condiciones se cumplen. (RF-25, INV-SEG-05)

#### Scenario: CA-54.1 Cumple
- **GIVEN** las condiciones promedio ≥ 15 y reprobadas ≤ 1
- **WHEN** se evalúa un reporte con 16,5 y 0 reprobadas
- **THEN** el resultado es Cumple y el reporte queda Evaluado
- **AND** se registra PermanenciaCumplida y el Becario es informado

#### Scenario: CA-54.2 Todas las condiciones
- **GIVEN** un programa que exige promedio ≥ 15 y 40 horas de servicio
- **WHEN** se evalúa un reporte con 16 y 20 horas
- **THEN** el resultado es No cumple por horas de servicio, aunque el promedio cumpla

#### Scenario: Condiciones de archivo y de texto
- **GIVEN** una condición de informe de voluntariado de tipo archivo
- **WHEN** el reporte no trae el archivo
- **THEN** esa condición se registra incumplida

### Requirement: Consecuencia más severa
Si el resultado es No cumple, el sistema MUST registrar PermanenciaIncumplida y MUST tomar la consecuencia más severa configurada entre las condiciones incumplidas, con el orden revocación > suspensión > llamado de atención. (INV-SEG-06, RD-19)

#### Scenario: CA-54.3 Consecuencia más severa
- **GIVEN** dos condiciones incumplidas con consecuencias "llamado de atención" y "suspensión"
- **WHEN** se evalúa
- **THEN** se propone la suspensión

### Requirement: Llamado de atención automático
Si la consecuencia es llamado de atención, el sistema MUST aplicarlo automáticamente, MUST registrar LlamadoDeAtencionRegistrado sin cambiar el estado de la beca y MUST notificar al Becario la condición incumplida y qué debe lograr el próximo periodo. (FA-2)

#### Scenario: CA-54.4 Llamado automático
- **GIVEN** una sola condición incumplida con consecuencia "llamado de atención"
- **WHEN** se evalúa
- **THEN** el llamado queda registrado y el Becario es notificado
- **AND** la beca no cambia de estado

### Requirement: Suspensión y revocación solo como propuesta
Si la consecuencia es suspensión o revocación, el sistema MUST registrar una propuesta pendiente, MUST notificar al Coordinador para decidir e informar al Becario la condición incumplida y que su caso está en revisión, y MUST NOT cambiar el estado de la beca. (FA-3, RD-19)

#### Scenario: CA-54.5 Sin cambio automático grave
- **GIVEN** una propuesta de revocación
- **WHEN** el Coordinador aún no decide
- **THEN** la beca sigue en su estado

#### Scenario: Aviso al Coordinador y al Becario
- **GIVEN** una evaluación con propuesta de suspensión
- **WHEN** se registra la propuesta
- **THEN** el Coordinador recibe la notificación para decidir y el Becario recibe la condición incumplida y que su caso está en revisión

### Requirement: Reporte vigente y discrepancia
La evaluación MUST usar el reporte vigente del periodo (el de la universidad si existe). Si el caso está marcado "Discrepancia de reporte", MUST evaluar con el de la universidad y MUST advertir al Coordinador. (FA-4, RD-17)

#### Scenario: Evaluación con discrepancia
- **GIVEN** un reporte del becario con promedio 17 y uno de la universidad con 13 y un mínimo de 15
- **WHEN** se evalúa
- **THEN** se usa el promedio 13 y el resultado es No cumple
- **AND** el Coordinador recibe la advertencia de discrepancia

### Requirement: Reevaluación al corregir el reporte
Si el reporte se reemplaza antes de aplicarse la consecuencia, el sistema MUST repetir la evaluación y MUST conservar la anterior en el historial. (FA-5, INV-SEG-07)

#### Scenario: Reporte corregido
- **GIVEN** una evaluación No cumple con propuesta pendiente
- **WHEN** llega un reporte certificado de la universidad (HU-52) o el Coordinador corrige el reporte antes de que se decida
- **THEN** se repite la evaluación, la anterior se conserva y la propuesta anterior se cierra como no aplicable

### Requirement: Claridad para el becario
El Becario MUST poder consultar, para un No cumple, cada condición incumplida con el valor esperado, el obtenido y el siguiente paso. El acceso MUST limitarse a su propia beca. (CA-54.6, RD-23)

#### Scenario: CA-54.6 Claridad para el becario
- **GIVEN** una evaluación No cumple
- **WHEN** el Becario consulta
- **THEN** ve cada condición incumplida con el valor esperado, el obtenido y el siguiente paso

#### Scenario: Evaluación de otra beca
- **GIVEN** un Becario autenticado
- **WHEN** consulta la evaluación de la beca de otro becario
- **THEN** el sistema le niega el acceso

### Requirement: Bitácora de la evaluación
Cada resultado MUST quedar en la bitácora con la beca, el periodo, las condiciones incumplidas, la fecha y la hora mediante PermanenciaCumplida, PermanenciaIncumplida o LlamadoDeAtencionRegistrado, guardado junto con el cambio. Los registros MUST NOT poder editarse ni eliminarse. Una falla al notificar MUST NOT revertir la evaluación. (RN-03)

#### Scenario: Registro en bitácora
- **GIVEN** una evaluación No cumple
- **WHEN** se guarda
- **THEN** la bitácora contiene PermanenciaIncumplida con la beca, el periodo, las condiciones, la fecha y la hora

#### Scenario: Falla de la notificación
- **GIVEN** una evaluación registrada
- **WHEN** falla el envío de la notificación
- **THEN** la evaluación queda guardada y la notificación se reintenta

### Requirement: Bandeja de incumplimientos por decidir
El sistema MUST mostrar al Coordinador responsable del programa cada propuesta de consecuencia pendiente con el becario, el periodo, las condiciones incumplidas (esperado y obtenido), la consecuencia propuesta, el historial de llamados de atención y suspensiones anteriores y el reporte académico. MUST NOT mostrar los casos de becarios con los que el Coordinador tenga conflicto declarado. (RF-25, RN-02)

#### Scenario: Caso completo
- **GIVEN** una propuesta de suspensión pendiente
- **WHEN** el Coordinador abre la bandeja
- **THEN** ve el becario, el periodo, las condiciones, la consecuencia propuesta, el historial y el reporte

#### Scenario: Conflicto de interés
- **GIVEN** un Coordinador con conflicto declarado con un becario
- **WHEN** abre la bandeja
- **THEN** no ve el caso de ese becario y este se deriva al responsable alterno

### Requirement: Confirmar una suspensión
El sistema MUST permitir al Coordinador confirmar con justificación una propuesta de suspensión; MUST suspender la beca con tipo por incumplimiento, motivo precargado, acción esperada sugerida y fecha de revisión futura o marca indefinida, y MUST registrar ConsecuenciaConfirmada. La suspensión MUST ser posible solo desde una beca Activa o Renovada y MUST existir a lo sumo una suspensión vigente por beca. (HU-45, INV-BEC-03, INV-BEC-04, INV-SEG-08)

#### Scenario: CA-55.1 Confirmar suspensión
- **GIVEN** una propuesta de suspensión
- **WHEN** el Coordinador la confirma con justificación
- **THEN** la beca queda Suspendida con tipo por incumplimiento
- **AND** el Becario recibe el motivo y la acción esperada
- **AND** se registran BecaSuspendida y ConsecuenciaConfirmada

#### Scenario: Beca Renovada que se suspende
- **GIVEN** una propuesta de suspensión sobre una beca Renovada
- **WHEN** el Coordinador la confirma
- **THEN** la beca queda Suspendida y el historial conserva que fue renovada

#### Scenario: Suspensión ya vigente
- **GIVEN** una beca que ya tiene una suspensión vigente
- **WHEN** el Coordinador intenta confirmar otra suspensión
- **THEN** el sistema la rechaza y la propuesta no se confirma

### Requirement: Confirmar una revocación con código de un solo uso
Confirmar una revocación MUST exigir justificación y un código de un solo uso válido; con él, MUST dejar la beca Revocada con causa "incumplimiento grave" y MUST registrar ConsecuenciaConfirmada. La revocación MUST poder hacerse desde cualquier estado activo y MUST ser irreversible. Con un código inválido, vencido o agotado, la beca MUST NOT cambiar y la propuesta MUST seguir pendiente. (HU-48, RN-11, INV-BEC-06)

#### Scenario: CA-55.2 Confirmar revocación
- **GIVEN** una propuesta de revocación
- **WHEN** el Coordinador la confirma
- **THEN** se le pide el código de un solo uso
- **AND** con un código válido la beca queda Revocada y se registran BecaRevocada y ConsecuenciaConfirmada

#### Scenario: Código inválido
- **GIVEN** una propuesta de revocación
- **WHEN** el Coordinador ingresa un código incorrecto, vencido o agotado
- **THEN** la beca no cambia y la propuesta sigue pendiente
- **AND** el intento fallido queda registrado

#### Scenario: Revocación desde una beca Suspendida
- **GIVEN** una beca Suspendida con una suspensión vigente
- **WHEN** se confirma la revocación con código válido
- **THEN** la beca queda Revocada y la suspensión queda resuelta

#### Scenario: Beca revocada es final
- **GIVEN** una beca Revocada
- **WHEN** cualquier usuario intenta suspenderla, renovarla o reactivarla
- **THEN** el sistema lo rechaza y la beca no cambia

### Requirement: Ajustar la consecuencia
El sistema MUST permitir al Coordinador elegir una consecuencia distinta, más leve o más severa, dentro de las del programa, con justificación; MUST ejecutar la elegida (llamado de atención, suspensión o revocación con su código) y MUST registrar ConsecuenciaAjustada con la propuesta original y la elegida. (FA-1, INV-SEG-08, INV-SEG-09)

#### Scenario: CA-55.3 Ajuste
- **GIVEN** una propuesta de revocación
- **WHEN** el Coordinador la cambia por suspensión con justificación
- **THEN** la beca queda Suspendida
- **AND** la bitácora registra la consecuencia propuesta y la elegida

#### Scenario: Consecuencia ajena al programa
- **GIVEN** un programa sin la consecuencia de revocación configurada
- **WHEN** el Coordinador intenta ajustar a revocación
- **THEN** el sistema lo rechaza

### Requirement: Descartar la propuesta
El sistema MUST permitir al Coordinador descartar una propuesta con justificación, MUST registrar ConsecuenciaDescartada y MUST notificar al Becario, sin cambiar la beca. (FA-2)

#### Scenario: CA-55.4 Descarte
- **GIVEN** una propuesta pendiente
- **WHEN** el Coordinador la descarta con justificación
- **THEN** la beca no cambia y el Becario es notificado

### Requirement: Justificación obligatoria
Toda decisión sobre una propuesta MUST llevar justificación; sin ella MUST NOT registrarse ninguna decisión. (FA-3, CA-55.5, INV-SEG-08)

#### Scenario: CA-55.5 Sin justificación
- **GIVEN** una propuesta pendiente
- **WHEN** el Coordinador decide sin justificación
- **THEN** no se registra ninguna decisión y la propuesta sigue pendiente

### Requirement: La beca cambió antes de decidir
Si la beca se concluyó o se revocó antes de que se aplique la decisión, el sistema MUST cerrar la propuesta como no aplicable y MUST NOT modificar la beca. (FA-4)

#### Scenario: Beca revocada mientras tanto
- **GIVEN** una propuesta pendiente de una beca que ya fue revocada
- **WHEN** el Coordinador intenta confirmarla
- **THEN** la propuesta se cierra como no aplicable y la beca no cambia

### Requirement: Decisión y cambio de la beca en una sola operación
Confirmar o ajustar una consecuencia MUST registrar la decisión y el cambio de la beca como una sola operación: si el cambio de la beca no puede hacerse, la consecuencia MUST NOT quedar confirmada. Dos decisiones simultáneas sobre la misma beca MUST serializarse y la segunda MUST rechazarse si el estado ya cambió. (INV-BEC-01)

#### Scenario: Falla la suspensión
- **GIVEN** una propuesta de suspensión sobre una beca que ya no está Activa ni Renovada
- **WHEN** el Coordinador la confirma
- **THEN** la consecuencia no queda confirmada y la beca no cambia

#### Scenario: Decisiones simultáneas
- **GIVEN** dos Coordinadores que deciden la misma propuesta al mismo tiempo
- **WHEN** ambos envían su decisión
- **THEN** solo una se registra y la otra recibe el rechazo por conflicto

### Requirement: Efectos en otros servicios por eventos
Al suspender o revocar, el sistema MUST publicar los eventos con la información de negocio necesaria (causa o motivo, acción esperada, fecha de revisión, versión y hora del cambio) y MUST NOT modificar de forma síncrona pagos, presupuesto ni lista de espera. La consistencia con los pagos la cubren la consulta de estado y la conciliación del servicio de pagos. (Decisión 5)

#### Scenario: Revocación publicada
- **GIVEN** una beca que se revoca
- **WHEN** la operación se confirma
- **THEN** se publica BecaRevocada con la causa, el motivo, la versión y la hora
- **AND** los demás servicios reaccionan de forma asíncrona

### Requirement: Autorización del Coordinador
El sistema MUST permitir decidir solo al Coordinador responsable del programa con verificación en dos pasos y sin conflicto declarado con el becario, y MUST negar cualquier otro acceso sin modificar nada. (RD-23, RN-02)

#### Scenario: Coordinador de otro programa
- **GIVEN** un Coordinador sin asignación al programa del becario
- **WHEN** intenta decidir la propuesta
- **THEN** el sistema le niega el acceso

#### Scenario: Sin verificación en dos pasos
- **GIVEN** un Coordinador que inició sesión sin verificación en dos pasos
- **WHEN** intenta decidir una propuesta
- **THEN** el sistema le niega el acceso

### Requirement: Bitácora de la decisión
Cada decisión MUST quedar en la bitácora con el actor, la beca, la propuesta original, la elegida, la justificación, la fecha y la hora mediante ConsecuenciaConfirmada, ConsecuenciaAjustada o ConsecuenciaDescartada, guardada junto con el cambio. Los intentos de código fallidos MUST registrarse aunque la revocación se rechace. Los registros MUST NOT poder editarse ni eliminarse. Una falla al notificar MUST NOT revertir la decisión. (RN-03, INV-BEC-12)

#### Scenario: Registro en bitácora
- **GIVEN** una consecuencia confirmada
- **WHEN** se guarda
- **THEN** la bitácora contiene ConsecuenciaConfirmada con el Coordinador, la beca, la justificación, la fecha y la hora

#### Scenario: Falla de la notificación
- **GIVEN** una decisión registrada
- **WHEN** falla el envío de la notificación al Becario
- **THEN** la decisión queda guardada y la notificación se reintenta

### Requirement: Solicitud de renovación dentro de la ventana
El sistema MUST aceptar la solicitud de renovación solo dentro de la ventana de renovación, medida con la hora del servidor, para becas Activas o Renovadas cuyos periodos cubiertos sean menos que la duración del programa. MUST registrar la solicitud "Pendiente de evaluación" ligada a la beca y al periodo siguiente, MUST registrar RenovacionSolicitada y MUST notificar al Coordinador. (RF-26, RN-14, RD-18, INV-BEC-07)

#### Scenario: CA-56.1 Solicitud válida
- **GIVEN** una beca Activa de 4 periodos que cubrió 1, con ventana abierta
- **WHEN** el Becario solicita la renovación
- **THEN** queda una solicitud Pendiente de evaluación para el periodo siguiente
- **AND** se solicita la reserva del monto y el Coordinador es notificado

#### Scenario: CA-56.2 Fuera de ventana
- **GIVEN** una ventana que cerró el 2026-12-15
- **WHEN** el Becario solicita el 2026-12-16
- **THEN** el sistema la rechaza e informa las fechas de la ventana

#### Scenario: CA-56.4 Desde Renovada
- **GIVEN** una beca Renovada con periodos disponibles
- **WHEN** solicita dentro de la ventana
- **THEN** se registra la solicitud

### Requirement: Duración cumplida y beca suspendida
El sistema MUST NOT ofrecer la renovación de una beca cuyos periodos cubiertos igualan su duración, ni de una beca Suspendida, Otorgada, Concluida o Revocada, e MUST informar el motivo. (FA-2, FA-3, RD-18)

#### Scenario: CA-56.3 Duración cumplida
- **GIVEN** una beca de 4 periodos que ya cubrió 4
- **WHEN** el Becario intenta solicitar
- **THEN** no se ofrece la renovación y se informa que la beca termina con este periodo

#### Scenario: Beca suspendida
- **GIVEN** una beca Suspendida
- **WHEN** el Becario intenta solicitar
- **THEN** el sistema indica que primero debe resolverse la suspensión

### Requirement: Una sola solicitud por periodo siguiente
El sistema MUST NOT registrar una segunda solicitud para el mismo periodo siguiente: MUST mostrar la existente. Dos solicitudes simultáneas MUST resultar en una sola. (FA-6)

#### Scenario: Solicitud duplicada
- **GIVEN** una solicitud existente para el periodo siguiente
- **WHEN** el Becario solicita de nuevo
- **THEN** el sistema muestra la existente y no crea otra

#### Scenario: Solicitudes simultáneas
- **GIVEN** un Becario que envía dos solicitudes al mismo tiempo
- **WHEN** ambas se procesan
- **THEN** solo una queda registrada

### Requirement: Reserva del presupuesto del siguiente periodo
Al registrar la solicitud, el sistema MUST pedir a Programas la reserva del siguiente periodo. MUST contarla como efectiva solo con confirmación. Ante rechazo por falta de presupuesto, MUST conservar la solicitud sin reserva y avisar al Coordinador. Ante un resultado desconocido, MUST conservar la solicitud y recuperar el resultado sin duplicar el presupuesto comprometido. (RN-05, FA-4, INV-BEC-15)

#### Scenario: Reserva obtenida
- **GIVEN** una solicitud con reserva pedida
- **WHEN** se confirma la reserva del presupuesto
- **THEN** la solicitud queda con presupuesto reservado

#### Scenario: CA-56.5 Sin presupuesto
- **GIVEN** un programa sin presupuesto disponible
- **WHEN** el Becario solicita la renovación
- **THEN** la solicitud se registra marcada "sin presupuesto reservado" y el Coordinador es advertido

#### Scenario: Respuesta de reserva repetida
- **GIVEN** una solicitud cuya reserva ya fue registrada
- **WHEN** llega otra vez la misma respuesta
- **THEN** no cambia nada

#### Scenario: Resultado desconocido de la reserva
- **GIVEN** una renovación registrada con un intento de reserva sin respuesta concluyente
- **WHEN** el sistema recupera o reintenta ese intento
- **THEN** conserva la solicitud y no duplica el presupuesto comprometido
- **AND** solo muestra reserva efectiva si Programas confirma el resultado

### Requirement: Costo del siguiente periodo no disponible
Si no existe el costo de matrícula del siguiente periodo, el sistema MUST registrar la solicitud con el monto pendiente de calcular y sin reserva, y MUST alertar a la Dirección. (FA-5)

#### Scenario: Falta el costo de matrícula
- **GIVEN** un programa sin costo de matrícula para el siguiente periodo
- **WHEN** el Becario solicita la renovación
- **THEN** la solicitud queda con el monto pendiente de calcular y la Dirección recibe la alerta

### Requirement: Acceso del Becario únicamente a su renovación
El sistema MUST permitir solicitar y consultar la renovación solo al Becario titular, a partir de su sesión, y MUST negar cualquier otro acceso sin modificar nada. (RD-23)

#### Scenario: Beca de otro becario
- **GIVEN** un Becario autenticado
- **WHEN** intenta solicitar la renovación de la beca de otro becario
- **THEN** el sistema le niega el acceso

### Requirement: Bitácora y notificación de la solicitud
Cada solicitud y cada resultado de reserva MUST quedar en la bitácora con la beca, el periodo, la fecha y la hora mediante RenovacionSolicitada, PresupuestoReservado o ReservaDePresupuestoRechazada, guardados junto con el cambio. Los registros MUST NOT poder editarse ni eliminarse. El sistema MUST confirmar al Becario y notificar al Coordinador; una falla al notificar MUST NOT revertir la solicitud. (RN-03)

#### Scenario: Registro en bitácora
- **GIVEN** una solicitud válida
- **WHEN** se guarda
- **THEN** la bitácora contiene RenovacionSolicitada con el Becario, la beca, el periodo, la fecha y la hora

#### Scenario: Falla de la notificación
- **GIVEN** una solicitud registrada
- **WHEN** falla el envío al Coordinador
- **THEN** la solicitud queda guardada y la notificación se reintenta

### Requirement: Ventana de renovación recibida por evento
Al abrirse la ventana de renovación de un programa y periodo, el sistema MUST guardarla y MUST usarla para validar las solicitudes. Recibir la misma ventana más de una vez MUST NOT duplicarla. (RN-14)

#### Scenario: Ventana recibida
- **GIVEN** la apertura de la ventana de un programa y un periodo
- **WHEN** el sistema la recibe
- **THEN** las solicitudes de ese programa se validan contra esa ventana

#### Scenario: Ventana repetida
- **GIVEN** una ventana ya guardada
- **WHEN** llega otra vez
- **THEN** no se duplica

### Requirement: Bandeja de renovaciones por evaluar
El sistema MUST mostrar al Coordinador responsable cada solicitud de renovación con el becario, el periodo siguiente, el monto, si está reservado, el resultado de permanencia, el promedio frente al mínimo de renovación, el historial de la beca y el disponible del programa. MUST NOT mostrar casos de becarios con conflicto declarado. (RN-02)

#### Scenario: Solicitud completa
- **GIVEN** una solicitud pendiente con permanencia evaluada
- **WHEN** el Coordinador abre la bandeja
- **THEN** ve el becario, el monto, la reserva, el resultado de permanencia y el promedio frente al mínimo

### Requirement: Aprobar solo con cumplimiento, promedio y presupuesto
El sistema MUST aprobar una renovación solo si la evaluación de permanencia del periodo es Cumple, el promedio alcanza el mínimo de renovación del programa, el monto del siguiente periodo está reservado y no hay una consecuencia por incumplimiento pendiente. Al aprobar, MUST cambiar la solicitud a Aprobada y la beca a Renovada, MUST sumar un periodo cubierto, MUST fijar el monto aprobado del nuevo periodo y MUST registrar RenovacionAprobada y BecaRenovada. (RN-20, INV-BEC-08)

#### Scenario: CA-57.1 Aprobación
- **GIVEN** una solicitud con permanencia Cumple, promedio 16 frente a un mínimo de 15 y 675 reservados
- **WHEN** el Coordinador aprueba
- **THEN** la beca queda Renovada con un periodo cubierto más y monto aprobado de 675 para el nuevo periodo

#### Scenario: CA-57.5 Renovación sucesiva
- **GIVEN** una beca Renovada con una nueva solicitud que cumple
- **WHEN** se aprueba
- **THEN** sigue Renovada con un periodo cubierto más

#### Scenario: CA-57.3 Sin cumplimiento no se aprueba
- **GIVEN** una permanencia No cumple
- **WHEN** el Coordinador intenta aprobar
- **THEN** el sistema rechaza la acción y no cambia nada

#### Scenario: Promedio bajo el mínimo
- **GIVEN** una solicitud con promedio 13 frente a un mínimo de 15
- **WHEN** el Coordinador intenta aprobar
- **THEN** el sistema rechaza la acción

#### Scenario: Consecuencia pendiente
- **GIVEN** una propuesta de consecuencia sin decidir
- **WHEN** el Coordinador intenta aprobar
- **THEN** el sistema lo rechaza e indica que primero debe decidirse la consecuencia

### Requirement: Reserva de presupuesto pendiente
El sistema MUST reutilizar la reserva confirmada de la misma solicitud. Si falta, MUST reintentar cuando exista monto para reservar. Mientras el resultado esté pendiente, MUST informar que la reserva está en curso y MUST NOT aprobar hasta que se confirme. Si no hay presupuesto, MUST informar el disponible. (FA-2, INV-BEC-15)

#### Scenario: CA-57.4 Presupuesto
- **GIVEN** una solicitud sin reserva y un disponible menor al monto
- **WHEN** se intenta aprobar
- **THEN** no se aprueba y se informa el disponible

#### Scenario: Reserva en curso
- **GIVEN** una solicitud sin reserva efectiva
- **WHEN** el Coordinador intenta aprobar
- **THEN** el sistema vuelve a pedir la reserva e informa que está en curso
- **AND** al confirmarse la reserva el Coordinador puede aprobar

### Requirement: Rechazar con motivo
El sistema MUST exigir motivo para rechazar una solicitud; al rechazarla MUST cambiarla a Rechazada, MUST registrar RenovacionRechazada, MUST coordinar la liberación de la reserva que exista y recuperarla ante un fallo transitorio, y MUST notificar el motivo al Becario. La beca MUST conservar su estado y quedar encaminada a Concluida al terminar el periodo en curso (o, si ya terminó, en la siguiente ejecución de la conclusión de becas). (FA-1, FA-5, INV-BEC-09)

#### Scenario: CA-57.2 Rechazo académico
- **GIVEN** una solicitud con promedio 13 frente a un mínimo de 15 y 675 reservados
- **WHEN** el Coordinador la rechaza con motivo
- **THEN** la solicitud queda Rechazada y el comprometido baja 675
- **AND** la beca queda Concluida al terminar el periodo

#### Scenario: Rechazo sin motivo
- **GIVEN** una solicitud pendiente
- **WHEN** el Coordinador la rechaza sin motivo
- **THEN** el sistema no registra el rechazo

#### Scenario: Rechazo por falta de presupuesto
- **GIVEN** un programa sin disponible
- **WHEN** el Coordinador rechaza con el motivo "sin presupuesto disponible en el programa"
- **THEN** la solicitud queda Rechazada sin afectar el registro académico del becario

### Requirement: Solicitud en espera del reporte
Si el reporte académico del periodo aún no fue evaluado, la solicitud MUST aparecer "en espera del reporte académico" y MUST NOT admitir decisión. (FA-4)

#### Scenario: Reporte sin evaluar
- **GIVEN** una solicitud cuyo reporte no fue evaluado
- **WHEN** el Coordinador intenta decidir
- **THEN** el sistema no lo permite

### Requirement: Cambio de periodo sin interrupción
Cambiar el periodo actual MUST NOT interrumpir la solicitud ni cambiar el estado de la beca hasta la decisión. (RN-24)

#### Scenario: CA-57.6 Sin interrupción
- **GIVEN** una solicitud pendiente
- **WHEN** cambia el periodo actual
- **THEN** la beca conserva su estado hasta la decisión

### Requirement: Autorización y concurrencia en la evaluación de renovaciones
El sistema MUST permitir decidir solo al Coordinador responsable del programa con verificación en dos pasos y sin conflicto declarado con el becario. Dos decisiones simultáneas sobre la misma beca MUST serializarse y la segunda MUST rechazarse si el estado ya cambió. (RD-23, RN-02, INV-BEC-01)

#### Scenario: Coordinador de otro programa
- **GIVEN** un Coordinador sin asignación al programa
- **WHEN** intenta aprobar o rechazar
- **THEN** el sistema le niega el acceso

#### Scenario: Aprobar mientras se revoca la beca
- **GIVEN** una beca que se revoca al mismo tiempo que se aprueba su renovación
- **WHEN** ambas operaciones se procesan
- **THEN** solo una prospera y la otra se rechaza porque el estado ya cambió

### Requirement: Bitácora y notificación de la decisión
Cada decisión MUST quedar en la bitácora con el actor, la beca, el periodo, la justificación o el motivo, la fecha y la hora mediante RenovacionAprobada, BecaRenovada o RenovacionRechazada, guardada junto con el cambio. Los registros MUST NOT poder editarse ni eliminarse. El sistema MUST notificar al Becario el resultado y, al aprobar, al Administrador financiero que puede programar los desembolsos; una falla al notificar MUST NOT revertir la decisión. (RN-03)

#### Scenario: Registro en bitácora
- **GIVEN** una renovación aprobada
- **WHEN** se guarda
- **THEN** la bitácora contiene RenovacionAprobada y BecaRenovada con el Coordinador, la beca, el periodo, la fecha y la hora

#### Scenario: Falla de la notificación
- **GIVEN** una decisión registrada
- **WHEN** falla el envío de la notificación
- **THEN** la decisión queda guardada y la notificación se reintenta

### Requirement: Marca de becas sin solicitud al cerrar la ventana
Al cerrar la ventana de renovación, el sistema MUST identificar las becas Activas o Renovadas con periodos disponibles y sin solicitud, MUST marcarlas "sin solicitud de renovación", MUST registrar RenovacionNoSolicitada y MUST notificar a cada Becario que su beca concluirá al terminar el periodo y al Coordinador la lista. (RF-26, RN-14)

#### Scenario: CA-58.1 Sin solicitud
- **GIVEN** una beca Activa sin solicitud al cerrar la ventana
- **WHEN** se ejecuta el proceso de cierre
- **THEN** queda marcada y el Becario es avisado

#### Scenario: Beca con duración cumplida no se marca
- **GIVEN** una beca que ya cubrió su duración
- **WHEN** se cierra la ventana
- **THEN** no se marca como sin solicitud

### Requirement: Conclusión al terminar el periodo
Al terminar el periodo, el sistema MUST cambiar a Concluida cada beca Activa o Renovada que no pidió renovación (sin excepción autorizada), cuya renovación fue rechazada o que completó su duración, y MUST registrar BecaConcluida con su causa. Concluida MUST ser definitiva. (RN-19, RN-20, INV-BEC-02, INV-BEC-10)

#### Scenario: CA-58.1 Sin solicitud concluye
- **GIVEN** una beca marcada sin solicitud
- **WHEN** termina el periodo
- **THEN** queda Concluida con la causa "sin solicitud de renovación"

#### Scenario: CA-58.2 Duración cumplida
- **GIVEN** una beca Renovada de 4 periodos que cubrió el cuarto
- **WHEN** termina el periodo
- **THEN** queda Concluida con la causa "duración cumplida"

#### Scenario: CA-58.3 Renovación rechazada
- **GIVEN** una renovación Rechazada
- **WHEN** termina el periodo
- **THEN** la beca queda Concluida y se publica la causa "renovación rechazada" para liberar su cupo

#### Scenario: CA-58.6 Definitiva
- **GIVEN** una beca Concluida
- **WHEN** cualquier usuario intenta reactivarla o renovarla
- **THEN** el sistema lo rechaza e indica que debe postular de nuevo

### Requirement: Becas que no se concluyen
El sistema MUST NOT concluir una beca con una solicitud de renovación Pendiente de evaluación ni una beca Suspendida; para esta última MUST alertar al Coordinador para que la resuelva. (FA-2, FA-3, RN-24)

#### Scenario: CA-58.4 Pendiente no interrumpe
- **GIVEN** una solicitud Pendiente de evaluación
- **WHEN** termina el periodo
- **THEN** la beca no cambia de estado

#### Scenario: Pendiente que luego se rechaza
- **GIVEN** una beca con solicitud Pendiente que no concluyó al terminar el periodo
- **WHEN** el Coordinador rechaza la solicitud
- **THEN** la beca concluye en la siguiente ejecución del proceso

#### Scenario: CA-58.5 Suspendida
- **GIVEN** una beca Suspendida sin solicitud
- **WHEN** termina el periodo
- **THEN** no pasa a Concluida y el Coordinador recibe la alerta

### Requirement: Excepción del programa a la conclusión
Si el programa define una excepción a la conclusión automática, el sistema MUST avisar al Coordinador, quien puede autorizar con justificación una solicitud tardía dentro de un plazo; al autorizarla MUST registrar SolicitudTardiaAutorizada y retirar la marca "sin solicitud". (FA-1)

#### Scenario: Solicitud tardía autorizada
- **GIVEN** un programa con excepción y una beca marcada sin solicitud
- **WHEN** el Coordinador autoriza una solicitud tardía con justificación
- **THEN** se retira la marca y el Becario puede solicitar la renovación dentro del plazo
- **AND** se registra SolicitudTardiaAutorizada

#### Scenario: Programa sin excepción
- **GIVEN** un programa sin excepción
- **WHEN** el Coordinador intenta autorizar una solicitud tardía
- **THEN** el sistema lo rechaza

### Requirement: Plazo de gracia ante desembolsos pendientes
Si quedan desembolsos programados del periodo que terminó, el sistema MUST avisar al Administrador financiero antes de concluir y MUST esperar un plazo de gracia configurable (5 días por defecto) para que los confirme. (FA-4)

#### Scenario: Desembolsos programados
- **GIVEN** una beca por concluir con desembolsos programados del periodo
- **WHEN** termina el periodo
- **THEN** el Administrador financiero es avisado y la beca concluye al vencer el plazo de gracia

### Requirement: Procesos interrumpidos sin duplicados
Si un proceso se interrumpe, al reanudarse MUST procesar solo las becas que siguen sin concluir, sin repetir liberaciones ni notificaciones. (FA-5)

#### Scenario: Reanudación
- **GIVEN** un proceso que concluyó una parte de las becas antes de interrumpirse
- **WHEN** se reanuda
- **THEN** procesa solo las pendientes y no repite notificaciones

### Requirement: Efectos de BecaConcluida en Desembolsos y Programas
Al concluir, el sistema MUST publicar BecaConcluida con su causa, la versión y la hora, y MUST NOT cancelar desembolsos ni liberar presupuesto de forma síncrona: los demás servicios reaccionan por el evento. (Decisión 5)

#### Scenario: Conclusión publicada
- **GIVEN** una beca que concluye
- **WHEN** el cambio se confirma
- **THEN** se publica BecaConcluida con su causa, la versión y la hora

### Requirement: Autorización, bitácora y notificación
Autorizar una solicitud tardía MUST permitirse solo al Coordinador responsable con verificación en dos pasos. Cada RenovacionNoSolicitada, SolicitudTardiaAutorizada y BecaConcluida MUST quedar en la bitácora con la beca, la causa o justificación, la fecha y la hora, guardada junto con el cambio, y MUST NOT poder editarse ni eliminarse. El sistema MUST notificar al Becario, al Coordinador y al Administrador financiero; una falla al notificar MUST NOT revertir el cambio. (RD-23, RN-03)

#### Scenario: Registro en bitácora
- **GIVEN** una beca que concluye
- **WHEN** se guarda
- **THEN** la bitácora contiene BecaConcluida con la beca, la causa, la fecha y la hora

#### Scenario: Falla de la notificación
- **GIVEN** una conclusión registrada
- **WHEN** falla el envío de la notificación
- **THEN** la beca permanece Concluida y la notificación se reintenta

### Requirement: Solicitud de pausa de una beca Activa o Renovada
El sistema MUST aceptar la solicitud de pausa solo de una beca Activa o Renovada, con motivo, fecha de inicio, fecha de fin y un justificante guardado en el almacenamiento de la Fundación; MUST registrarla Pendiente y registrar PausaSolicitada, sin cambiar la beca ni sus desembolsos programados. (RF-27, RN-21, INV-BEC-11)

#### Scenario: CA-59.1 Solicitud válida
- **GIVEN** un máximo de 180 días calendario
- **WHEN** el Becario solicita una pausa del 2027-03-01 al 2027-06-30 por licencia médica con su constancia
- **THEN** queda Pendiente y el Coordinador es notificado

#### Scenario: CA-59.4 Sin cambio de estado
- **GIVEN** una solicitud Pendiente
- **WHEN** se consulta la beca
- **THEN** sigue Activa y sus desembolsos Programados

#### Scenario: CA-59.5 Justificante guardado
- **GIVEN** una solicitud registrada
- **WHEN** se revisan sus archivos
- **THEN** el justificante está en el servicio de archivos de la Fundación asociado a la beca

### Requirement: Validación de fechas y duración
El sistema MUST rechazar la solicitud si el inicio está en el pasado, si el fin no es posterior al inicio o si la duración, sumando las extensiones, excede la duración máxima de pausa del programa, e MUST informar el máximo. (FA-1, FA-4 de HU-60)

#### Scenario: CA-59.2 Excede el máximo
- **GIVEN** un máximo de 180 días calendario
- **WHEN** se solicita una pausa de 240 días
- **THEN** el sistema la rechaza e informa el máximo

#### Scenario: Inicio en el pasado
- **GIVEN** una fecha de inicio anterior a hoy
- **WHEN** el Becario envía la solicitud
- **THEN** el sistema la rechaza

#### Scenario: Fin anterior al inicio
- **GIVEN** una fecha de fin igual o anterior al inicio
- **WHEN** el Becario envía la solicitud
- **THEN** el sistema la rechaza

#### Scenario: Extensión que supera el máximo
- **GIVEN** una pausa aprobada de 120 días y un máximo de 180 días
- **WHEN** el Becario solicita una extensión contigua de 90 días
- **THEN** el sistema la rechaza e informa el máximo

### Requirement: Justificante obligatorio y válido
El sistema MUST rechazar la solicitud sin justificante o con un archivo inválido e MUST indicar qué debe adjuntarse. (FA-2, RD-01)

#### Scenario: CA-59.3 Justificante obligatorio
- **GIVEN** una solicitud sin justificante
- **WHEN** el Becario la envía
- **THEN** no se registra e indica qué adjuntar

### Requirement: Estado de la beca y una sola solicitud pendiente
El sistema MUST rechazar la solicitud de una beca Suspendida, Otorgada, Concluida o Revocada, informando el estado, y MUST NOT permitir una segunda solicitud mientras haya una Pendiente. (FA-3, INV-BEC-11)

#### Scenario: Beca que no está Activa ni Renovada
- **GIVEN** una beca Suspendida
- **WHEN** el Becario solicita una pausa
- **THEN** el sistema la rechaza e informa el estado

#### Scenario: Segunda solicitud
- **GIVEN** una solicitud de pausa Pendiente
- **WHEN** el Becario envía otra
- **THEN** el sistema la rechaza

### Requirement: Retiro de la solicitud
Mientras esté Pendiente, el Becario MUST poder retirar la solicitud y el retiro MUST quedar registrado como SolicitudDePausaRetirada. (FA-4)

#### Scenario: Retiro
- **GIVEN** una solicitud Pendiente
- **WHEN** el Becario la retira
- **THEN** queda retirada y se registra SolicitudDePausaRetirada

#### Scenario: Retiro de una solicitud ya decidida
- **GIVEN** una solicitud Aprobada
- **WHEN** el Becario intenta retirarla
- **THEN** el sistema lo rechaza

### Requirement: Aviso urgente
Si la fecha de inicio es en menos de 3 días (configurable), el sistema MUST advertir al Coordinador que la decisión es urgente. (FA-5)

#### Scenario: Inicio próximo
- **GIVEN** una solicitud con inicio en 2 días
- **WHEN** se registra
- **THEN** el Coordinador recibe el aviso marcado como urgente

### Requirement: Titularidad del Becario en las solicitudes de pausa
El sistema MUST permitir solicitar, consultar y retirar pausas solo al Becario titular, a partir de su sesión, y MUST negar cualquier otro acceso sin modificar nada. (RD-23)

#### Scenario: Pausa de otra beca
- **GIVEN** un Becario autenticado
- **WHEN** intenta solicitar la pausa de la beca de otro becario
- **THEN** el sistema le niega el acceso

### Requirement: Bitácora y notificación
Cada solicitud y cada retiro MUST quedar en la bitácora con el actor, la beca, las fechas, la fecha y la hora mediante PausaSolicitada o SolicitudDePausaRetirada, guardados junto con el cambio. Los registros MUST NOT poder editarse ni eliminarse. El sistema MUST notificar al Coordinador y confirmar al Becario; una falla al notificar MUST NOT revertir la solicitud. (RN-03)

#### Scenario: Registro en bitácora
- **GIVEN** una solicitud válida
- **WHEN** se guarda
- **THEN** la bitácora contiene PausaSolicitada con el Becario, la beca, las fechas, la fecha y la hora

#### Scenario: Falla de la notificación
- **GIVEN** una solicitud registrada
- **WHEN** falla el envío al Coordinador
- **THEN** la solicitud queda guardada y la notificación se reintenta

### Requirement: Bandeja de pausas por evaluar
El sistema MUST mostrar al Coordinador responsable cada solicitud de pausa Pendiente con el motivo, las fechas, la duración frente al máximo, el justificante y el indicador de programados del periodo o su indisponibilidad temporal (D14). MUST NOT mostrar casos de becarios con conflicto declarado. (RN-02)

#### Scenario: Descarga privada del justificante
- **GIVEN** una solicitud pendiente visible para el Coordinador
- **WHEN** descarga el justificante
- **THEN** recibe el documento con Cache-Control no-store sin conocer la ruta de almacenamiento

#### Scenario: D14 no disponible
- **WHEN** la consulta financiera no responde
- **THEN** la bandeja sigue disponible con detalleFinancieroDisponible falso y hayProgramados null

#### Scenario: Solicitud completa
- **GIVEN** una solicitud de pausa Pendiente
- **WHEN** el Coordinador abre la bandeja
- **THEN** ve el motivo, las fechas, la duración frente al máximo y el justificante

### Requirement: Aprobar una pausa
El sistema MUST permitir al Coordinador aprobar una solicitud Pendiente de una beca Activa o Renovada, MUST registrar PausaAprobada y, en la fecha de inicio (de inmediato si es hoy), MUST suspender la beca con tipo pausa solicitada, la acción esperada "presentar constancia de reincorporación y matrícula al terminar la pausa" y fecha de revisión igual a la fecha de fin. MUST aplicar la pausa una sola vez. (RF-27, RN-21, INV-BEC-11)

#### Scenario: Aprobación tardía
- **GIVEN** el inicio ya pasó y el fin es posterior al día local
- **WHEN** se aprueba
- **THEN** se suspende de inmediato sin efectos retroactivos

#### Scenario: Fallo al suspender
- **WHEN** falla la suspensión de una aprobación inmediata o el fin ya no es futuro
- **THEN** la solicitud permanece Pendiente sin registrar eventos

#### Scenario: CA-60.1 Inicio inmediato
- **GIVEN** una solicitud Pendiente con inicio hoy y fin 2027-06-30
- **WHEN** el Coordinador la aprueba
- **THEN** la beca queda Suspendida con tipo pausa solicitada y fecha de revisión 2027-06-30
- **AND** se registran PausaAprobada y BecaSuspendida

#### Scenario: CA-60.2 Inicio futuro
- **GIVEN** una solicitud con inicio 2027-03-01
- **WHEN** se aprueba el 2027-02-20
- **THEN** la beca sigue Activa hasta el 2027-03-01 y ese día queda Suspendida

#### Scenario: La pausa se aplica una sola vez
- **GIVEN** una pausa aprobada ya aplicada
- **WHEN** el proceso diario se ejecuta otra vez
- **THEN** no se aplica de nuevo ni se repite el evento

### Requirement: La pausa no concluye, no revoca y no es incumplimiento
Una pausa aprobada MUST NOT concluir ni revocar la beca, MUST NOT contarse como incumplimiento ni afectar la renovación, y MUST dejar el presupuesto comprometido intacto. (CA-60.3, RN-21, RN-19)

#### Scenario: CA-60.3 No concluye la beca
- **GIVEN** una pausa aprobada
- **WHEN** se consulta la beca
- **THEN** no está Concluida ni Revocada y su presupuesto comprometido no cambia

#### Scenario: Pausa no es incumplimiento
- **GIVEN** una beca en pausa aprobada
- **WHEN** se evalúa el historial de la beca
- **THEN** la pausa no aparece como consecuencia por incumplimiento

### Requirement: Rechazar una pausa con motivo
El sistema MUST exigir motivo para rechazar una solicitud; al rechazarla MUST cambiarla a Rechazada, MUST registrar PausaRechazada y MUST notificar el motivo al Becario, sin cambiar la beca. (FA-1, FA-2)

#### Scenario: CA-60.4 Rechazo
- **GIVEN** una solicitud Pendiente
- **WHEN** el Coordinador la rechaza con motivo
- **THEN** la beca no cambia y el Becario recibe el motivo

#### Scenario: Rechazo sin motivo
- **GIVEN** una solicitud Pendiente
- **WHEN** el Coordinador la rechaza sin motivo
- **THEN** el sistema no lo registra

### Requirement: La beca cambió antes del inicio
Si antes de la fecha de inicio la beca fue suspendida por otra causa, revocada o concluida, el sistema MUST NOT aplicar la pausa e MUST informar al Coordinador. (FA-3)

#### Scenario: Beca revocada antes del inicio
- **GIVEN** una pausa aprobada con inicio futuro y una beca que se revoca antes
- **WHEN** llega la fecha de inicio
- **THEN** la pausa no se aplica y el Coordinador es informado

#### Scenario: Beca suspendida por otra causa
- **GIVEN** una pausa aprobada con inicio futuro y una beca suspendida por incumplimiento
- **WHEN** llega la fecha de inicio
- **THEN** la pausa no se aplica y el Coordinador es informado

### Requirement: Efectos financieros de la aplicación de una pausa
Al aplicar la pausa, el sistema MUST publicar BecaSuspendida con el tipo, la acción esperada, la fecha de revisión, la versión y la hora, y MUST NOT detener pagos de forma síncrona: el servicio de pagos reacciona por el evento y notifica al Administrador financiero. (Decisión 5)

#### Scenario: Privacidad del motivo
- **WHEN** se aprueba la solicitud y se aplica la suspensión
- **THEN** los eventos y la bitácora usan la justificación operativa sin motivo privado, documento ni ruta

#### Scenario: Suspensión publicada
- **GIVEN** una pausa que se aplica
- **WHEN** el cambio se confirma
- **THEN** se publica BecaSuspendida con tipo pausa solicitada, acción esperada, fecha de revisión, versión y hora

### Requirement: Autorización del Coordinador para evaluar pausas
El sistema MUST permitir decidir solo al Coordinador responsable del programa con verificación en dos pasos y sin conflicto declarado con el becario. Dos decisiones simultáneas sobre la misma beca MUST serializarse. (RD-23, RN-02)

#### Scenario: Conflicto declarado
- **GIVEN** un Coordinador con conflicto declarado con el Becario
- **WHEN** consulta la bandeja o intenta acceder directamente
- **THEN** la solicitud se oculta y se deniegan descarga, aprobación y rechazo

#### Scenario: Coordinador de otro programa
- **GIVEN** un Coordinador sin asignación al programa
- **WHEN** intenta aprobar o rechazar
- **THEN** el sistema le niega el acceso

### Requirement: Bitácora y notificación de la evaluación de pausas
Cada decisión y aplicación MUST registrarse en la bitácora inmutable junto con el cambio mediante PausaAprobada, PausaRechazada o BecaSuspendida (tipo pausa). El sistema MUST notificar al Becario lo que debe presentar al regresar (el aviso a finanzas ocurre por reacción a `BecaSuspendida` en Área 4/Comunicaciones); una falla al notificar MUST NOT revertir la decisión. (RN-03)

#### Scenario: Registro en bitácora
- **GIVEN** una pausa aprobada
- **WHEN** se guarda
- **THEN** la bitácora contiene PausaAprobada con el Coordinador, la beca, las fechas, la fecha y la hora

#### Scenario: Falla de la notificación
- **GIVEN** una decisión registrada
- **WHEN** falla el envío de la notificación
- **THEN** la decisión queda guardada y la notificación se reintenta

### Requirement: Línea de tiempo cronológica de la beca
El sistema MUST mostrar para cada beca una línea de tiempo en orden cronológico, del más antiguo al más reciente, con su otorgamiento, la carta y el compromiso, cada desembolso, cada reporte académico y su evaluación, cada renovación, suspensión, pausa y reactivación y su conclusión o revocación, construida a partir de la bitácora. Cada evento MUST mostrar fecha y hora, qué ocurrió y, si aplica, el documento asociado. (RF-28, RN-03)

#### Scenario: CA-61.1 Orden cronológico
- **GIVEN** una beca otorgada en 2026-1, con dos desembolsos, un reporte académico y una renovación a 2026-2
- **WHEN** el Becario consulta
- **THEN** ve esos eventos en orden de fecha

#### Scenario: CA-61.2 Completa
- **GIVEN** una beca con una suspensión y su reactivación
- **WHEN** se consulta la línea de tiempo
- **THEN** ambas aparecen con su motivo y su fecha

#### Scenario: Documento asociado
- **GIVEN** un reporte con constancias
- **WHEN** el Becario abre el detalle del evento
- **THEN** ve el documento asociado

### Requirement: Filtros y detalle de un evento
El Becario MUST poder filtrar la línea de tiempo por tipo de evento o por periodo y abrir el detalle de un evento. (HU-61 paso 4)

#### Scenario: Filtro por periodo
- **GIVEN** una línea de tiempo con eventos de 2026-1 y 2026-2
- **WHEN** el Becario filtra por 2026-2
- **THEN** solo ve los eventos de ese periodo

### Requirement: Detalle según el rol
El sistema MUST mostrar a cada rol solo los detalles que le corresponden: el Becario MUST ver el motivo y la acción esperada de una suspensión; el Coordinador, el Administrador financiero y la Dirección MUST ver además quién tomó la decisión y su justificación. La línea de tiempo MUST NOT mostrar al Becario la justificación interna ni a ningún rol el número de cuenta completo. (RNF de confidencialidad, FA-1)

#### Scenario: CA-61.3 Detalle por rol
- **GIVEN** una suspensión
- **WHEN** la consulta el Becario
- **THEN** ve el motivo y la acción esperada
- **AND** cuando la consulta el Coordinador ve además quién la decidió y su justificación

#### Scenario: Sin datos sensibles
- **GIVEN** una beca con datos de pago registrados
- **WHEN** cualquier rol consulta su línea de tiempo
- **THEN** no aparece el número de cuenta completo

### Requirement: Acceso solo a lo propio o a lo asignado
El sistema MUST permitir al Becario ver únicamente la línea de tiempo de su beca, y a la Fundación solo la de becas de los programas a los que tiene acceso, y MUST negar cualquier otro acceso sin modificar nada ni revelar información de la beca. (CA-61.4, FA-4, RD-23)

#### Scenario: CA-61.4 Solo lo propio
- **GIVEN** un Becario autenticado
- **WHEN** solicita la línea de tiempo de otra beca
- **THEN** el sistema le niega el acceso

#### Scenario: Coordinador de otro programa
- **GIVEN** un Coordinador sin asignación al programa de la beca
- **WHEN** solicita su línea de tiempo
- **THEN** el sistema le niega el acceso

### Requirement: Varias becas y beca recién otorgada
Si la persona tuvo varias becas, el sistema MUST listarlas y dejar elegir una. Si una beca solo tiene eventos de otorgamiento, MUST mostrarlos e indicar el próximo paso esperado (compromiso o datos de pago). (FA-2, FA-3)

#### Scenario: Varias becas
- **GIVEN** un Becario con dos becas
- **WHEN** abre su historial
- **THEN** el sistema las lista y le deja elegir una

#### Scenario: Beca recién otorgada
- **GIVEN** una beca Otorgada de un programa que exige compromiso
- **WHEN** el Becario consulta
- **THEN** ve el otorgamiento y el próximo paso "entregar el compromiso"

### Requirement: Consulta sin efectos
La consulta de la línea de tiempo MUST ser de solo lectura: MUST NOT generar eventos, registros de bitácora ni notificaciones. Si parte de los hitos de otros servicios no está disponible, el sistema MUST mostrar los disponibles e indicar que la vista es parcial. (RN-03)

#### Scenario: Consulta sin cambios
- **GIVEN** una beca con línea de tiempo
- **WHEN** se consulta varias veces
- **THEN** no se crean registros ni eventos

#### Scenario: Hitos de otro servicio no disponibles
- **GIVEN** que los hitos de desembolsos no pueden obtenerse en ese momento
- **WHEN** el Becario consulta
- **THEN** ve los hitos disponibles y el aviso de que la vista es parcial

### Requirement: Consulta interna de uso de periodo en Gestión de Becas
`Ascenso.GestionDeBecas` MUST exponer `GET /internos/periodos/{codigo}/en-uso` protegido con rol `Integracion` o `ServicioInterno`. Debe validar el formato `AAAA-N` y reportar `enUso: true` si existe una beca (en cualquier estado, incluidas Concluida y Revocada), una renovación, un seguimiento académico, un reporte académico o una ventana de renovación ligada al periodo. (CA-78.6)

#### Scenario: Periodo en uso, libre o inválido
- **GIVEN** un periodo con formato `AAAA-N`
- **WHEN** Administración consulta `GET /internos/periodos/{codigo}/en-uso` con JWT válido
- **THEN** responde `200` con `{ codigo, enUso, motivo }` (`enUso: true` con motivo si hay datos ligados), `400` para formato inválido y `503` si falla la lectura

### Requirement: Entrega de ReporteAcademicoTardio a Reportería
`Ascenso.GestionDeBecas` MUST entregar `ReporteAcademicoTardio` también a Reportería (con `promedio` y `escalaMaxima`), no solo a Comunicaciones, de modo que Reportería reciba la entrega tardía aunque Comunicaciones no esté configurada. (§2.3.1)

#### Scenario: Entrega tardía a Reportería con o sin Comunicaciones
- **GIVEN** un mensaje `ReporteAcademicoTardio` en `outbox_mensajes`
- **WHEN** el despachador lo procesa con Reportería configurada (y opcionalmente sin Comunicaciones)
- **THEN** lo entrega a Reportería conservando `promedio` y `escalaMaxima`, y a Comunicaciones sin `promedio`

### Requirement: escalaMaxima explícita en la proyección universitaria certificada
Al publicar `ProyeccionAcademicaCertificada` (que Reportería recibe re-etiquetado como `ReporteAcademicoRecibido`), `Ascenso.GestionDeBecas` MUST incluir `escalaMaxima: 20` explícito, coherente con la normalización a 0–20 del certificado. (§2.6.3)

#### Scenario: Proyección certificada con escala 0–20
- **GIVEN** un `ReporteAcademicoCertificadoPorUniversidad` sin condiciones pendientes
- **WHEN** Gestión de Becas encola la proyección académica
- **THEN** el mensaje `ProyeccionAcademicaCertificada` incluye `escalaMaxima: 20` y Reportería lo recibe como `ReporteAcademicoRecibido`
