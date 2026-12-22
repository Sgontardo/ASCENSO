## ADDED Requirements

### Requirement: Resolución HTTP real de contactos de postulantes, becarios y responsables de programa
`DirectorioDeDestinatariosHttp` in `Ascenso.Comunicaciones` SHALL resolve `Postulante` and `Becario` via Area 1 (`GET /internos/personas/{personaId}/contacto`), `TitularDeBeca` via local projections (`ExpedienteConocido` / `BecaVigenteParaPlazos`), and `CoordinadorDelPrograma` via Area 3 (`GET /internos/programas/{programaId}/responsables`) using M2M tokens and short cache keyed by `(Clase, Id)`.

#### Scenario: Contacto de postulante, becario y responsables se resuelve con caché por clase
- **WHEN** Comunicaciones resuelve destinatarios `Postulante`, `Becario` (con proyección local de `personaId` o respaldo de `CuentaDeBecario`) y `CoordinadorDelPrograma`
- **THEN** consulta los endpoints reales de Áreas 1 y 3 con JWT M2M, mapea los contactos y los cachea por `(Clase, Id)` sin mezclar entradas entre clases

#### Scenario: Errores HTTP o 404 no se cachean y preservan el reintento de la bandeja
- **WHEN** Área 1 o Área 3 responde `404` o un error (`401`, `403`, `5xx`, timeout o JSON inválido)
- **THEN** un `404` retorna lista vacía sin cachear y cualquier error retorna `Integracion.DirectorioDeDestinatariosNoDisponible` sin cachear

### Requirement: Plantillas de notificación para los 11 eventos adicionales del Área 5
`CatalogoDeNotificaciones` in `Ascenso.Comunicaciones` SHALL translate `ConsecuenciaDescartada`, `RenovacionRechazada`, `RenovacionNoSolicitada`, `SolicitudTardiaAutorizada`, `AvisoDeConclusion`, `BecaConcluida`, `PausaSolicitada`, `SolicitudDePausaRetirada`, `PausaAprobada`, `PausaRechazada`, and `PausaNoAplicada` aligned with `GestionDeBecas` payloads and RD-25.

#### Scenario: Eventos de consecuencias, conclusión y pausas generan avisos sin datos sensibles
- **WHEN** Comunicaciones procesa cualquiera de los 11 eventos con el payload emitido por `TraductorDeEventosDeOutbox` o `AvanceDeConclusion` (incluido `SolicitudTardiaAutorizada` sin `becarioId`)
- **THEN** crea las notificaciones para los destinatarios correspondientes (usando `TitularDeBeca` cuando falta `becarioId`) y omite `promedio`, `obtenido` y `justificacion` interna al becario
