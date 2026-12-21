## ADDED Requirements

### Requirement: Feriados configurables en el cálculo de días hábiles

The system MUST exclude configured public holidays (loaded from `FUNDACION_FERIADOS` or `Fundacion:Feriados` in `YYYY-MM-DD` format) alongside Saturdays and Sundays when computing business days in `CalendarioHabil.DiasHabilesEntre` and detecting unanswered consultations, failing fast on malformed dates.

#### Scenario: Un feriado entre semana no cuenta como día hábil
- **WHEN** una fecha entre semana está configurada en `FUNDACION_FERIADOS` o `Fundacion:Feriados`
- **THEN** `CalendarioHabil.DiasHabilesEntre` y la detección de consultas sin respuesta excluyen esa fecha junto con sábados y domingos (HU-66 FA-1 / CA-66.5)

#### Scenario: Fecha de feriado malformada rechazada al iniciar
- **WHEN** `FUNDACION_FERIADOS` o `Fundacion:Feriados` contiene un valor distinto al formato estricto `YYYY-MM-DD`
- **THEN** `HorarioDeLaFundacion` lanza `InvalidOperationException` y no ignora silenciosamente la configuración inválida

### Requirement: Adjuntos de consultas en Firebase Storage sin almacenamiento bytea

The system MUST store and retrieve consultation attachments through `IAlmacenDeArchivos` backed by Firebase Storage (`Google.Cloud.Storage.V1`) using sanitized object keys without storing `bytea` blobs in PostgreSQL, fail closed with HTTP 503 when storage is unavailable, and forbid the in-memory store outside `Development`.

#### Scenario: Subida y descarga de adjunto mediante IAlmacenDeArchivos con clave sanitizada
- **WHEN** un usuario sube o descarga un adjunto en una consulta
- **THEN** `AdjuntosDeConsultasEnAlmacen` guarda y recupera el binario usando la clave `comunicaciones/consultas/{consultaId}/{adjuntoId}` sin incluir el nombre original del archivo en la clave del bucket

#### Scenario: Fallo del almacén de archivos devuelve 503 sin confirmar la consulta ni el mensaje
- **WHEN** `IAlmacenDeArchivos.GuardarAsync` falla al abrir o responder una consulta, o `LeerAsync` falla al descargar un adjunto
- **THEN** la operación responde HTTP `503` con `Integracion.AlmacenDeArchivosNoDisponible` sin confirmar la transacción de la consulta ni del mensaje; si `LeerAsync` devuelve `null`, responde `404`

#### Scenario: Esquema relacional sin tabla bytea de adjuntos
- **WHEN** se aplican las migraciones EF Core de `Ascenso.Comunicaciones`
- **THEN** la migración `Hu65AdjuntosEnFirebaseYSms` elimina la tabla `comunicaciones.adjunto_de_consulta` y el modelo no conserva entidades `bytea`

#### Scenario: Almacén en memoria prohibido fuera de Development
- **WHEN** el servicio inicia fuera del entorno `Development` con `AlmacenDeArchivos:UsarSimulado=true`
- **THEN** `Program.cs` lanza `InvalidOperationException` e impide el arranque
