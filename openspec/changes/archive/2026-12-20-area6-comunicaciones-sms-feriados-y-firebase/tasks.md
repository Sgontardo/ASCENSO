## 1. Pruebas primero (TDD — fase roja)

- [x] 1.1 Añadir pruebas unitarias (`xUnit + NSubstitute + FluentAssertions`, sin `Moq`) para normalización de `Destinatario.Telefono` (manteniendo `Entrega(Canal.Sms)` en `Notificacion.Crear` aun sin teléfono), `CanalesDelProgramaDesdeConfiguracion` (GUIDs válidos, vacío e inválido) y `CanalDeSms` (`Integracion.SmsSinTelefono`, texto plano `<= 320` caracteres, `CanalSmsHttp` con/sin `SMS_API_KEY` y error, `CanalSmsEnLog` sin datos sensibles).
- [x] 1.2 Añadir prueba de integración HU-62 FA-3 verificando entrega simultánea por correo y SMS para un programa habilitado en `NOTIFICACIONES_PROGRAMAS_CON_SMS` (y fallo controlado de SMS sin teléfono sin afectar plataforma ni correo).
- [x] 1.3 Añadir pruebas unitarias y de integración para feriados en `CalendarioHabil.DiasHabilesEntre`, `HorarioDeLaFundacion` (`FUNDACION_FERIADOS` / `Fundacion:Feriados` y excepción ante fecha malformada) y detección de consultas sin respuesta excluyendo feriados entre semana.
- [x] 1.4 Añadir pruebas unitarias y de integración para `AlmacenDeArchivosEnMemoria`, `AdjuntosDeConsultasEnAlmacen` (clave sanitizada `comunicaciones/consultas/{consultaId:D}/{adjuntoId:D}`), fallo `503` sin confirmar la transacción en `AbrirConsulta`, `EscribirEnConsulta`, `ResponderConsulta` y `DescargarAdjuntoDeConsulta`, `404` cuando el objeto no existe, rechazo de `AlmacenDeArchivos:UsarSimulado=true` fuera de `Development`, y verificación de ausencia de tabla `adjunto_de_consulta` tras migrar.
- [x] 1.5 Ejecutar `dotnet test src/Comunicaciones/Ascenso.Comunicaciones.sln` y confirmar la fase roja antes de implementar.

## 2. Canal SMS configurable por programa (Tarea 6.1 · HU-62 FA-3)

- [x] 2.1 Agregar `Telefono` opcional normalizado y `TieneTelefono` en `Destinatario` (`ValoresDeNotificacion.cs`) sin omitir la creación de `Entrega(Canal.Sms)` en `Notificacion.Crear`; mapear `destinatario_telefono` (`varchar(30)`) e ignorar `TieneTelefono` en `ComunicacionesDbContext.MapearNotificacion`.
- [x] 2.2 Propagar `string? Telefono = null` en `DestinatarioResuelto`, `CreadorDeNotificaciones`, `DirectorioDeDestinatariosSimulado` (`contacto["Telefono"]`) y `DirectorioDeDestinatariosHttp.ContactoDelUsuarioDto`.
- [x] 2.3 Definir `ICanalSms` en `PuertosDeNotificaciones.cs` e implementar `CanalDeSms`, `CanalSmsHttp`, `CanalSmsEnLog` y `CanalesDelProgramaDesdeConfiguracion` en `Infrastructure/Notificaciones/CanalesDeSms.cs`; registrar en `DependencyInjection.cs` reemplazando `SinCanalesAdicionales`.
- [x] 2.4 Ajustar `ApiDePrueba.cs` para conservar `CanalDeSms` junto a `CanalDeCorreoDePrueba` y registrar `CanalSmsDePrueba` para `ICanalSms` (expuesto como `_api.Sms`), sin activar SMS por defecto para `ProgramaConCoordinador`.

## 3. Feriados configurables en días hábiles (Tarea 6.2 · HU-66)

- [x] 3.1 Agregar parámetro opcional `IReadOnlySet<DateOnly>? feriados = null` en `CalendarioHabil.DiasHabilesEntre` (`Domain/Consultas/Consulta.cs`).
- [x] 3.2 Agregar propiedad `Feriados` con implementación por defecto vacía en `IHorarioDeLaFundacion` (`PuertosDeRecordatorios.cs`).
- [x] 3.3 Parsear y validar estrictamente (`YYYY-MM-DD`) `Fundacion:Feriados` y `FUNDACION_FERIADOS` en `HorarioDeLaFundacion` (`AdaptadoresDeRecordatorios.cs`) y pasar `_horario.Feriados` en `CasosDeConsultas.DiasHabiles`.

## 4. Firebase Storage para adjuntos y migración sin bytea (Tareas 5.1 y 5.2)

- [x] 4.1 Agregar `Google.Cloud.Storage.V1` versión `4.10.0` en `Ascenso.Comunicaciones.Infrastructure.csproj`.
- [x] 4.2 Definir `IAlmacenDeArchivos` (`Application/Abstracciones/AlmacenDeArchivos.cs`) e implementar `AlmacenDeArchivosFirebase`, `AlmacenDeArchivosEnMemoria` y `AlmacenDeArchivosNoDisponible` (`Infrastructure/Almacenamiento/AlmacenDeArchivos.cs`); registrar en `DependencyInjection.cs`.
- [x] 4.3 Añadir `"AlmacenDeArchivos:UsarSimulado"` a `clavesSimuladas` en `Program.cs` y configurar `"AlmacenDeArchivos": { "UsarSimulado": true }` en `appsettings.Development.json` y `ApiDePrueba.cs`.
- [x] 4.4 Actualizar `IAdjuntosDeConsultas` a `Task<Result>` / `Task<Result<byte[]?>>`, reemplazar `AdjuntosDeConsultasEnBase` y eliminar `AdjuntoDeConsultaGuardado` por `AdjuntosDeConsultasEnAlmacen` con clave `comunicaciones/consultas/{consultaId:D}/{adjuntoId:D}`, y actualizar `CasosDeConsultas.cs` (`AbrirConsulta`, `EscribirEnConsulta`, `ResponderConsulta`, `DescargarAdjuntoDeConsulta`) y `ComunicacionesDbContext.MapearProyeccionesDeConsultas`.
- [x] 4.5 Generar la migración EF Core única `Hu65AdjuntosEnFirebaseYSms` (`DropTable adjunto_de_consulta` + `AddColumn destinatario_telefono`).
- [x] 4.6 Crear `src/Comunicaciones/compose.firebase.yml` siguiendo el patrón de `src/Desembolsos/compose.firebase.yml` y documentar variables vacías (0 secretos) en `.env.example`: `SMS_WEBHOOK_URL=`, `SMS_API_KEY=`, `NOTIFICACIONES_PROGRAMAS_CON_SMS=`, `FUNDACION_FERIADOS=`, `COMUNICACIONES_FIREBASE_ARCHIVO=`.

## 5. Verificación y archivado OpenSpec

- [x] 5.1 Ejecutar `dotnet test src/Comunicaciones/Ascenso.Comunicaciones.sln` y verificar 0 fallos; verificar ausencia de secretos y de nuevas referencias a `Moq`.
- [x] 5.2 Validar `docker compose -f docker-compose.yml -f src/Comunicaciones/compose.firebase.yml config --quiet` (con variables placeholder en entorno de validación si aplica) y ejecutar `openspec validate area6-comunicaciones-sms-feriados-y-firebase --strict`.
- [x] 5.3 Sincronizar los deltas en `openspec/specs/notificaciones/spec.md` y `openspec/specs/consultas/spec.md` (conservando `## Purpose` y sin `## ADDED Requirements`).
- [x] 5.4 Marcar todos los checkboxes `[x]`, mover el change a `openspec/changes/archive/2026-12-20-area6-comunicaciones-sms-feriados-y-firebase/`, ejecutar `openspec validate --specs` y no ejecutar `git commit` ni `git push`.
