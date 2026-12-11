# 18 · Arquitectura hexagonal y antipatrones

Aplica lo de la Clase 09: **el interior define los puertos, el exterior los implementa, y las dependencias apuntan hacia adentro** (Regla de Dependencia). La tecnología va aquí y en el `design.md` de OpenSpec, **no** en las HU ni en los specs (observación de la revisión del profesor).

## 1. Estilo general

- **Tres microservicios para las Áreas 6 y 7** (decisión del equipo del 2026-12-06, D-A7-09). Este modelo se escribió primero como monolito modular; los bounded contexts no cambiaron, solo dónde se despliega cada uno:

| Microservicio | Bounded contexts | HU | Puerto local | Base |
|---|---|---|---|---|
| Comunicaciones (`src/Comunicaciones`) | Comunicaciones | HU-62 a HU-66 | 5006 | `ascenso_comunicaciones` |
| Reportería y Cumplimiento (`src/Reporteria`) | Reportería e Indicadores, Auditoría y Cumplimiento, panel de indicadores (Área 7) | HU-67 a HU-72, HU-80 | 5008 | `ascenso_reporteria` |
| Administración (`src/Administracion`) | Identidad y Acceso, Calendario Académico (Área 7) | HU-73 a HU-79 | 5007 | `ascenso_identidad` |

- **Hexagonal en cada microservicio**: Dominio ← Aplicación ← Infraestructura y Api, con la misma forma que `src/Evaluacion` (Área 2).
- **Una base por microservicio.** Identidad y Acceso y Calendario comparten la base de Administración, cada uno con sus tablas.
- **Eventos**: *outbox* en la misma transacción, despachado por Hangfire al `POST /internos/eventos` de cada destinatario con el sobre común.
- **Autorización**: cada API valida el JWT de Keycloak. Administración expone el servicio de autorización (`/internos/autorizacion/{contexto,decidir,accesos-denegados}`); Reportería lo consulta. No se creó un paquete compartido `Ascenso.Seguridad`.

## 2. Tecnologías

| Necesidad | Elección | De dónde sale |
|---|---|---|
| Backend | C# / .NET (ASP.NET Core) | Stack obligatorio |
| Base de datos | PostgreSQL | Stack obligatorio |
| Identidad, 2FA (TOTP), bloqueo por fuerza bruta | Keycloak (OIDC/JWT) | Stack obligatorio, HU-73 y HU-77 |
| Trabajos programados (cambio de periodo, aviso de periodo faltante) | Hangfire | HU-78 (nota de diseño) |
| Tiempo real (panel) | WebSocket (SignalR en .NET) | HU-80 (nota de diseño) |

## 3. Estructura de la solución (.NET)

```text
src/
  Administracion/
    Ascenso.Administracion.Domain/          # Cuentas, Usuarios, Autorizacion, Conflictos, Calendario, Verificacion
    Ascenso.Administracion.Application/     # casos de uso (MediatR), AutorizacionBehavior, puertos de salida
    Ascenso.Administracion.Infrastructure/  # EF Core, adaptador de Keycloak (ACL), traductor de eventos de Keycloak, Hangfire
    Ascenso.Administracion.Api/             # controladores, middleware de dos pasos
    tests/                                  # Domain, Application, Integration (Keycloak con Testcontainers) y Architecture
```

La `ProyeccionDeIndicadores` (panel) vive en el microservicio Reportería y Cumplimiento del Área 6 (D-A7-02).

Reglas de referencia (verificadas por pruebas de arquitectura):

- `*.Domain` no depende de nada de afuera.
- `*.Application` referencia su `Domain`, nunca `Infrastructure` ni `Api`.
- `*.Infrastructure` y `*.Api` referencian `Application`.
- Ningún servicio referencia el código de otro; habla por eventos de integración y APIs internas.

## 4. Puertos y adaptadores por contexto

| Contexto | Puertos de entrada (casos de uso) | Puertos de salida | Adaptadores de salida |
|---|---|---|---|
| Identidad y Acceso | `CrearCuentaDePostulante`, `CrearUsuarioInterno`, `CambiarTipoYAlcance`, `DesactivarUsuario`, `CambiarPermisosDeTipo`, `DeclararConflictoDeInteres`, `Autorizar` | `IProveedorDeIdentidad`, `IConsultaDeProgramas`, repositorios | Keycloak Admin API + eventos de Keycloak, EF Core |
| Calendario | `CrearPeriodo`, `EditarPeriodo`, `EliminarPeriodo`, `ActivarAnticipadamente`, `CambiarPeriodoSegunFecha` | `ICalendarioRepository`, `IConsultaDeUsoDePeriodo` | EF Core, consultas a Áreas 1/3/5 |

## 5. Pruebas

| Nivel | Qué se prueba | Herramientas |
|---|---|---|
| Dominio | Invariantes de cada agregado (I-U*, I-T*, I-CI*, I-CA*) y los 7 pasos de `Autorizar` | xUnit, sin infraestructura (dobles: `RelojFijo`, repositorios en memoria) |
| Aplicación | Casos de uso con puertos falsos; escenarios de los specs | xUnit |
| Integración | PostgreSQL (Testcontainers), Keycloak (contenedor), outbox | xUnit + Testcontainers |
| Arquitectura | Dependencias hacia adentro, módulos sin referencias cruzadas | NetArchTest |
| Extremo a extremo | Flujos críticos (2FA, panel en tiempo real) | Playwright |

## 6. Atributos de calidad y cómo se cumplen

| RNF del PRD | Táctica |
|---|---|
| Confidencialidad / protección de datos | `ServicioDeAutorizacion` en el servidor en cada operación; `PoliticaDeCamposSensibles`; respuesta uniforme al denegar |
| Seguridad de acceso | Segundo factor obligatorio para todo tipo interno; bloqueo por intentos fallidos; alerta por accesos denegados repetidos |
| Tiempo real | WebSocket para el panel; reconexión con "datos actualizados a las HH:MM" |
| Consistencia bajo concurrencia | Concurrencia optimista (versión) en agregados; calendario como instancia única |

## 7. Antipatrones a evitar

| Antipatrón | Qué hacer |
|---|---|
| Verificar permisos solo en el frontend o en el controlador | `ServicioDeAutorizacion.Autorizar` en cada caso de uso, en el servidor (RD-23) |
| Preguntar por el **nombre** del tipo (`if tipo == "Coordinador"`) | Preguntar por el **permiso** (`Permiso.EmitirRanking`) |
| Leer permisos y alcance solo del token JWT | Leerlos del modelo con caché corta invalidada por evento (D-A7-06) |
| Mensajes distintos para "no existe" y "no tiene permiso" | Respuesta uniforme (RD-34) |
| Modelar realms, clients o required actions de Keycloak en el dominio | Todo pasa por la ACL `IProveedorDeIdentidad` |
| Guardar contraseñas, secretos de 2FA u OTP en tablas propias, logs o eventos | Los gestiona el proveedor; nunca entran al modelo |
| Borrar un usuario | Desactivarlo (I-U3) |
| Cerrar renovaciones o reportes en curso al recibir `PeriodoActualCambiado` | Prohibido para todo consumidor (I-CA5) |
| Un registro de conflictos propio en cada área | Usar el registro único `ConflictoDeInteres` (D-A7-03) |
| `DateTime.Now` en el dominio | `IReloj` |
