# 19 · Arquitectura hexagonal y antipatrones

Aplica lo de la Clase 09: **el interior define los puertos, el exterior los implementa, y las dependencias apuntan hacia adentro** (Regla de Dependencia). La tecnología va aquí y en el `design.md` de OpenSpec, **no** en las HU ni en los specs (observación de la revisión del profesor).

## 1. Estilo general

- **Monolito modular** (tal como se modeló originalmente para las Áreas 6 y 7): un proceso backend, un módulo por bounded context. "Bounded Context no es microservicio" (Clase 08). ⚠️ `CLAUDE.md` exige microservicios: ver [20](20-decisiones-y-supuestos.md) §2.
- **Hexagonal en cada módulo**: Dominio ← Aplicación ← Adaptadores (entrada y salida).
- **Un esquema PostgreSQL por contexto** (`comunicaciones`, `reporteria`, `reporteria_lectura`, `auditoria`). Un módulo no lee tablas de otro: usa su puerto de consulta o sus eventos.
- **Eventos**: en proceso + tabla *outbox* por módulo, despachados por un trabajo en segundo plano. Permite pasar a un bus externo después sin tocar el dominio.

## 2. Tecnologías

| Necesidad | Elección | De dónde sale |
|---|---|---|
| Backend | C# / .NET (ASP.NET Core) | Stack obligatorio |
| Base de datos | PostgreSQL | Stack obligatorio |
| Trabajos en segundo plano y programados | Hangfire | Stack obligatorio |
| Tiempo real | WebSocket (SignalR en .NET) | HU-62, HU-65 (notas de diseño) |
| Archivos | Firebase Storage (cuenta existente de la Fundación) | Restricción técnica del cliente |
| Correo | Proveedor SMTP/API transaccional detrás de `ICanalDeCorreo` | Genérico |
| PDF | Librería de generación de PDF detrás de `IGeneradorDePdf` | — |

## 3. Estructura de la solución (.NET)

```text
src/
  SharedKernel/
    Ascenso.SharedKernel/                 # Ids, Actor, EntidadAfectada, IBitacora, IReloj, EventoDeIntegracion
  Modulos/
    Comunicaciones/
      Ascenso.Comunicaciones.Dominio/     # Notificacion, Plazo, Consulta, PoliticaDeComunicacion, servicios de dominio
      Ascenso.Comunicaciones.Aplicacion/  # casos de uso (comandos/consultas), puertos de salida, manejadores de eventos
      Ascenso.Comunicaciones.Infraestructura/  # repos EF Core, correo, SMS, Firebase, SignalR, Hangfire jobs
      Ascenso.Comunicaciones.Api/         # controladores/endpoints, hubs
    Reporteria/ ...                       # misma forma
    Auditoria/ ...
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
| Reportería | `OtorgarConsentimiento`, `RetirarConsentimiento`, `GenerarReporteDeImpacto`, `EnviarReporteDeImpacto`, `ConsultarConsolidado`, `ExportarConsolidado` | `IProyeccionStore`, `IGeneradorDePdf`, `IAlmacenDeArchivos`, `IConsultaDeDonantes`, `INotificador`, `IEmisorEnTiempoReal` | EF Core (lectura), PDF, Firebase, SignalR |
| Auditoría | `IBitacora.Registrar`, `ConsultarBitacora`, `ExportarBitacora`, `SolicitarExportacionParaAuditoria`, `VerificarIntegridad` | `IRegistroDeBitacoraStore`, `IConsultaFinanciera`, `IConsultaDeDocumentos`, `IAlmacenDeArchivos` | PostgreSQL (solo INSERT/SELECT), Firebase, ZIP |

## 5. Flujo de una decisión (ejemplo: revocar una beca, Área 4)

```mermaid
sequenceDiagram
    participant UI as React
    participant API as Endpoint (Área 4)
    participant AUT as Área 7<br/>ServicioDeAutorizacion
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
| Trazabilidad | Bitácora en la misma transacción, solo INSERT, encadenada y verificada a diario |
| Confidencialidad / protección de datos | `PoliticaDeEnmascaramiento`, `PoliticaDeAnonimizacion`; eventos sin datos sensibles; autorización del Área 7 en el servidor |
| Tiempo real | WebSocket para centro de notificaciones y consultas; reconexión con "datos actualizados a las HH:MM" |
| Procesamiento en segundo plano | Hangfire para envíos por lotes, recordatorios, exportaciones y verificación de integridad |
| Escalabilidad de uso / disponibilidad en picos | Lotes de envío con límite de concurrencia; proyecciones separadas; el pico de un cierre de ciclo no bloquea a otros usuarios |
| Accesibilidad / conectividad limitada | Mensajes de consulta con id de cliente para reenvío sin duplicar; notificaciones también por correo |

## 7. Pruebas

| Nivel | Qué se prueba | Herramientas |
|---|---|---|
| Dominio | Invariantes de cada agregado (I-N*, I-P*, I-C*, I-CO*, I-RI*, I-B*, I-E*) | xUnit, sin infraestructura (dobles: `RelojFijo`, repositorios en memoria) |
| Aplicación | Casos de uso con puertos falsos; escenarios de los specs | xUnit |
| Integración | Adaptadores reales: PostgreSQL (Testcontainers), outbox, trigger de bitácora | xUnit + Testcontainers |
| Arquitectura | Dependencias hacia adentro, módulos sin referencias cruzadas | NetArchTest |
| Extremo a extremo | Flujos críticos (consulta en tiempo real, envío masivo) | Playwright |

## 8. Antipatrones a evitar

| Antipatrón | Qué hacer |
|---|---|
| Bitácora escrita por un suscriptor de eventos asíncrono | Escribirla con `IBitacora.Registrar` dentro de la transacción de la decisión (I-B2) |
| `UPDATE` o `DELETE` sobre `auditoria.registro_bitacora` "para corregir" | No existe; el usuario de la aplicación solo tiene `INSERT`/`SELECT` y un disparador lo rechaza (I-B1) |
| Enviar el correo dentro de la transacción de la decisión | Encolarlo por outbox; una falla no revierte nada (RD-20) |
| Consultar las bases de las Áreas 1–5 para saber si una tarea se cumplió | Mantener el `Plazo` por eventos (D-A6-05) |
| Decidir una operación con datos de una proyección | Las proyecciones solo se consultan; las decisiones usan datos transaccionales |
| Datos socioeconómicos o cuentas completas en notificaciones, eventos, reportes o bitácora | `PoliticaDeEnmascaramiento` / `PoliticaDeAnonimizacion`; `DatoAutorizado` no los admite |
| Verificar permisos o alcance dentro de Comunicaciones o Reportería | Siempre por `IServicioDeAutorizacion` (Área 7) |
| Modelo anémico: `consulta.Estado = Cerrada` desde un servicio | Setters privados; solo se cambia por `Cerrar`, `Responder`, etc. |
| `DateTime.Now` en el dominio | `IReloj` (hora del servidor; reloj fijo en pruebas) |
| Entidades de dominio decoradas con atributos de EF | Configuración con Fluent API en `Infraestructura` |
