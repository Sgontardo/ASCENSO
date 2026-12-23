# Portal ASCENSO (Next.js) · despliegue web, design decisión 1.
# Contexto de construcción: src/Web (docker-compose.yml usa build: ./src/Web).
# Se ejecuta con `next start` sobre node_modules: no se cambia next.config.ts a output: "standalone".
#
# Las variables NEXT_PUBLIC_* y los destinos de las rewrites se incrustan en el build. Cambiar cualquiera de ellas
# exige reconstruir la imagen (docker compose build web). Ver docs/operacion/despliegue-web.md.

# ── Dependencias ────────────────────────────────────────────────────────────────
FROM node:22-alpine AS dependencias
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci

# ── Construcción ────────────────────────────────────────────────────────────────
FROM node:22-alpine AS construccion
WORKDIR /app

# Configuración de build: URLs públicas del navegador y nombres internos de Compose para las rewrites.
ARG NEXT_PUBLIC_API_URL=http://localhost:5002
ARG NEXT_PUBLIC_KEYCLOAK_URL=http://localhost:8080
ARG NEXT_PUBLIC_KEYCLOAK_REALM=ascenso
ARG NEXT_PUBLIC_KEYCLOAK_CLIENT_ID=ascenso-web
ARG NEXT_PUBLIC_AUTH_MODO=
ARG NEXT_PUBLIC_EVALUACION_PROGRAMA_DEFECTO=
ARG NEXT_PUBLIC_EVALUACION_CICLO_DEFECTO=
ARG POSTULACIONES_API_URL=http://postulacion:8080
ARG PROGRAMAS_API_URL=http://programas:8080
ARG DESEMBOLSOS_API_URL=http://desembolsos:8080
ARG GESTION_BECAS_API_URL=http://gestion-de-becas:8080
ARG NEXT_PUBLIC_OTORGAMIENTO_EN_GESTION=false
ARG NEXT_PUBLIC_COMUNICACIONES_API_URL=http://localhost:5006
ARG NEXT_PUBLIC_REPORTERIA_API_URL=http://localhost:5008

ENV NEXT_PUBLIC_API_URL=$NEXT_PUBLIC_API_URL \
    NEXT_PUBLIC_KEYCLOAK_URL=$NEXT_PUBLIC_KEYCLOAK_URL \
    NEXT_PUBLIC_KEYCLOAK_REALM=$NEXT_PUBLIC_KEYCLOAK_REALM \
    NEXT_PUBLIC_KEYCLOAK_CLIENT_ID=$NEXT_PUBLIC_KEYCLOAK_CLIENT_ID \
    NEXT_PUBLIC_AUTH_MODO=$NEXT_PUBLIC_AUTH_MODO \
    NEXT_PUBLIC_EVALUACION_PROGRAMA_DEFECTO=$NEXT_PUBLIC_EVALUACION_PROGRAMA_DEFECTO \
    NEXT_PUBLIC_EVALUACION_CICLO_DEFECTO=$NEXT_PUBLIC_EVALUACION_CICLO_DEFECTO \
    POSTULACIONES_API_URL=$POSTULACIONES_API_URL \
    PROGRAMAS_API_URL=$PROGRAMAS_API_URL \
    DESEMBOLSOS_API_URL=$DESEMBOLSOS_API_URL \
    GESTION_BECAS_API_URL=$GESTION_BECAS_API_URL \
    NEXT_PUBLIC_OTORGAMIENTO_EN_GESTION=$NEXT_PUBLIC_OTORGAMIENTO_EN_GESTION \
    NEXT_PUBLIC_COMUNICACIONES_API_URL=$NEXT_PUBLIC_COMUNICACIONES_API_URL \
    NEXT_PUBLIC_REPORTERIA_API_URL=$NEXT_PUBLIC_REPORTERIA_API_URL \
    NEXT_TELEMETRY_DISABLED=1

COPY --from=dependencias /app/node_modules ./node_modules
COPY . .
RUN npm run build

# ── Ejecución ───────────────────────────────────────────────────────────────────
FROM node:22-alpine AS ejecucion
WORKDIR /app
ENV NODE_ENV=production \
    NEXT_TELEMETRY_DISABLED=1 \
    PORT=3000 \
    HOSTNAME=0.0.0.0

COPY --from=construccion /app/package.json ./package.json
COPY --from=construccion /app/node_modules ./node_modules
COPY --from=construccion /app/.next ./.next
COPY --from=construccion /app/public ./public
COPY --from=construccion /app/next.config.ts ./next.config.ts

EXPOSE 3000
CMD ["npm", "start"]
