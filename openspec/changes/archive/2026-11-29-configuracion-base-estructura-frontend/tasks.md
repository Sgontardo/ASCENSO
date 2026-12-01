# Tasks — Base de Frontend, Design System y Estructura Modular (`src/Web`)

## 1. Inicialización del proyecto Next.js y estructura de carpetas

- [x] 1.1 Inicializar `src/Web/` con Next.js (App Router, TypeScript `strict: true`, Tailwind CSS, ESLint) y configurar `Vitest` + `React Testing Library` + `@testing-library/jest-dom` (`npm test`, `npm run lint`, `npm run build`). Verificar que `vitest run` ejecuta correctamente.
- [x] 1.2 Crear la estructura modular por áreas: `src/app/(publico)/login/page.tsx`, `src/app/(portal)/layout.tsx`, `src/app/(portal)/inicio/page.tsx`, rutas iniciales por área (`postulacion`, `evaluacion`, `programas`, `desembolsos`, `seguimiento`, `comunicaciones`, `identidad`), carpetas `src/features/<area>/.gitkeep` para las 7 áreas y `src/shared/{ui,api,auth,utils}`. Actualizar `.env.example` con `NEXT_PUBLIC_KEYCLOAK_URL`, `NEXT_PUBLIC_KEYCLOAK_REALM`, `NEXT_PUBLIC_KEYCLOAK_CLIENT_ID` y `NEXT_PUBLIC_AUTH_MODO` sin secretos.

## 2. Tokens del Figma y componentes base `shared/ui/` (TDD)

- [x] 2.1 Escribir primero pruebas de componentes en `src/Web/src/shared/ui/__tests__/` cubriendo: `Boton` (5 variantes + estado `cargando`), `Insignia` (5 tonos con punto indicador), `Campo` (label, ayuda, error accesible `aria-invalid`), `TarjetaKpi` (barra de color, valor y detalle), `Avatar`, `Tabla` (filas, estado vacío y resaltado de fila/corte), `Modal` (apertura, cierre por botón/`Escape`, `role="dialog"`) y `LogoMarca`; confirmar fallo rojo inicial.
- [x] 2.2 Configurar `Plus Jakarta Sans` en `src/app/layout.tsx`, definir todos los tokens oficiales de color y tipografía de Figma en `src/app/globals.css`, e implementar los componentes en `src/shared/ui/` hasta pasar todas las pruebas en verde.

## 3. Cliente HTTP (`shared/api/`) y sesión/autorización (`shared/auth/`) (TDD)

- [x] 3.1 Escribir pruebas unitarias TDD en `src/Web/src/shared/api/__tests__/clienteHttp.test.ts` cubriendo: construcción de URL con `NEXT_PUBLIC_API_URL`, inyección de `Authorization: Bearer` y `X-Correlation-Id`, parseo de `ProblemDetails` (`400` con errores por campo, `403`, `404`, `409`, `422`, `503`), callback ante `401` y error de red controlado; confirmar rojo inicial.
- [x] 3.2 Implementar `src/shared/api/errores.ts` y `src/shared/api/clienteHttp.ts` y verificar que las pruebas pasan en verde.
- [x] 3.3 Escribir pruebas TDD en `src/Web/src/shared/auth/__tests__/` cubriendo: `navegacionPorRol` (filtrado por `Postulante`, `Coordinador`, `MiembroDelComite` sin Jefatura vs. con `esJefaturaDelComite`), `GuardiaDeRuta` (sin sesión redirige a `/login`, rol no autorizado muestra acceso denegado `403` sin renderizar hijos), y restricción del modo simulado cuando `NODE_ENV === "production"`; confirmar rojo inicial.
- [x] 3.4 Implementar `src/shared/auth/` (`tipos.ts`, `AuthContext.tsx` con soporte Keycloak PKCE + modo simulado en desarrollo/pruebas, `GuardiaDeRuta.tsx`, `navegacionPorRol.ts`) y `src/shared/utils/formato.ts`; verificar todas las pruebas en verde.

## 4. Shell del portal, pantalla `/login` y verificación de navegación (TDD)

- [x] 4.1 Escribir pruebas TDD para `ShellDelPortal` y `/login` verificando renderizado del sidebar `#0e2419` con badge de rol, topbar con período académico y avatar, botón de cierre de sesión, menú móvil colapsable y redirección de `/login` autenticado; confirmar rojo inicial.
- [x] 4.2 Implementar `ShellDelPortal.tsx`, `src/app/(portal)/layout.tsx`, `src/app/(portal)/inicio/page.tsx`, `src/app/(publico)/login/page.tsx` y placeholders limpios por área; verificar todas las pruebas en verde.

## 5. Documentación de equipo y verificación integral

- [x] 5.1 Crear `src/Web/README.md` explicando la arquitectura (`app/`, `features/`, `shared/`), cómo cada área añade rutas y componentes sin colisiones, los tokens disponibles y cómo correr en modo simulado o con Keycloak/Gateway.
- [x] 5.2 Ejecutar `npm test`, `npm run lint` y `npm run build` dentro de `src/Web/`, verificar que no existen secretos ni credenciales en el repositorio, y validar con `openspec.cmd validate configuracion-base-estructura-frontend --strict`.

## Workflow follow-up

- Revisar el resultado visual en navegador levantando `src/Web` con `npm run dev` para contrastar fidelidad con el Figma antes de archivar.
- Archivar con `openspec.cmd archive configuracion-base-estructura-frontend --yes` y abrir el PR de `feature/configuracion-base-diseño-pantallas-frontend` hacia `develop` (merge a cargo de Sergio).
