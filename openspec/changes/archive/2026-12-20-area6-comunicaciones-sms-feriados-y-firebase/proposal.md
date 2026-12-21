## Why

Completar el cierre autocontenido de `Ascenso.Comunicaciones` (último change de Comunicaciones en el Bloque A): activar el canal adicional SMS configurable por programa (Tarea `6.1`, HU-62 FA-3), incorporar feriados configurables al cálculo de días hábiles de consultas sin respuesta (Tarea `6.2`, HU-66 FA-1/CA-66.5), y migrar los adjuntos de consultas a Firebase Storage mediante `IAlmacenDeArchivos` (`Google.Cloud.Storage.V1` `4.10.0`) eliminando la tabla `bytea` `comunicaciones.adjunto_de_consulta` (Tareas `5.1` y `5.2` de Comunicaciones, RD-01 / RN-13).

## What Changes

- **Canal SMS (Tarea `6.1`, HU-62 FA-3):**
  - Teléfono opcional normalizado en `Destinatario` / `DestinatarioResuelto` + columna nullable `destinatario_telefono` (`varchar(30)`) en `comunicaciones.notificacion`.
  - Puerto `ICanalSms`, canal `CanalDeSms : ICanalDeEnvio`, adaptadores `CanalSmsHttp` (`SMS_WEBHOOK_URL` / `SMS_API_KEY`) y `CanalSmsEnLog` (respaldo sin URL, sin datos sensibles).
  - `CanalesDelProgramaDesdeConfiguracion` (`Notificaciones:ProgramasConSms` / `NOTIFICACIONES_PROGRAMAS_CON_SMS`), reemplazando `SinCanalesAdicionales`.
  - Lectura opcional de `telefono` en `DirectorioDeDestinatariosSimulado` y `DirectorioDeDestinatariosHttp`.
- **Feriados configurables (Tarea `6.2`, HU-66):**
  - Parámetro opcional `IReadOnlySet<DateOnly>? feriados = null` en `CalendarioHabil.DiasHabilesEntre(...)`.
  - Propiedad `Feriados` (con implementación por defecto vacía) en `IHorarioDeLaFundacion`.
  - Carga y validación estricta `YYYY-MM-DD` en `HorarioDeLaFundacion` desde `FUNDACION_FERIADOS` y `Fundacion:Feriados`.
  - Paso de `_horario.Feriados` desde `CasosDeConsultas.DiasHabiles`.
- **Firebase Storage para adjuntos de consultas (Tareas `5.1` y `5.2` Comunicaciones):**
  - Paquete `Google.Cloud.Storage.V1` (`4.10.0`) en `Ascenso.Comunicaciones.Infrastructure.csproj`.
  - Puerto `IAlmacenDeArchivos` (`GuardarAsync`, `LeerAsync`, `EliminarAsync`) e implementaciones `AlmacenDeArchivosFirebase` (`FIREBASE_CREDENTIALS_PATH` / `FIREBASE_STORAGE_BUCKET`), `AlmacenDeArchivosEnMemoria` (solo `Development`, bloqueado fuera de `Development` en `Program.cs` mediante `AlmacenDeArchivos:UsarSimulado`) y `AlmacenDeArchivosNoDisponible` (fail-closed).
  - Actualización de `IAdjuntosDeConsultas` a operaciones asíncronas con `Result`, implementación `AdjuntosDeConsultasEnAlmacen` con clave sanitizada `comunicaciones/consultas/{consultaId:D}/{adjuntoId:D}`, y actualización de `CasosDeConsultas` para propagar HTTP `503` sin confirmar la transacción.
  - Eliminación de `AdjuntoDeConsultaGuardado` y `AdjuntosDeConsultasEnBase`.
  - Migración única `Hu65AdjuntosEnFirebaseYSms` (`DropTable adjunto_de_consulta` + `AddColumn destinatario_telefono`).
  - Overlay `src/Comunicaciones/compose.firebase.yml` siguiendo el patrón de `src/Desembolsos`.
  - Variables vacías documentadas en `.env.example` (0 secretos).

## Capabilities

### New Capabilities

Ninguna.

### Modified Capabilities

- `notificaciones`: entrega adicional por canal SMS configurable por programa (HU-62 FA-3), validación de teléfono al enviar y respaldo en log.
- `consultas`: feriados configurables en el cálculo de días hábiles (HU-66) y adjuntos en Firebase Storage sin almacenamiento `bytea` (RD-01 / RN-13).

## Impact

- `src/Comunicaciones/**`: Domain, Application, Infrastructure, Api, migración EF Core, `compose.firebase.yml` y pruebas Domain/Application/Integration con `xUnit + NSubstitute + FluentAssertions` (sin añadir `Moq`).
- `.env.example`: solo variables vacías documentadas, sin secretos.
- **Fuera de alcance:** `src/Reporteria` (Change `09`), `src/Administracion` (Change `15`), Áreas 1–5 (Bloque B).
