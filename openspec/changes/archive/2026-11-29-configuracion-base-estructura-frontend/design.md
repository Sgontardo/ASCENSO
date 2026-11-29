# Design — Base de Frontend, Design System y Estructura Modular (`src/Web`)

## Context

Ver motivación en [proposal.md](proposal.md) y requisitos en [specs/web-frontend/spec.md](specs/web-frontend/spec.md).  
El frontend de ASCENSO debe construirse en **React + Next.js** (`docs/stack-tecnologico.md`) consumiendo los 7 microservicios a través del API Gateway (`:5000`, `NEXT_PUBLIC_API_URL`) o contra un servicio individual en desarrollo local (por ejemplo `:5002` para Área 2). Los tokens visuales, tipografía, paleta y componentes base provienen directamente del archivo Figma oficial **`ASCENSO — Plantilla de pantallas`** (página `00 · Fundamentos y componentes` y frames `01` a `03`).

## Goals / Non-Goals

**Goals:**
- Establecer `src/Web/` como la aplicación única Next.js (App Router + TypeScript strict + Tailwind CSS v4/v3) con aislamiento total por áreas para evitar conflictos entre integrantes.
- Materializar los tokens y componentes exactos del Figma en `src/shared/ui/`.
- Proveer `ShellDelPortal`, `/login` y `/inicio` funcionales como plantilla visual.
- Proveer `clienteHttp` tipado (`shared/api/`) y `AuthProvider` / `GuardiaDeRuta` (`shared/auth/`) listos para Keycloak PKCE y con simulador local para desarrollo TDD sin depender de tener Keycloak levantado en cada prueba unitaria.

**Non-Goals:**
- Implementar todavía las pantallas de negocio específicas de Área 2 (HU-14 a HU-25) ni las de otras áreas (se harán en changes separados a partir de esta base).
- Agregar un contenedor en `docker-compose.yml` para el frontend (corresponde a la fase 5 del plan cuando gateway + servicios estén integrados; aquí solo se deja `.env.example` listo con `NEXT_PUBLIC_*`).

## Decisions

### 1. Estructura de carpetas en `src/Web/` (*Feature-Based Architecture*)
```text
src/Web/
├── package.json
├── tsconfig.json                     # strict: true, alias "@/*" -> "./src/*"
├── next.config.ts (o .mjs)
├── vitest.config.ts
├── README.md                         # Guía corta para las 7 áreas
└── src/
    ├── app/
    │   ├── globals.css               # @theme / CSS custom properties desde Figma
    │   ├── layout.tsx                # Plus Jakarta Sans (next/font/google) + AuthProvider
    │   ├── page.tsx                  # Redirige a /inicio o /login según sesión
    │   ├── (publico)/
    │   │   └── login/page.tsx        # Pantalla de acceso alineada al frame "Acceso · Inicio de sesión"
    │   └── (portal)/
    │       ├── layout.tsx            # Aplica GuardiaDeRuta + ShellDelPortal
    │       ├── inicio/page.tsx       # Vista bienvenida por rol (y selector rápido en modo simulado)
    │       ├── postulacion/page.tsx  # Placeholder inicial Área 1
    │       ├── evaluacion/page.tsx   # Placeholder inicial Área 2 (subrutas vendrán en Flujos 1–3)
    │       ├── programas/page.tsx    # Placeholder inicial Área 3
    │       ├── desembolsos/page.tsx  # Placeholder inicial Área 4
    │       ├── seguimiento/page.tsx  # Placeholder inicial Área 5
    │       ├── comunicaciones/page.tsx # Placeholder inicial Área 6
    │       └── identidad/page.tsx    # Placeholder inicial Área 7
    ├── features/
    │   ├── postulacion/.gitkeep
    │   ├── evaluacion/.gitkeep
    │   ├── programas/.gitkeep
    │   ├── desembolsos/.gitkeep
    │   ├── seguimiento/.gitkeep
    │   ├── comunicaciones/.gitkeep
    │   └── identidad/.gitkeep
    └── shared/
        ├── api/
        │   ├── clienteHttp.ts        # Fetch wrapper con Bearer, correlación y ProblemDetails
        │   ├── errores.ts            # ErrorDeApi y parser ProblemDetails
        │   └── index.ts
        ├── auth/
        │   ├── tipos.ts              # RolAscenso, UsuarioSesion, ModoAuth
        │   ├── AuthContext.tsx       # Proveedor Keycloak PKCE + modo simulado solo dev/test
        │   ├── GuardiaDeRuta.tsx     # Redirección a /login o vista 403 AccesoDenegado
        │   ├── navegacionPorRol.ts   # Registro declarativo de menú por área y rol
        │   └── index.ts
        ├── ui/
        │   ├── LogoMarca.tsx
        │   ├── Boton.tsx
        │   ├── Insignia.tsx
        │   ├── Campo.tsx
        │   ├── TarjetaKpi.tsx
        │   ├── Avatar.tsx
        │   ├── Tabla.tsx
        │   ├── Modal.tsx
        │   ├── Alerta.tsx
        │   ├── EstadoVacio.tsx
        │   ├── PasoAPaso.tsx
        │   ├── ShellDelPortal.tsx
        │   └── index.ts
        └── utils/
            ├── formato.ts            # Moneda (es-VE / USD), fechas y puntajes a 2 decimales
            └── index.ts
```

### 2. Tokens oficiales extraídos de Figma (`globals.css`)
- **Colores exactos:**
  - `--color-marca-verde: #007a37` · `--color-marca-verde-50: #e5f2ea`
  - `--color-marca-amarillo: #fbc332` · `--color-marca-amarillo-50: #fef6dd`
  - `--color-marca-celeste: #38b2e3` · `--color-marca-celeste-oscuro: #16749c` · `--color-marca-celeste-50: #e6f5fb`
  - `--color-estado-peligro: #c93b3b` · `--color-estado-peligro-50: #fbeaea`
  - `--color-neutro-tinta: #0e2419` (sidebar, texto principal y banners destacados)
  - `--color-neutro-fondo: #f5f6f1` (fondo general de la aplicación)
  - `--color-neutro-superficie: #ffffff` (tarjetas, tablas, inputs y topbar)
  - `--color-neutro-borde: #e2e6df`
  - `--color-neutro-texto-2: #55665c` · `--color-neutro-texto-3: #8a978f`
- **Tipografía (`Plus Jakarta Sans` cargada con `next/font/google`, pesos 400, 500, 600, 700):**
  - `Título 1`: `28px`, weight `700`, line-height `1.2`, tracking `-0.6px`
  - `Título 2`: `20px`, weight `700`, line-height `1.2`, tracking `-0.3px`
  - `Título 3`: `16px`, weight `600`, line-height `1.45`
  - `Cuerpo fuerte`: `14px`, weight `600`, line-height `1.45`
  - `Cuerpo`: `14px`, weight `400`, line-height `1.45`
  - `Pequeño`: `12px`, weight `500`, line-height `1.45`
  - `Etiqueta`: `11px`, weight `700`, line-height `1.45`, tracking `0.6px` (uppercase en badges/títulos de sección)

### 3. Componentes UI base (`src/shared/ui/`)
- **`Boton`:** 5 variantes exactas del Figma (`primario` fondo `#007a37` texto blanco, `secundario` fondo blanco borde `#e2e6df` texto `#0e2419`, `acento` fondo `#fbc332` texto `#0e2419`, `fantasma` transparente texto `#007a37`, `peligro` fondo `#c93b3b` texto blanco), estados `cargando` y `disabled`, tamaños `sm`/`md`.
- **`Insignia`:** 5 tonos con punto circular de 6px a la izquierda (`neutro`, `info`, `exito`, `alerta`, `peligro`) usando las parejas `-50` / color fuerte del Figma.
- **`Campo`:** wrapper accesible con `<label>`, `<input>` / `<select>` / `<textarea>`, texto de ayuda y mensaje de error en `--color-estado-peligro` (`aria-invalid`, `aria-describedby`).
- **`TarjetaKpi`:** tarjeta blanca (`rounded-xl border border-neutro-borde`), barra superior acento de 3px (`verde`, `amarillo`, `celeste`, `peligro`), etiqueta, valor numérico grande (`28px` bold) y detalle inferior.
- **`Tabla`:** tabla genérica tipada `<T>` con columnas configurables, alineación, estado vacío (`EstadoVacio`) y prop opcional `estadoDeFila(item) => "normal" | "corte" | "alerta"` para dibujar la línea de corte o marcar discrepancias sin duplicar tablas en Área 2.
- **`Modal`:** diálogo accesible (`role="dialog"`, `aria-modal="true"`, cierre con `Escape` y botón X) para confirmaciones, declaraciones y decisiones.
- **`Avatar`:** círculo `#fbc332` con iniciales en `#0e2419` (como `MR` en el Figma).
- **`LogoMarca`:** isotipo de 3 barras diagonales con los 3 colores institucionales (`#fbc332`, `#38b2e3`, `#007a37`) + texto `ASCENSO` / `Becas y ayudas`.
- **`ShellDelPortal`:** layout fijo sidebar `248px` (`#0e2419`) + topbar blanca (`64px`) con buscador opcional, badge de período académico (`#e5f2ea` / `#007a37`), campana de notificaciones y avatar; en pantallas `< 768px` el sidebar se abre/cierra mediante cajón móvil.
- **Pantalla `/login` (`app/(publico)/login/page.tsx`):** layout dividido fiel al frame `Acceso · Inicio de sesión` de Figma — columna izquierda `#0e2419` (42% en desktop) con `LogoMarca`, marca de agua sutil de 3 barras, titular *"Tu camino hacia la educación empieza aquí."* y las 3 píldoras `Postula` (amarillo), `Evalúa` (celeste), `Asciende` (verde); columna derecha `#f5f6f1` con tarjeta blanca centrada, botón de acceso Keycloak PKCE (o selector rápido en `NEXT_PUBLIC_AUTH_MODO=simulado`) y aviso informativo celeste (`--color-marca-celeste-50`) recordando 2FA para el personal interno.

### 4. Cliente HTTP (`src/shared/api/`)
- Lee `process.env.NEXT_PUBLIC_API_URL` (sin fallback con secretos).
- Funciones `obtener`, `enviarPost`, `enviarPut`, `enviarDelete` parametrizadas con DTO de respuesta.
- Agrega automáticamente `Authorization: Bearer <token>` (obtenido del proveedor de sesión) y `X-Correlation-Id` (UUID por operación).
- Traduce respuestas no-2xx:
  - Si `Content-Type` incluye `application/problem+json` o `application/json` con estructura `ProblemDetails` (`title`, `detail`, `status`, `errors`), construye `ErrorDeApi(status, codigo, mensaje, erroresPorCampo)`.
  - Si el backend responde `401`, dispara el manejador `onNoAutorizado` de `AuthContext`.
  - Si falla la red (`TypeError`), devuelve `ErrorDeApi(0, "Red.NoDisponible", "No se pudo conectar con el servidor.")`.

### 5. Sesión Keycloak, Roles y Navegación (`src/shared/auth/`)
- **Roles tipados (`RolAscenso`):** `"Postulante"`, `"Becario"`, `"Coordinador"`, `"MiembroDelComite"`, `"Direccion"`, `"AdministradorFinanciero"`, `"Auditor"`, alineados con los claims de Keycloak (`realm_access.roles` + `programas` + `amr`).
- **Jefatura del comité:** `esJefaturaDelComite` no es un rol de Keycloak sino una capacidad del usuario cuando es `MiembroDelComite` designado como jefatura en algún comité; la navegación y `GuardiaDeRuta` la soportan como condición combinada (`rolesPermitidos` / `requiereJefatura`).
- **Dos modos de autenticación controlados por entorno:**
  - `real` (por defecto fuera de desarrollo o cuando se configuran `NEXT_PUBLIC_KEYCLOAK_URL`, `NEXT_PUBLIC_KEYCLOAK_REALM`, `NEXT_PUBLIC_KEYCLOAK_CLIENT_ID`): flujo OAuth2 Authorization Code + PKCE usando el cliente público de Keycloak (Área 7) con `crypto.subtle` / Web Crypto API.
  - `simulado` (**bloqueado en producción**, activo solo si `NODE_ENV !== "production"` y `NEXT_PUBLIC_AUTH_MODO === "simulado"`): permite cambiar de usuario/rol de prueba en desarrollo y ejecutar pruebas automatizadas sin levantar Keycloak.
- **Variables añadidas en `.env.example`:**
  - `NEXT_PUBLIC_KEYCLOAK_URL=`
  - `NEXT_PUBLIC_KEYCLOAK_REALM=`
  - `NEXT_PUBLIC_KEYCLOAK_CLIENT_ID=`
  - `NEXT_PUBLIC_AUTH_MODO=` (`simulado` en desarrollo local sin Keycloak, vacío o `real` con Keycloak)

## Risks / Trade-offs

- **Keycloak PKCE sin cliente público exportado aún por Área 7:** Mitigación → abstraer el proveedor tras `AuthContext` y ofrecer `NEXT_PUBLIC_AUTH_MODO=simulado` en desarrollo/pruebas; cuando Área 7 exporte el realm, solo se completan las 3 variables `NEXT_PUBLIC_KEYCLOAK_*` en `.env`.
- **Conflictos en `navegacionPorRol.ts` cuando 7 áreas agreguen enlaces:** Mitigación → organizar el catálogo de navegación en secciones declarativas separadas por área con un tipo común, haciendo trivial resolver merges.
- **Uso de Tailwind y CSS variables entre miembros del equipo:** Mitigación → mapear las variables `--color-*` del Figma directamente en `globals.css` / tema Tailwind para que todas las áreas usen nombres semánticos (`bg-neutro-fondo`, `bg-marca-verde`, `text-neutro-tinta`) en lugar de hexadecimales sueltos.
