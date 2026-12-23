## Why

La Auditoría al 100 % (§2.2, §6 y Anexo B) marca el Área 6 con 0/6 RF con interfaz: `/comunicaciones` es una página «Módulo en construcción», la campana del topbar no hace nada y los hubs de SignalR (`/hubs/notificaciones`, `/hubs/consultas`) no tienen cliente web, así que RF-29 y RF-32 no se pueden demostrar en el portal. Este change cubre el primer bloque de pantallas del Área 6: centro de notificaciones y consultas.

## What Changes

- **Trazabilidad:** RF-29 / HU-62 (notificaciones), RF-32 / HU-65 y HU-66 (consultas).
- **Módulo `features/comunicaciones`** con la misma estructura del resto del portal: puerto `FuenteDeComunicaciones`, adaptador HTTP hacia el servicio de Comunicaciones (CORS, `NEXT_PUBLIC_COMUNICACIONES_API_URL`, por defecto `http://localhost:5006`), adaptador simulado para el modo de sesión simulada y hooks de carga.
- **Cliente SignalR** (`@microsoft/signalr`) encapsulado en un adaptador `CanalEnVivo`, con token por `accessTokenFactory` y reconexión automática; en modo simulado no conecta.
- **Centro de notificaciones (HU-62):** la campana del topbar muestra las no leídas y se actualiza en vivo con `notificacionNueva`; `/comunicaciones/notificaciones` lista las notificaciones paginadas, marca como leída y lleva al enlace de cada una.
- **Consultas del solicitante (HU-65):** `/comunicaciones/consultas` lista mis consultas, abre una nueva sobre una postulación o beca propia (asunto, mensaje y adjunto PDF/JPG/PNG opcional), muestra el hilo, permite escribir y cerrar, y refresca en vivo con `consultaActualizada`.
- **Bandeja del personal (HU-66):** `/comunicaciones/bandeja` (Coordinador, Dirección, Administrador financiero) lista las consultas de su alcance con filtro por estado, resalta las que pasaron el límite de días hábiles, y desde el hilo permite responder, derivar al Administrador financiero y cerrar.
- **Navegación:** entradas «Notificaciones», «Mis consultas» y «Bandeja de consultas» por rol; `/comunicaciones` redirige a la vista que corresponde al rol.

## Capabilities

### Modified Capabilities

- `web-frontend`

## Impact

- **Portal (`src/Web`):** `features/comunicaciones/*`, `app/(portal)/comunicaciones/*`, `shared/ui/ShellDelPortal.tsx` (campana), `shared/auth/navegacionPorRol.ts` (entradas del Área 6), `package.json` (`@microsoft/signalr`).
- **Configuración:** `NEXT_PUBLIC_COMUNICACIONES_API_URL` en `.env.example` y en el `build.args` del portal en `docker-compose.yml`.
- **Backend:** sin cambios. Usa los endpoints y hubs existentes con las políticas del change `area6-7-politicas-explicitas-y-validadores`.
- **Otras áreas:** ninguna; la lista de postulaciones propias se lee con el cliente público `apiPostulaciones` del Área 1 sin modificarlo.
