# Frontend de ASCENSO (`src/Web`)

Aplicación web de ASCENSO en **React + Next.js (App Router) + TypeScript + Tailwind CSS**.
Contiene el Design System oficial extraído de Figma, la arquitectura modular por áreas, el shell
del portal, el cliente HTTP y la sesión/roles de Keycloak.

## Requisitos

- Node.js **20.9 o superior** (probado con Node 24).
- npm.

## Puesta en marcha

```bash
cd src/Web
npm install
npm run dev          # http://localhost:3000
```

### Variables de entorno

Next.js lee las variables desde `src/Web/.env.local` (no desde la raíz del repositorio). Copia el
bloque `NEXT_PUBLIC_*` de `../../.env.example` a `src/Web/.env.local` y complétalo. No se commitea
ningún `.env*` con valores.

| Variable | Uso |
|---|---|
| `NEXT_PUBLIC_API_URL` | API Gateway (`http://localhost:5000`) o servicio local (`http://localhost:5002`). |
| `POSTULACIONES_API_URL` | Base de Postulaciones para Convocatorias y Mi perfil. Por defecto, `http://127.0.0.1:5001`. |
| `PROGRAMAS_API_URL` | Base de Programas (Área 3) para el proxy `/api/programas`. Por defecto, `http://127.0.0.1:5003`. En modo simulado las pantallas de Programas usan datos de demostración y no llaman a esta API. |
| `NEXT_PUBLIC_KEYCLOAK_URL` | URL del realm de Keycloak (Área 7). |
| `NEXT_PUBLIC_KEYCLOAK_REALM` | Realm del proyecto (p. ej. `ascenso`). |
| `NEXT_PUBLIC_KEYCLOAK_CLIENT_ID` | Cliente **público** del frontend (sin secreto). |
| `NEXT_PUBLIC_AUTH_MODO` | `simulado` solo en desarrollo/pruebas; vacío o `real` con Keycloak. |

### Modo simulado vs. Keycloak

- **Modo simulado** (`NEXT_PUBLIC_AUTH_MODO=simulado`): `/login` muestra un selector de usuarios de
  prueba (`Postulante`, `Coordinador`, `MiembroDelComite` con y sin Jefatura, etc.) y `/inicio`
  permite cambiar de usuario. Solo funciona con `NODE_ENV !== "production"`; en producción el modo
  simulado se ignora automáticamente.
- **Keycloak real**: al definir las tres variables `NEXT_PUBLIC_KEYCLOAK_*`, el botón de acceso
  inicia el flujo OAuth2 *Authorization Code + PKCE*; Keycloak regresa a `/login?code=...&state=...`
  y el proveedor canjea el código por el token. El JWT se envía en cada petición del
  `clienteHttp` y los endpoints lo validan en el backend.

## Arquitectura

```text
src/
├── app/                 # Rutas delgadas (App Router)
│   ├── (publico)/login/ # Acceso (sin layout del portal)
│   ├── (portal)/        # Rutas autenticadas: layout + ShellDelPortal
│   │   ├── inicio/
│   │   ├── postulacion/ evaluacion/ programas/ desembolsos/
│   │   └── seguimiento/ comunicaciones/ identidad/
│   └── layout.tsx       # Plus Jakarta Sans + AuthProvider
├── features/<area>/     # Módulos aislados de cada área (1 a 7)
└── shared/
    ├── ui/              # Design System (Boton, Tabla, Modal, ShellDelPortal…)
    ├── api/             # clienteHttp + ErrorDeApi (ProblemDetails)
    ├── auth/            # sesión, PKCE, navegación y GuardiaDeRuta
    └── utils/           # formatos de moneda, fecha y puntaje
```

Reglas de convivencia entre las 7 áreas:

1. **Rutas** en `src/app/(portal)/<area>/page.tsx`; son delgadas y no contienen lógica HTTP
   directa: delegan en `src/features/<area>/` o en `shared/api/`.
2. **Componentes y hooks** de negocio en `src/features/<area>/`; solo esa área los importa. Las
   piezas reutilizadas van a `shared/` y cualquier cambio allí se coordina con el equipo.
3. **Menú**: cada área agrega su entrada en `src/shared/auth/navegacionPorRol.ts` con sus roles
   (`roles`) y, si aplica, `requiereJefatura` / `distintivo`. El `ShellDelPortal` se actualiza solo.
4. **Protección**: envuelve la página en `GuardiaDeRuta` con `rolesPermitidos` (y `requiereJefatura`
   cuando corresponda). Un usuario sin sesión va a `/login`; sin permiso ve `403` sin cargar datos.
5. **Pruebas** junto al componente en `__tests__/` (Vitest + React Testing Library). TDD: la prueba
   primero.

## Tokens del Design System

Definidos en `src/app/globals.css` (`@theme`) y usables como utilidades de Tailwind:

| Token | Valor | Utilidad de ejemplo |
|---|---|---|
| `--color-marca-verde` | `#007a37` | `bg-marca-verde` |
| `--color-marca-verde-50` | `#e5f2ea` | `bg-marca-verde-50` |
| `--color-marca-amarillo` | `#fbc332` | `bg-marca-amarillo` |
| `--color-marca-amarillo-50` | `#fef6dd` | `bg-marca-amarillo-50` |
| `--color-marca-celeste` | `#38b2e3` | `bg-marca-celeste` |
| `--color-marca-celeste-oscuro` | `#16749c` | `text-marca-celeste-oscuro` |
| `--color-marca-celeste-50` | `#e6f5fb` | `bg-marca-celeste-50` |
| `--color-estado-peligro` | `#c93b3b` | `bg-estado-peligro` |
| `--color-estado-peligro-50` | `#fbeaea` | `bg-estado-peligro-50` |
| `--color-neutro-tinta` | `#0e2419` | `text-neutro-tinta` |
| `--color-neutro-fondo` | `#f5f6f1` | `bg-neutro-fondo` |
| `--color-neutro-superficie` | `#ffffff` | `bg-neutro-superficie` |
| `--color-neutro-borde` | `#e2e6df` | `border-neutro-borde` |
| `--color-neutro-texto-2` | `#55665c` | `text-neutro-texto-2` |
| `--color-neutro-texto-3` | `#8a978f` | `text-neutro-texto-3` |

Tipografía `Plus Jakarta Sans` (400/500/600/700) y escalas `text-titulo-1`, `text-titulo-2`,
`text-titulo-3`, `text-cuerpo-fuerte`, `text-cuerpo`, `text-pequeno`, `text-etiqueta`.

Componentes disponibles en `src/shared/ui/`: `LogoMarca`, `Boton`, `Insignia`, `Campo`,
`TarjetaKpi`, `Avatar`, `Tabla`, `Modal`, `Alerta`, `EstadoVacio`, `PasoAPaso` y `ShellDelPortal`.

## Cliente HTTP

`src/shared/api/clienteHttp.ts` expone `obtener`, `enviarPost`, `enviarPut` y `enviarDelete`.
Agrega `Authorization: Bearer <token>` y `X-Correlation-Id` en cada petición y traduce los
`ProblemDetails` (`400`, `401`, `403`, `404`, `409`, `422`, `503`) a `ErrorDeApi` (`estado`,
`codigo`, `mensaje`, `erroresPorCampo`). Un `401` cierra la sesión mediante el callback registrado
por `AuthProvider`.

## Scripts

| Comando | Descripción |
|---|---|
| `npm run dev` | Servidor de desarrollo. |
| `npm run build` | Compilación de producción (incluye TypeScript). |
| `npm start` | Sirve la compilación de producción. |
| `npm run lint` | ESLint. |
| `npm test` | Toda la suite con Vitest (una pasada). |
| `npm run test:watch` | Vitest en modo vigilancia. |
