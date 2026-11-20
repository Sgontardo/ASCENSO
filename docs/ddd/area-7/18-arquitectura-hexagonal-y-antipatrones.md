# 18 · Arquitectura hexagonal y antipatrones

Aplica lo de la Clase 09: **el interior define los puertos, el exterior los implementa, y las dependencias apuntan hacia adentro** (Regla de Dependencia). La tecnología va aquí y en el `design.md` de OpenSpec, **no** en las HU ni en los specs (observación de la revisión del profesor).

## 1. Estilo general

- **Monolito modular** (tal como se modeló originalmente para las Áreas 6 y 7): un proceso backend, un módulo por bounded context. "Bounded Context no es microservicio" (Clase 08). ⚠️ `CLAUDE.md` exige microservicios: ver [19](19-decisiones-y-supuestos.md) §2.
- **Hexagonal en cada módulo**: Dominio ← Aplicación ← Adaptadores (entrada y salida).
- **Un esquema PostgreSQL por contexto** (`acceso`, `calendario`). Un módulo no lee tablas de otro: usa su puerto de consulta o sus eventos.
- **Eventos**: en proceso + tabla *outbox* por módulo, despachados por un trabajo en segundo plano.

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
  SharedKernel/
    Ascenso.SharedKernel/                 # Ids, CodigoDePeriodo, Actor, IBitacora, IReloj, EventoDeIntegracion
  Modulos/
    IdentidadYAcceso/
      Ascenso.IdentidadYAcceso.Dominio/          # Usuario, TipoDeUsuario, CatalogoDeIncompatibilidades, ConflictoDeInteres, ResponsableAlterno, ServicioDeAutorizacion
      Ascenso.IdentidadYAcceso.Aplicacion/       # casos de uso, puertos de salida, manejadores de eventos
      Ascenso.IdentidadYAcceso.Infraestructura/  # repos EF Core, adaptador Keycloak (ACL), caché de permisos
      Ascenso.IdentidadYAcceso.Api/              # endpoints de usuarios, tipos y conflictos
      Ascenso.IdentidadYAcceso.Contratos/        # IServicioDeAutorizacion y eventos publicados para las demás áreas
    CalendarioAcademico/ ...                     # misma forma
tests/
  Ascenso.IdentidadYAcceso.Dominio.Tests/
  Ascenso.CalendarioAcademico.Dominio.Tests/
  Ascenso.Arquitectura.Tests/
```

La `ProyeccionDeIndicadores` (panel) se implementa dentro del módulo `Reporteria` del Área 6 (D-A7-02).

Reglas de referencia (verificadas por pruebas de arquitectura):

- `*.Dominio` solo referencia `SharedKernel`.
- `*.Aplicacion` referencia su `Dominio` y `SharedKernel`.
- `*.Infraestructura` y `*.Api` referencian `Aplicacion`.
- Un módulo nunca referencia el `Dominio` de otro; habla por contratos publicados (`*.Contratos`).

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
