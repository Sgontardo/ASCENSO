# Spec Delta

## ADDED Requirements

### Requirement: Consumo unificado del API Gateway desde el portal en Docker Compose

En `docker-compose.yml`, el servicio `web` MUST apuntar al Gateway tanto las variables `NEXT_PUBLIC_*` del navegador (`NEXT_PUBLIC_API_URL`, `NEXT_PUBLIC_COMUNICACIONES_API_URL`, `NEXT_PUBLIC_REPORTERIA_API_URL`, `NEXT_PUBLIC_ADMINISTRACION_API_URL` a `http://localhost:${GATEWAY_PORT:-5000}`) como las URLs de rewrites SSR (`POSTULACIONES_API_URL` a `http://gateway:8080/api/postulaciones` y `PROGRAMAS_API_URL`, `DESEMBOLSOS_API_URL`, `GESTION_BECAS_API_URL` a `http://gateway:8080`).

#### Scenario: Build y entorno del servicio web en Compose apuntan al Gateway

- **WHEN** se inspecciona `services.web` en `docker-compose.yml` y se ejecuta `docker compose config --quiet`
- **THEN** las 4 variables `NEXT_PUBLIC_*` usan `http://localhost:${GATEWAY_PORT:-5000}`, `POSTULACIONES_API_URL` usa `http://gateway:8080/api/postulaciones`, y `PROGRAMAS_API_URL`, `DESEMBOLSOS_API_URL` y `GESTION_BECAS_API_URL` usan `http://gateway:8080`

#### Scenario: Fallbacks locales se preservan fuera de Compose

- **WHEN** el portal se ejecuta localmente sin definir las variables de entorno del Gateway
- **THEN** `next.config.ts` y los módulos de configuración conservan sus URLs locales por defecto hacia cada microservicio

### Requirement: Búsqueda de postulantes en HU-79 sobre ruta pública

`conflictosApi.ts` y `next.config.ts` MUST usar `/api/postulaciones/postulantes/buscar` en lugar de `/api/postulaciones/internos/postulantes/buscar` para evitar que el navegador invoque una ruta interna bloqueada por el Gateway.

#### Scenario: Cliente de conflictos solicita la ruta pública de búsqueda

- **WHEN** `crearApiDeConflictos` ejecuta `buscarPostulantes(" V-123 ")`
- **THEN** solicita `/api/postulaciones/postulantes/buscar?termino=V-123` sin llamar a `/internos/`

#### Scenario: Rewrite de Next.js enruta la búsqueda pública al destino de Postulaciones

- **WHEN** Next.js resuelve el rewrite para `/api/postulaciones/postulantes/buscar`
- **THEN** reenvía la ruta a `${POSTULACIONES_API_URL}/postulantes/buscar`

## MODIFIED Requirements

### Requirement: Dependencias completas del contenedor web en Docker Compose

El servicio `web` en `docker-compose.yml` MUST recibir `NEXT_PUBLIC_ADMINISTRACION_API_URL` en `build.args` apuntando al Gateway (`http://localhost:${GATEWAY_PORT:-5000}`) y declarar `gateway`, `comunicaciones`, `reporteria` y `administracion` en `depends_on`, manteniendo la validez de `docker compose config --quiet`.

#### Scenario: Configuración válida del servicio web en Compose

- **WHEN** se ejecuta `docker compose config --quiet` y se revisa el bloque `services.web`
- **THEN** `build.args` define `NEXT_PUBLIC_ADMINISTRACION_API_URL` con respaldo `http://localhost:${GATEWAY_PORT:-5000}` y `depends_on` incluye `gateway`, `comunicaciones`, `reporteria` y `administracion`
