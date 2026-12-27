## Why

En las pruebas con Keycloak real (2026-12-23), la columna "Quién" de la bitácora no servía para auditar:

- Los inicios de sesión con dos pasos y la configuración del segundo factor salían como "Ascenso.Administracion (proceso no informado) (Sistema)". Los trae de Keycloak un proceso, pero los hizo la persona.
- Los accesos denegados que informa otro servicio salían a nombre de la cuenta de servicio, con rol `default-roles-ascenso`.
- Ninguna fila de Administración traía el nombre del actor, así que la pantalla mostraba solo "Usuario (Rol)".
- La pantalla no mostraba nada hasta pulsar Buscar.

## What Changes

- **Trazabilidad:** HU-70 (paso 2: actor y rol), HU-71 (pasos 1 a 4), HU-74 y HU-77.
- **Dominio de Administración:** marcador `IHechoDeLaPersona` en `SesionIniciadaConDosPasos`, `SegundoFactorConfigurado`, `VerificacionEnDosPasosFallida` y `AccesoDenegado`.
- **`UnidadDeTrabajo` de Administración:**
  - En un hecho de la persona registrado por un proceso o un servicio, el actor es esa persona, con su rol (su tipo de usuario, o Postulante/Becario) y su nombre.
  - En los demás eventos, sigue siendo quien llama, ahora con su nombre (`actorNombre` en el `RegistroDeBitacora`).
- **Portal:**
  - La bitácora carga la primera página al abrir.
  - Si no hay nombre, "Quién" muestra un id corto que sirve para el filtro «Actor (id)».

## Capabilities

### Modified Capabilities

- `bitacora-de-auditoria`

## Impact

- **Administración:** Domain (un marcador) e Infrastructure (`UnidadDeTrabajo`). No hay migración: el nombre viaja solo en el mensaje del outbox, cuyo contrato ya admitía `actorNombre`.
- **Reportería:** sin cambios, porque `LectorDeRegistroRecibido` ya lee `actorNombre`.
- **Portal:** `features/reporteria`.
- Las filas anteriores no se reescriben, porque la bitácora es inalterable.
