## 1. Pruebas primero

- [x] 1.1 Integración: un acceso denegado informado por un servicio tiene como actor a la persona, con su tipo y su nombre.
- [x] 1.2 Integración: una operación de una persona registrada incluye `actorNombre`.
- [x] 1.3 Portal: la bitácora carga al abrir; un rango inválido no vuelve a buscar.

## 2. Implementación

- [x] 2.1 `IHechoDeLaPersona` en los eventos de sesión, segundo factor y acceso denegado.
- [x] 2.2 Resolución del actor en `UnidadDeTrabajo`.
- [x] 2.3 Carga inicial y "Quién" legible en `BitacoraDeAuditoria`.

## 3. Verificación

- [x] 3.1 `dotnet test` de Administración y `vitest` del portal.
- [x] 3.2 Prueba real: los inicios de sesión y las denegaciones nuevas salen con el nombre y el rol de la persona.
- [x] 3.3 `openspec validate area6-7-bitacora-actor-legible`.
