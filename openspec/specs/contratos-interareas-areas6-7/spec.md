# contratos-interareas-areas6-7 Specification

## Purpose

Congelar los contratos y acuerdos interáreas entre las Áreas 6 y 7 (`Comunicaciones`, `Reportería` y `Administración`) y las Áreas 1 a 5: eventos y payloads del seguimiento académico y renovación, contactos reales y nombre del becario, propagación de `identificacion` a Keycloak, clientes M2M y política de rutas internas/OTP, lista definitiva de permisos D-A7-08, documentos de soporte de auditoría, uso de periodo académico y búsqueda de postulante, estándar de pruebas y verificación de CA-80.6, y bitácora consolidada con enrutamiento de `EVENTOS_DESTINOS`.

## Requirements

### Requirement: Contrato de eventos de seguimiento académico y renovación (Área 5 → Área 6)
El acuerdo interáreas MUST fijar los nombres reales de eventos del Área 5 (`PeriodoDeReporteAbierto`, `VentanaDeRenovacionAbierta`, `ReporteAcademicoRecibido`, `ReporteAcademicoTardio`, `ReporteAcademicoCertificadoPorUniversidad`, `RenovacionSolicitada`, `RenovacionAprobada` y `ReservaDePresupuestoRechazada`), sus campos obligatorios y el emisor de las aperturas. (HU-63, HU-68, RF-30, RF-33)

#### Scenario: Cumplimiento por reporte universitario (CA-63.5)
- **GIVEN** un contrato congelado que incluye `ReporteAcademicoCertificadoPorUniversidad` como evento de entrega válida
- **WHEN** `Comunicaciones` implementa el manejador de plazos en el change correspondiente
- **THEN** el plazo de reporte académico se marca cumplido tanto con reporte del becario (`ReporteAcademicoRecibido`/`ReporteAcademicoTardio`) como con reporte certificado por la universidad

#### Scenario: Promedio con escala en Reportería (HU-68)
- **GIVEN** los eventos `ReporteAcademicoRecibido` y `ReporteAcademicoTardio` incluyen `promedio` y `escalaMaxima`
- **WHEN** `Reporteria` proyecta el rendimiento académico para el reporte de impacto
- **THEN** dispone de la regla acordada para normalizar y validar el promedio respecto de `escalaMaxima` sin descartar datos por escalas distintas

#### Scenario: Renovación ya solicitada (HU-63)
- **GIVEN** `GestionDeBecas` publica `RenovacionSolicitada` (HU-56) con `becaId`, `becarioId`, `programaId` y `periodo`
- **WHEN** existe un plazo abierto de ventana de renovación para ese becario y periodo
- **THEN** el contrato establece que `RenovacionSolicitada` cumple el plazo e impide recordatorios posteriores

### Requirement: Contrato de consulta de contactos reales y nombre de becario (Áreas 1, 3 y 7 → Comunicaciones y Reportería)
El acuerdo interáreas MUST definir las rutas internas de consulta de contacto (`GET /internos/usuarios/{id}/contacto` en Área 7, `GET /internos/personas/{personaId}/contacto` en Área 1 y `GET /internos/programas/{programaId}/responsables` en Área 3) sin exponer datos socioeconómicos, y MUST incluir el campo `nombre` en `BecarioHabilitado` (Área 3 → Reportería) para HU-68. (HU-62, HU-64 a HU-66, HU-68, RD-25)

#### Scenario: Contacto de postulante sin datos socioeconómicos
- **GIVEN** `Comunicaciones` necesita el correo y teléfono de un postulante por `personaId`
- **WHEN** consulta `GET /internos/personas/{personaId}/contacto` con JWT de servicio
- **THEN** recibe únicamente los datos de contacto necesarios para notificar, sin ingreso ni composición familiar

#### Scenario: Nombre disponible en perfil con consentimiento (HU-68)
- **GIVEN** un becario otorgó consentimiento para mostrar su nombre en reportes de impacto
- **WHEN** `Programas` emite `BecarioHabilitado` con el campo `nombre`
- **THEN** `Reporteria` puede mostrar el nombre real del becario en lugar de un texto de reemplazo

### Requirement: Contrato de propagación del atributo identificacion hacia Keycloak (Área 1 → Área 7)
El acuerdo interáreas MUST definir que `Postulaciones` emite `PerfilDePostulanteActualizado` al registrar o actualizar el perfil con `{ cuentaId, personaId, identificacion }`, y que `Administracion` propaga el atributo `identificacion` a la cuenta del usuario en Keycloak de forma idempotente (análogo a `becarioId`). (HU-40, HU-41, HU-73)

#### Scenario: Alta de perfil refleja identificacion en el JWT
- **GIVEN** una cuenta creada en `Administracion` sin cédula/identificación en Keycloak
- **WHEN** el postulante registra o actualiza su perfil en `Postulaciones` y se entrega `PerfilDePostulanteActualizado`
- **THEN** `Administracion` actualiza el atributo `identificacion` en Keycloak de forma idempotente para que aparezca en el siguiente JWT del usuario

### Requirement: Política de autenticación M2M en rutas internas y catálogo de clientes Keycloak
El acuerdo interáreas MUST enumerar todos los clientes confidenciales `client_credentials` requeridos (con scopes `roles` y `basic`, rol de realm y audiencia), definir qué rutas `/internos/*` exigen `PoliticaServicioInterno`, y fijar la transición segura de `/api/identidad/otp/*` para `Desembolsos` y `GestionDeBecas`. (HU-41, HU-43, HU-48, HU-77, RN-12)

#### Scenario: Transición segura de OTP sin romper consumidores
- **GIVEN** tanto `Desembolsos` como `GestionDeBecas` consumen `/api/identidad/otp/emitir` y `/api/identidad/otp/validar`
- **WHEN** se define el orden de despliegue en el acuerdo
- **THEN** la exigencia obligatoria de JWT M2M en `Administracion` solo se activa después de que ambos consumidores envíen su token de servicio

### Requirement: Lista definitiva de permisos del personal (D-A7-08)
El acuerdo interáreas MUST congelar el catálogo fijo de permisos para las Áreas 1 a 7 y los pares de incompatibilidad (RD-24), manteniendo la decisión D-A7-04 (`ProgramarDesembolsos` y `ConfirmarDesembolsos` permitidos en el tipo base `AdministradorFinanciero`), alineado exactamente con `TiposDeUsuario.cs` en `Ascenso.Administracion`. (HU-76, HU-77, RF-37, RD-24)

#### Scenario: Autorización por permiso independiente del nombre del rol
- **GIVEN** la Dirección crea un tipo de usuario personalizado con rol de Keycloak `PersonalInterno`
- **WHEN** un microservicio consulta `/internos/autorizacion/*` usando el catálogo D-A7-08 congelado
- **THEN** la decisión se toma por el permiso y alcance vigentes, no por el nombre del rol del JWT

### Requirement: Contrato de documentos de soporte para auditoría externa (Áreas 2, 3 y 4 → Reportería)
El acuerdo interáreas MUST fijar la ruta `GET /internos/auditoria/documentos/{documentoId}` con JWT M2M y el comportamiento fail-soft ante `404` o ausencia de archivo para que `Reporteria` incluya el registro en `faltantes.csv` sin abortar el paquete ZIP. (HU-72 FA-2, RF-36, RN-13)

#### Scenario: Documento faltante sin abortar exportación
- **GIVEN** `Reporteria` arma un paquete de auditoría externa y solicita un documento de soporte por `documentoId`
- **WHEN** el servicio dueño responde `404`
- **THEN** `Reporteria` registra el documento en `faltantes.csv` y completa la generación del paquete ZIP

### Requirement: Contrato de consulta de uso de periodo académico y búsqueda de postulante (Áreas 1, 3 y 5 → Administración)
El acuerdo interáreas MUST definir `GET /internos/periodos/{codigo}/en-uso` en las Áreas 1, 3 y 5 (con comportamiento fail-closed fuera de `Development` en `Administracion`, CA-78.6) y `GET /internos/postulantes/buscar?termino=&programaId=` en el Área 1 sin devolver datos socioeconómicos ni contenido del expediente (HU-79, RD-25).

#### Scenario: Periodo en uso impide eliminación
- **GIVEN** `Administracion` solicita eliminar un periodo académico en estado `Futuro`
- **WHEN** alguna de las Áreas 1, 3 o 5 responde que el periodo está en uso (o no responde fuera de `Development`)
- **THEN** la eliminación se rechaza de forma segura para preservar la integridad referencial lógica

#### Scenario: Búsqueda para conflicto de interés sin datos sensibles
- **GIVEN** un Coordinador busca un postulante para declarar un conflicto de interés (HU-79)
- **WHEN** `Postulaciones` responde `GET /internos/postulantes/buscar?termino=&programaId=`
- **THEN** devuelve únicamente identificadores mínimos, nombre, cédula y programa, sin ingresos ni documentos

### Requirement: Criterios de verificación de reconexión y pruebas del plan de cierre
El acuerdo interáreas MUST establecer que en el cierre backend `CA-80.6` se verifica mediante cliente SignalR automatizado (desconexión, eventos intermedios, reconexión y recarga completa del panel), y MUST fijar `xUnit + NSubstitute + FluentAssertions` (con Testcontainers en integración) como estándar de pruebas para los changes de cierre de las Áreas 6 y 7. (HU-80, RNF de calidad y tiempo real)

#### Scenario: Reconexión automatizada de SignalR
- **GIVEN** un cliente SignalR conectado al hub `/hubs/indicadores` sufre una desconexión temporal mientras ocurren eventos de actualización
- **WHEN** el cliente se reconecta y consulta nuevamente el panel completo
- **THEN** recibe los datos actualizados y confirma el cumplimiento de `CA-80.6` sin depender de una pantalla del portal

### Requirement: Validación de entrada declarativa en Comunicaciones y Reportería
`Comunicaciones` and `Reporteria` MUST validate the shape of every command and query that carries user input with FluentValidation inside `ValidacionBehavior` (ids not empty, lengths, `csv`/`pdf` formats, `Desde <= Hasta` ranges, pagination and known enum values), before the handler runs. Each rule SHALL return the same `Validacion.*` error code and message the service already used, and business rules SHALL remain in the aggregate or the handler.

#### Scenario: Rango de fechas invertido en la bitácora
- **GIVEN** una búsqueda en la bitácora con `Desde` posterior a `Hasta`
- **WHEN** se envía la consulta
- **THEN** el servicio responde `400` con el código de rango inválido de la bitácora sin consultar la base de lectura

#### Scenario: Formato de exportación desconocido
- **GIVEN** una exportación de la bitácora o del consolidado institucional con formato `xlsx`
- **WHEN** se solicita
- **THEN** el servicio responde `400` con el código de formato inválido

#### Scenario: Consulta con asunto demasiado corto
- **GIVEN** un postulante que abre una consulta con asunto de 2 caracteres
- **WHEN** la envía
- **THEN** el servicio responde `400` con el código `Validacion.AsuntoDeConsulta`

#### Scenario: Paginación de notificaciones fuera de rango
- **GIVEN** un usuario que pide la página 0 o un tamaño mayor a 100
- **WHEN** consulta sus notificaciones
- **THEN** el servicio responde `400`

#### Scenario: Código específico conservado
- **GIVEN** un validador que declara un código `Validacion.*`
- **WHEN** la regla falla
- **THEN** la respuesta conserva ese código en lugar de `Validacion.Datos`
