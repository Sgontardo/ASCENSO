## Diseño técnico (`area6-pantallas-notificaciones-y-consultas`)

Arquitectura hexagonal en el portal, igual que `features/programas`: las pantallas dependen de un puerto y no del transporte.

### 1. Puertos y adaptadores

| Pieza | Archivo | Responsabilidad |
|---|---|---|
| `FuenteDeComunicaciones` (puerto) | `features/comunicaciones/fuenteDeComunicaciones.ts` | Operaciones de notificaciones y consultas; falla con `ErrorDeApi`. |
| `fuenteHttpDeComunicaciones` | `fuenteHttp.ts` | `ClienteHttp` con `baseUrl = NEXT_PUBLIC_COMUNICACIONES_API_URL` y el token de la sesión. Multipart para abrir y escribir. |
| `fuenteSimuladaDeComunicaciones` | `fuenteSimulada.ts` | Datos de demostración en memoria para `modo === "simulado"`. |
| `CanalEnVivo` (puerto) | `canalEnVivo.ts` | `suscribir(evento, manejador) → cancelar`. |
| `canalSignalR` | `canalSignalR.ts` | `HubConnectionBuilder` con `accessTokenFactory`, `withAutomaticReconnect()`; una conexión por hub y sesión. |
| `useFuenteDeComunicaciones`, `useCanalEnVivo` | `useComunicaciones.ts` | Eligen el adaptador según el modo de la sesión. |

### 2. Endpoints y eventos usados

| Pantalla | HTTP | Tiempo real |
|---|---|---|
| Campana y centro de notificaciones | `GET /api/comunicaciones/notificaciones?pagina&tamano`, `POST /api/comunicaciones/notificaciones/{id}/leida` | `/hubs/notificaciones` → `notificacionNueva` |
| Mis consultas | `GET .../consultas/mias`, `POST .../consultas` (multipart), `GET .../consultas/{id}`, `POST .../{id}/mensajes` (multipart), `POST .../{id}/cierre`, `GET .../{id}/mensajes/{mensajeId}/adjunto` | `/hubs/consultas` → `consultaActualizada` |
| Bandeja | `GET .../consultas/bandeja?estado`, `POST .../{id}/respuestas` (multipart), `POST .../{id}/derivacion`, `POST .../{id}/cierre` | `/hubs/consultas` → `consultaActualizada` |

Los expedientes propios del solicitante salen de `apiPostulaciones(token).mias()` (Área 1, solo lectura). El Becario también puede elegir «Beca» e ingresar la beca desde la lista de `GET /api/reporteria/mis-becas/privacidad` cuando esté disponible; si no, solo se ofrecen sus postulaciones.

### 3. Reglas en la interfaz (sin reemplazar las del servidor)

- Asunto de 3 a 120 caracteres, mensaje de 1 a 4.000, adjunto PDF/JPG/PNG: se validan antes de enviar para dar el aviso en el campo; el servidor sigue siendo la autoridad.
- Una consulta `Cerrada` oculta el formulario de mensaje (`admiteMensajes = false`).
- `idCliente` (UUID generado en el navegador) en cada envío para que un reintento no duplique el mensaje.
- Los errores `ErrorDeApi` se muestran con `Alerta` usando el `detail` del ProblemDetails.

### 4. Navegación por rol

| Entrada | Ruta | Roles |
|---|---|---|
| Notificaciones | `/comunicaciones/notificaciones` | todos |
| Mis consultas | `/comunicaciones/consultas` | Postulante, Becario |
| Bandeja de consultas | `/comunicaciones/bandeja` | Coordinador, Direccion, AdministradorFinanciero |

La entrada genérica «Comunicaciones» (Dirección y el rol «Auditor», pendiente de la matriz de roles) se conserva y lleva a `/comunicaciones`, que redirige según el rol.

### 5. Pruebas (TDD, Vitest + Testing Library)

- Adaptador HTTP: rutas, multipart e `idCliente`.
- Campana: cuenta de no leídas y aumento al recibir `notificacionNueva` (canal falso).
- Centro de notificaciones: lista, marcar leída, estado vacío y error.
- Mis consultas: validaciones del formulario, apertura, hilo, escribir, cerrar y ocultar el formulario si está cerrada.
- Bandeja: filtro por estado, resaltado, responder, derivar y cerrar.
