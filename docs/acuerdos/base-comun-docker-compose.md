# Base común: Docker Compose, PostgreSQL y Keycloak

Fase 1 del plan de implementación de microservicios. Un solo `docker-compose.yml` en la raíz levanta la infraestructura que comparten los 7 servicios, en una sola máquina y sin Kubernetes.

## Qué levanta

| Contenedor | Puerto | Para qué |
|---|---|---|
| `postgres` (PostgreSQL 16) | 5432 | Un servidor con **una base por microservicio**. Ningún servicio lee la base de otro. |
| `keycloak` (Keycloak 26) | 8080 | Login, roles, 2FA y el JWT que valida cada endpoint. Importa el realm de `deploy/keycloak/`. |
| Los servicios y el gateway | 5000 a 5008 | Cada área descomenta el suyo cuando tenga Dockerfile. |

Bases que crea `deploy/postgres/init.sql` la primera vez:

| Área | Servicio | Base | Puerto | Prefijo |
|---|---|---|---|---|
| 1 | Postulación | `ascenso_postulacion` | 5001 | `/api/postulacion` |
| 2 | Evaluación | `ascenso_evaluacion` | 5002 | `/api/evaluacion` |
| 3 | Programas | `ascenso_programas` | 5003 | `/api/programas` |
| 4 | Desembolsos | `ascenso_desembolsos` | 5004 | `/api/desembolsos` |
| 5 | Seguimiento de becas | `ascenso_seguimiento` | 5005 | `/api/seguimiento` |
| 6 | Comunicaciones | `ascenso_comunicaciones` | 5006 | `/api/comunicaciones` |
| 6 | Reportería y Cumplimiento (reportería e indicadores + auditoría) | `ascenso_reporteria` | 5008 | `/api/reporteria` |
| 7 | Administración (identidad y acceso + calendario académico) | `ascenso_identidad` | 5007 | `/api/identidad`, `/api/calendario` |
| — | Keycloak (interno) | `keycloak` | — | — |

## Cómo se usa

Requisito: Docker Desktop.

```powershell
Copy-Item .env.example .env      # y completar los valores locales (nunca se sube a git)
docker compose up -d             # levanta PostgreSQL y Keycloak
docker compose ps                # estado de cada contenedor
docker compose logs -f keycloak  # logs de un contenedor
docker compose down              # apaga todo; los datos quedan en el volumen
docker compose down -v           # apaga y BORRA los datos (vuelve a correr init.sql al siguiente up)
```

En `.env`, como mínimo: `POSTGRES_USER`, `POSTGRES_PASSWORD`, `KEYCLOAK_ADMIN_USER` y `KEYCLOAK_ADMIN_PASSWORD`. Sin ellos el compose no arranca y dice cuál falta.

La consola de Keycloak queda en http://localhost:8080 con el usuario administrador del `.env`.

**Si ya tienes PostgreSQL instalado en Windows**, ese servidor ocupa el puerto 5432 y tus servicios se conectarían a él en lugar de al contenedor: la autenticación falla con `28P01`. Pon `POSTGRES_PORT=5433` en tu `.env`: el contenedor queda en el 5433 de tu máquina y los servicios que corres con `dotnet run` usan ese mismo valor. Dentro del compose no cambia nada: los contenedores siguen usando `postgres:5432`. Lo mismo con `KEYCLOAK_PORT` si el 8080 está ocupado.

## Servicios activos en el compose

| Servicio | Estado | Puerto en tu máquina |
|---|---|---|
| `postulacion` (Área 1) | Activo: Dockerfile, migraciones, Hangfire, `/salud` | `POSTULACIONES_PORT` (5001 por defecto) |
| `evaluacion` (Área 2) | Activo: Dockerfile, migraciones, Hangfire, `/salud` | `EVALUACION_PORT` (5002 por defecto) |
| `programas` (Área 3) | Activo: Dockerfile, migraciones, Hangfire, `/salud` | `PROGRAMAS_PORT` (5003 por defecto) |
| `comunicaciones` (Área 6) | Activo: esqueleto con receptor de eventos, outbox, Hangfire, `/salud` | `COMUNICACIONES_PORT` (5006) |
| `reporteria` (Área 6) | Activo: esqueleto con receptor de eventos, outbox, Hangfire, `/salud` | `REPORTERIA_PORT` (5008) |
| `administracion` (Área 7) | Activo: calendario académico (HU-78), outbox, Hangfire, `/salud` | `ADMINISTRACION_PORT` (5007) |

El Área 6 se despliega en dos servicios (Comunicaciones, y Reportería y Cumplimiento) y el Área 7 en uno (Administración). Si tu volumen de PostgreSQL es anterior a la base `ascenso_reporteria`, no hace falta borrarlo: el servicio la crea al aplicar sus migraciones en desarrollo.

`docker compose up -d --build postgres keycloak postulacion evaluacion programas` levanta los servicios del flujo de ranking y ofertas. Si otro proyecto ocupa un puerto, configura los puertos del host en `.env`. Dentro de Compose se siguen usando los nombres de servicio y sus puertos internos.

### Cuentas de servicio para el flujo de ranking y ofertas

En el realm `ascenso`, crea un cliente confidencial por conexión, activa su cuenta de servicio, asigna el rol indicado y agrega un mapper de audiencia al access token. Guarda el identificador y el secreto en las variables locales con el prefijo de la tabla.

| Conexión | Prefijo para `_CLIENT_ID` y `_CLIENT_SECRET` | Rol de la cuenta | Audiencia | Destino |
|---|---|---|---|---|
| Evaluación → Programas | `EVALUACION_PROGRAMAS` | `Integracion` | `programas-api` | `EVALUACION_PROGRAMAS_EVENTOS_URL=http://programas:8080/internos/eventos` |
| Programas → Postulaciones | `PROGRAMAS_POSTULACIONES` | `ServicioInterno` | `ascenso-postulaciones` | `AREA1_CICLOS_URL=http://postulacion:8080` |
| Programas → Evaluación | `PROGRAMAS_EVALUACION` | `Integracion` | `evaluacion-api` | `PROGRAMAS_EVALUACION_EVENTOS_URL=http://evaluacion:8080/internos/eventos` |

Configura `POSTULACIONES_PROGRAMAS_CLIENT_ID` con el identificador del cliente Programas → Postulaciones. Usa valores estables para `PROGRAMAS_CLAVE_CIFRADO` y `POSTULACIONES_CLAVE_CIFRADO` al conservar el volumen de desarrollo. En la cuenta del coordinador de Evaluación, el token debe incluir 2FA y el identificador del programa en el claim `programas`.

Cada servicio sobreescribe en el compose lo que es solo suyo: su base (`POSTGRES_DB`), su audiencia de Keycloak (`KEYCLOAK_AUDIENCIA`) y el puerto interno de PostgreSQL. Lo común (usuario y contraseña de PostgreSQL, realm, destinos de eventos) sale de `.env`.

## Correr un servicio mientras no tenga Dockerfile

Con `dotnet run`, contra el PostgreSQL y el Keycloak del compose:

```
POSTGRES_HOST=localhost
POSTGRES_DB=ascenso_<tu servicio>
KEYCLOAK_URL=http://localhost:8080
KEYCLOAK_REALM=ascenso
```

## Nombres de variables (acuerdo del equipo)

Todas las áreas usan los **nombres del Área 2**, que es la plantilla del plan. Así un solo `.env` sirve para todos los servicios.

| Para | Variable |
|---|---|
| PostgreSQL | `POSTGRES_HOST`, `POSTGRES_PORT`, `POSTGRES_DB`, `POSTGRES_USER`, `POSTGRES_PASSWORD` (la cadena de conexión se arma desde ellas, como `CadenaDeConexion` del Área 2) |
| Keycloak | `KEYCLOAK_URL`, `KEYCLOAK_REALM`, `KEYCLOAK_CLIENT_ID`, `KEYCLOAK_CLIENT_SECRET`, `KEYCLOAK_AUDIENCIA` |
| Otra área | `AREA<n>_<RECURSO>_URL`, con el prefijo del servicio incluido (ej.: `AREA3_PROGRAMAS_URL=http://programas:8080/api/programas`) |

Equivalencias para quien ya usa otros nombres:

| Nombre a reemplazar | Nombre acordado |
|---|---|
| `KEYCLOAK_AUTHORITY` | `KEYCLOAK_URL` + `KEYCLOAK_REALM` (la autoridad es `{KEYCLOAK_URL}/realms/{KEYCLOAK_REALM}`) |
| `KEYCLOAK_AUDIENCE` | `KEYCLOAK_AUDIENCIA` |
| `ConnectionStrings:<Servicio>` | `POSTGRES_*` (la cadena explícita queda solo para pruebas) |

## Sumar un servicio al compose

1. Crear el servicio con la receta del plan (sección 4), usando `src/Evaluacion` como plantilla.
2. Agregar su `Dockerfile` en la carpeta del servicio, con la API escuchando en el puerto 8080 del contenedor.
3. Descomentar su bloque en `docker-compose.yml` y ajustar la ruta de `build` si su carpeta es distinta.
4. Agregar al `.env.example` sus variables nuevas, sin valores.

## Reglas

- Ningún secreto en el código, en el compose ni en git: todo va en `.env`, y en `.env.example` solo los nombres.
- Cada servicio usa solo su base. Pide datos a otro servicio por HTTP y avisa con eventos por HTTP (outbox + Hangfire), con el sobre del Área 2.
- Las migraciones se aplican al arrancar solo en desarrollo. Nunca `EnsureCreated`.
- El realm de Keycloak lo exporta el Área 7 a `deploy/keycloak/`, sin secretos reales.
