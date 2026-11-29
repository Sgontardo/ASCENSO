# Spec — Web Frontend (`web-frontend`)

## Purpose

Base compartida del frontend web de ASCENSO en React y Next.js: define los tokens visuales y componentes reutilizables del Design System oficial de Figma, la arquitectura modular por áreas de negocio, el shell de navegación del portal, el cliente HTTP con manejo uniforme de errores y el control de acceso en interfaz por sesión y roles de Keycloak.

## ADDED Requirements

### Requirement: Arquitectura modular por áreas en Next.js
La aplicación web en `src/Web/` MUST utilizar Next.js (App Router + TypeScript) organizando rutas delgadas bajo `src/app/(portal)/<area>/`, módulos aislados por dominio en `src/features/<area>/` para las 7 áreas y piezas transversales en `src/shared/`, sin secretos ni URLs privadas hardcodeadas.

#### Scenario: Estructura modular para las 7 áreas sin acoplamiento cruzado
- **GIVEN** el directorio `src/Web/src/`
- **WHEN** se inspecciona la organización de carpetas
- **THEN** existen `shared/ui/`, `shared/api/`, `shared/auth/` y carpetas `features/` independientes para las 7 áreas (`postulacion`, `evaluacion`, `programas`, `desembolsos`, `seguimiento`, `comunicaciones`, `identidad`)
- **AND** ninguna ruta de `src/app/` contiene lógica HTTP directa, delegando en `shared/` o `features/`

### Requirement: Tokens visuales y componentes base del Design System
El módulo `src/shared/ui/` MUST implementar la paleta oficial (`#007a37`, `#fbc332`, `#38b2e3`, `#16749c`, `#c93b3b`, `#0e2419`, `#f5f6f1`, `#ffffff`, `#e2e6df`), tipografía `Plus Jakarta Sans` y los componentes reutilizables `LogoMarca`, `Boton`, `Insignia`, `Campo`, `TarjetaKpi`, `Avatar`, `Tabla` y `Modal`.

#### Scenario: Variantes de Botón e Insignia fieles al Figma
- **GIVEN** los componentes `Boton` e `Insignia` en `src/shared/ui/`
- **WHEN** se renderizan en sus 5 variantes (`Primario`, `Secundario`, `Acento`, `Fantasma`, `Peligro`) y 5 tonos (`Neutro`, `Info`, `Éxito`, `Alerta`, `Peligro`)
- **THEN** aplican las clases y tokens CSS oficiales correspondientes y conservan accesibilidad HTML (`button`, contraste y foco visible)

#### Scenario: Campo y Tabla soportan estados de validación y línea de corte
- **GIVEN** un formulario con `Campo` con error y una `Tabla` con fila destacada o separador de línea de corte
- **WHEN** se renderizan en pantalla
- **THEN** `Campo` enlaza etiqueta, ayuda y mensaje de error accesible (`aria-invalid` / `aria-describedby`)
- **AND** `Tabla` muestra encabezados, estado vacío cuando no hay filas y resaltado visual configurable por fila

### Requirement: Shell del portal con navegación por rol
El layout autenticado (`ShellDelPortal`) MUST mostrar el sidebar oscuro (`#0e2419`) con `LogoMarca`, insignia del rol activo, opciones filtradas según los roles del usuario y el footer de perfil/salida, junto a una topbar con período académico, notificaciones y avatar.

#### Scenario: Filtrado de menú según rol del usuario y Jefatura del comité
- **GIVEN** un usuario autenticado con rol `MiembroDelComite` sin Jefatura vs. con Jefatura activa del comité
- **WHEN** se renderiza `ShellDelPortal`
- **THEN** el miembro estándar ve únicamente su acceso a *Mis evaluaciones*
- **AND** al tener Jefatura activa se habilita la opción de *Ranking y casos límite* con su distintivo

#### Scenario: Colapso o apertura responsiva del menú en pantallas pequeñas
- **GIVEN** un viewport móvil (< 768px) dentro del portal autenticado
- **WHEN** el usuario presiona el botón de menú en la topbar
- **THEN** puede abrir y cerrar la barra de navegación lateral sin bloquear el contenido principal

### Requirement: Cliente HTTP tipado y manejo estándar de errores
`src/shared/api/` MUST leer la base URL desde `NEXT_PUBLIC_API_URL`, enviar `Authorization: Bearer <token>` cuando exista sesión, incluir `X-Correlation-Id` y convertir errores `ProblemDetails` (`400`, `401`, `403`, `404`, `409`, `422`, `503`) en un `ErrorDeApi` tipado sin exponer trazas técnicas.

#### Scenario: Envío con token Bearer y mapeo de ProblemDetails 422 / 400
- **GIVEN** una sesión autenticada con token JWT válido
- **WHEN** `clienteHttp` recibe una respuesta `422` o `400` en formato `ProblemDetails` con detalle de validación
- **THEN** incluye la cabecera `Authorization: Bearer <token>` y `X-Correlation-Id` en la petición
- **AND** devuelve un error tipado con código HTTP, mensaje de negocio y errores por campo

#### Scenario: Respuesta 401 dispara cierre/refresco de sesión controlado
- **GIVEN** una petición desde `clienteHttp` que recibe `401 Unauthorized`
- **WHEN** se procesa la respuesta
- **THEN** invoca el callback de sesión expirada registrado por `shared/auth/` y rechaza con `ErrorDeApi`

### Requirement: Sesión Keycloak y guardia de rutas
`src/shared/auth/` MUST proteger las rutas bajo `(portal)` redirigiendo a `/login` si no hay sesión, restringir rutas según roles permitidos mostrando acceso denegado sin revelar datos, y habilitar el selector de sesión simulada únicamente cuando `NEXT_PUBLIC_AUTH_MODO=simulado` en desarrollo o pruebas.

#### Scenario: Usuario no autenticado o sin rol requerido en ruta protegida
- **GIVEN** un usuario sin sesión o con rol `Postulante` intentando abrir una ruta restringida a `Coordinador`
- **WHEN** la ruta es evaluada por `GuardiaDeRuta`
- **THEN** sin sesión redirige a `/login`
- **AND** autenticado sin permiso muestra la vista de acceso denegado (`403`) sin consultar los datos del recurso

#### Scenario: Modo simulado restringido a desarrollo y pruebas
- **GIVEN** `NODE_ENV === "production"` con intento de activar sesión simulada
- **WHEN** se inicializa el proveedor de sesión
- **THEN** el modo simulado permanece deshabilitado y exige configuración Keycloak real (`NEXT_PUBLIC_KEYCLOAK_*`)
