## ADDED Requirements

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
