# Spec Delta

## ADDED Requirements

### Requirement: Despliegue del portal en contenedor Next.js

El portal `src/Web` MUST construirse y ejecutarse como un contenedor Next.js con `next start` en el
puerto `3000`, y `docker-compose.yml` MUST exponer un servicio `web` que lo publique en el host.

#### Scenario: Construcción y arranque del portal

- **WHEN** se ejecuta `docker compose up -d --build web`
- **THEN** la imagen se construye con `npm ci` y `npm run build`
- **AND** el contenedor sirve el portal en `http://localhost:3000`

#### Scenario: Portal sin cambios de Next.js

- **WHEN** se revisa la configuración del portal
- **THEN** el despliegue usa `next start` y no exige cambiar `next.config.ts` a `output: "standalone"`

### Requirement: Configuración de build del portal

El portal MUST recibir en tiempo de build las variables públicas (`NEXT_PUBLIC_*`) y los destinos de
las rewrites de Postulaciones y Programas, de modo que el navegador use las URLs públicas y el
servidor del portal use los nombres internos de Compose.

#### Scenario: Navegador y Keycloak con URLs públicas

- **WHEN** el portal se construye con `NEXT_PUBLIC_API_URL=http://localhost:5002` y
  `NEXT_PUBLIC_KEYCLOAK_URL=http://localhost:8080`
- **THEN** el navegador llama a Evaluación y a Keycloak por esas URLs
- **AND** el login redirige al realm `ascenso`

#### Scenario: Rewrites hacia los servicios internos

- **WHEN** el portal se construye con `POSTULACIONES_API_URL=http://postulacion:8080` y
  `PROGRAMAS_API_URL=http://programas:8080`
- **THEN** las rutas `/api/postulaciones/*` y `/api/programas/*` se resuelven contra los servicios
  internos de Compose

### Requirement: Coherencia de puerto, redirect y CORS

El portal MUST ejecutarse en el origen configurado en el cliente público de Keycloak y en los orígenes
permitidos por Evaluación, de forma que el flujo Authorization Code + PKCE y las llamadas al API no se
bloqueen por redirect o CORS.

#### Scenario: Login y llamadas desde el portal

- **GIVEN** el portal publicado en `http://localhost:3000` y el cliente `ascenso-web` con redirect
  `http://localhost:3000/*`
- **WHEN** el usuario inicia sesión y el portal llama a Evaluación
- **THEN** Keycloak regresa al portal y Evaluación acepta el origen `http://localhost:3000`

#### Scenario: Cambio de puerto del portal

- **WHEN** se cambia `WEB_PORT` a un valor distinto de `3000`
- **THEN** el redirect del cliente `ascenso-web` y los orígenes permitidos de Evaluación se ajustan al
  nuevo origen antes de la demo
