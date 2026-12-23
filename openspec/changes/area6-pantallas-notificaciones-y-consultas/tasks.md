## 1. Pruebas primero

- [x] 1.1 Adaptador HTTP de Comunicaciones (rutas, multipart, `idCliente`).
- [x] 1.2 Campana con contador y evento en vivo (canal falso).
- [x] 1.3 Centro de notificaciones (lista, marcar leída, vacío, error).
- [x] 1.4 Mis consultas (validaciones, abrir, hilo, escribir, cerrar, cerrada sin formulario).
- [x] 1.5 Bandeja (filtro, resaltado, responder, derivar, cerrar).

## 2. Módulo `features/comunicaciones`

- [x] 2.1 Tipos, puerto `FuenteDeComunicaciones`, adaptadores HTTP y simulado, hooks.
- [x] 2.2 `CanalEnVivo` y adaptador SignalR (`@microsoft/signalr`).
- [x] 2.3 Componentes: `CampanaDeNotificaciones`, `CentroDeNotificaciones`, `MisConsultas`, `HiloDeConsulta`, `BandejaDeConsultas`.

## 3. Rutas, navegación y configuración

- [x] 3.1 Páginas `/comunicaciones`, `/comunicaciones/notificaciones`, `/comunicaciones/consultas`, `/comunicaciones/consultas/[id]`, `/comunicaciones/bandeja` y `/comunicaciones/bandeja/[id]` (el hilo en vista del personal).
- [x] 3.2 Campana en `ShellDelPortal` y entradas en `navegacionPorRol`. El shell recibe la campana por la prop `notificaciones` que le pasa el layout del portal, para que `shared/ui` no dependa de un módulo de negocio; sin la prop conserva el botón estático. El Miembro del Comité no recibe entradas nuevas en el menú (su navegación se limita a evaluación) y llega a sus notificaciones desde la campana.
- [x] 3.3 `NEXT_PUBLIC_COMUNICACIONES_API_URL` y `NEXT_PUBLIC_REPORTERIA_API_URL` en `.env.example`, `docker-compose.yml` y el `Dockerfile` del portal.

## 4. Verificación

- [x] 4.1 `vitest run`, `eslint` y `next build` del portal.
- [x] 4.2 `openspec validate area6-pantallas-notificaciones-y-consultas`.
