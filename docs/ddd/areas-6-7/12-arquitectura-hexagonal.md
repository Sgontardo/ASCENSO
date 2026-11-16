# 12 · Arquitectura (hexagonal por contexto)

Aplica lo de la Clase 09: **el interior define los puertos, el exterior los implementa, y las dependencias apuntan hacia adentro** (Regla de Dependencia). La tecnología va aquí y en el `design.md` de OpenSpec, **no** en las HU ni en los specs (observación de la revisión del profesor).

## 1. Estilo general

- **Monolito modular**: un proceso backend, un módulo por bounded context (los 5 de este paquete + los de las Áreas 1–5). "Bounded Context no es microservicio" (Clase 08).
- **Hexagonal en cada módulo**: Dominio ← Aplicación ← Adaptadores (entrada y salida).
- **Una base PostgreSQL con un esquema por contexto** (`comunicaciones`, `reporteria`, `reporteria_lectura`, `auditoria`, `acceso`, `calendario`). Un módulo no lee tablas de otro: usa su puerto de consulta o sus eventos.
- **Eventos**: en proceso + tabla *outbox* por módulo, despachados por un trabajo en segundo plano. Permite pasar a un bus externo después sin tocar el dominio.

## 2. Tecnologías (propuesta alineada con el curso y el documento del equipo)

| Necesidad | Elección | De dónde sale |
|---|---|---|
| Backend | C# / .NET (ASP.NET Core) | Lenguaje de los ejemplos del curso (Clases 08 y 09) |
| Frontend | React | Documento del equipo |
| Base de datos | PostgreSQL | Documento del equipo |
| Identidad, 2FA (TOTP), bloqueo por fuerza bruta | Keycloak (OIDC/JWT) | Notas de clase, HU-73 y HU-77 |
| Trabajos en segundo plano y programados | Hangfire | HU-78 (nota de diseño) |
| Tiempo real | WebSocket (SignalR en .NET) | HU-62, HU-65, HU-80 (notas de diseño) |
| Archivos | Firebase Storage (cuenta existente de la Fundación) | Restricción técnica del cliente |
| Correo | Proveedor SMTP/API transaccional detrás de `ICanalDeCorreo` | Genérico |
| PDF | Librería de generación de PDF detrás de `IGeneradorDePdf` | — |

Si el equipo usa otro backend, solo cambia esta tabla y los adaptadores; el modelo de los documentos 04–08 no cambia.

## 3. Estructura de la solución (.NET)

```text
src/
  SharedKernel/
    Ascenso.SharedKernel/                 # Ids, Dinero, Actor, EntidadAfectada, IBitacora, IReloj, EventoDeIntegracion
  Modulos/
    Comunicaciones/
      Ascenso.Comunicaciones.Dominio/     # Notificacion, Plazo, Consulta, PoliticaDeComunicacion, servicios de dominio
      Ascenso.Comunicaciones.Aplicacion/  # casos de uso (comandos/consultas), puertos de salida, manejadores de eventos
      Ascenso.Comunicaciones.Infraestructura/  # repos EF Core, correo, SMS, Firebase, SignalR, Hangfire jobs
      Ascenso.Comunicaciones.Api/         # controladores/endpoints, hubs
    Reporteria/ ...                       # misma forma
    Auditoria/ ...
    IdentidadYAcceso/ ...
    CalendarioAcademico/ ...
  Host/
    Ascenso.Api/                          # raíz de composición (Program.cs): registra adaptadores
tests/
  Ascenso.Comunicaciones.Dominio.Tests/   # sin base de datos ni correo (dobles)
  ...
  Ascenso.Arquitectura.Tests/             # verifica que Dominio no referencia Infraestructura ni otros módulos
```

Reglas de referencia (verificadas por pruebas de arquitectura):

- `*.Dominio` solo referencia `SharedKernel`.
- `*.Aplicacion` referencia su `Dominio` y `SharedKernel`.
- `*.Infraestructura` y `*.Api` referencian `Aplicacion`.
- Un módulo nunca referencia el `Dominio` de otro; habla por contratos publicados (`*.Contratos`: eventos de integración y DTO de consulta).

## 4. Puertos y adaptadores por contexto

| Contexto | Puertos de entrada (casos de uso) | Puertos de salida | Adaptadores de salida |
|---|---|---|---|
| Comunicaciones | `NotificarHito`, `EnviarNotificacion`, `EnviarRecordatoriosDelDia`, `AbrirConsulta`, `ResponderConsulta`, `CerrarConsulta`, `ConfigurarPoliticaDeComunicacion` | `ICanalDeCorreo`, `ICanalSms`, `IEmisorEnTiempoReal`, `IColaDeTrabajos`, `IAlmacenDeArchivos`, `IConsultaDeProgramas`, `IServicioDeAutorizacion`, repositorios | SMTP/API, SMS, SignalR, Hangfire, Firebase, EF Core |
| Reportería | `OtorgarConsentimiento`, `RetirarConsentimiento`, `GenerarReporteDeImpacto`, `EnviarReporteDeImpacto`, `ConsultarConsolidado`, `ConsultarPanel`, `ExportarConsolidado` | `IProyeccionStore`, `IGeneradorDePdf`, `IAlmacenDeArchivos`, `IConsultaDeDonantes`, `INotificador`, `IEmisorEnTiempoReal` | EF Core (lectura), PDF, Firebase, SignalR |
| Auditoría | `IBitacora.Registrar`, `ConsultarBitacora`, `ExportarBitacora`, `SolicitarExportacionParaAuditoria`, `VerificarIntegridad` | `IRegistroDeBitacoraStore`, `IConsultaFinanciera`, `IConsultaDeDocumentos`, `IAlmacenDeArchivos` | PostgreSQL (solo INSERT/SELECT), Firebase, ZIP |
| Identidad y Acceso | `CrearCuentaDePostulante`, `CrearUsuarioInterno`, `CambiarTipoYAlcance`, `DesactivarUsuario`, `CambiarPermisosDeTipo`, `DeclararConflictoDeInteres`, `Autorizar` | `IProveedorDeIdentidad`, `IConsultaDeProgramas`, repositorios | Keycloak Admin API + eventos de Keycloak, EF Core |
| Calendario | `CrearPeriodo`, `EditarPeriodo`, `EliminarPeriodo`, `ActivarAnticipadamente`, `CambiarPeriodoSegunFecha` | `ICalendarioRepository`, `IConsultaDeUsoDePeriodo` | EF Core, consultas a Áreas 1/3/5 |

## 5. Flujo de una decisión (ejemplo: revocar una beca, Área 4)

```mermaid
sequenceDiagram
    participant UI as React
    participant API as Endpoint (Área 4)
    participant AUT as Identidad y Acceso<br/>ServicioDeAutorizacion
    participant UC as Caso de uso RevocarBeca
    participant DB as PostgreSQL (una transacción)
    participant OB as Outbox
    participant COM as Comunicaciones
    participant REP as Reportería

    UI->>API: POST revocar (JWT + OTP)
    API->>AUT: Autorizar(sesión, RevocarBecas, beca)
    AUT-->>API: Permitido
    API->>UC: Ejecutar
    UC->>DB: guardar Beca (Revocada)
    UC->>DB: IBitacora.Registrar(BecaRevocada) ← mismo commit
    UC->>OB: BecaRevocada (integración) ← mismo commit
    DB-->>UC: commit OK (o todo falla junto)
    OB-->>COM: BecaRevocada (después del commit)
    COM->>COM: Notificacion al Becario, Finanzas, Dirección; anular plazos
    OB-->>REP: BecaRevocada
    REP->>REP: actualizar proyecciones → panel en tiempo real
```

Si el correo falla, la beca **sigue** Revocada (RD-20). Si la bitácora falla, la beca **no** queda Revocada (RD-31).

## 6. Atributos de calidad y cómo se cumplen

| RNF del PRD | Táctica |
|---|---|
| Confidencialidad / protección de datos | `ServicioDeAutorizacion` en el servidor; `PoliticaDeCamposSensibles`; `PoliticaDeEnmascaramiento`; eventos sin datos sensibles |
| Trazabilidad | Bitácora en la misma transacción, solo INSERT, encadenada y verificada a diario |
| Tiempo real | WebSocket para centro de notificaciones, consultas y panel; reconexión con "datos actualizados a las HH:MM" |
| Procesamiento en segundo plano | Hangfire para envíos por lotes, recordatorios, exportaciones, verificación de integridad y cambio de periodo |
| Consistencia bajo concurrencia | Concurrencia optimista (versión) en agregados; candado al sellar la bitácora; decisiones solo sobre datos transaccionales |
| Escalabilidad de uso / disponibilidad en picos | Lotes de envío con límite de concurrencia; proyecciones separadas; el pico de un cierre de ciclo no bloquea a otros usuarios |
| Accesibilidad / conectividad limitada | Mensajes de consulta con id de cliente para reenvío sin duplicar; notificaciones también por correo |

## 7. Pruebas

| Nivel | Qué se prueba | Herramientas |
|---|---|---|
| Dominio | Invariantes de cada agregado (I-N*, I-P*, I-C*, I-CO*, I-RI*, I-B*, I-E*, I-U*, I-T*, I-CI*, I-CA*) | xUnit, sin infraestructura (dobles: `RelojFijo`, repositorios en memoria) |
| Aplicación | Casos de uso con puertos falsos; escenarios de los specs | xUnit |
| Integración | Adaptadores reales: PostgreSQL (Testcontainers), Keycloak (contenedor), outbox, trigger de bitácora | xUnit + Testcontainers |
| Arquitectura | Dependencias hacia adentro, módulos sin referencias cruzadas | NetArchTest |
| Extremo a extremo | Flujos críticos (2FA, consulta en tiempo real, panel) | Playwright |
