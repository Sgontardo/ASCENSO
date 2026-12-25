# Arquitectura general de ASCENSO

> Documento de arquitectura del sistema completo. Se verificó contra `docker-compose.yml`,
> `src/Gateway/Ascenso.Gateway.Api/appsettings.json`,
> `src/Gateway/Ascenso.Gateway.Api/Middleware/BloqueoSuperficieInternaMiddleware.cs`,
> la [matriz de roles y endpoints](../seguridad/matriz-roles.md),
> los [contratos interáreas de las Áreas 6 y 7](../acuerdos/contratos-interareas-areas6-7.md)
> y el [índice DDD](../ddd/README.md).
> No contiene secretos ni credenciales; las variables sensibles se leen de `.env` y nunca se versionan.

## 1. Visión general y tabla de componentes y puertos

ASCENSO es una plataforma de microservicios con un portal React + Next.js, un **API Gateway YARP** en `:5000`, **8 microservicios .NET 8** (`:5001` a `:5008`), **PostgreSQL 16** con una base por microservicio, **Keycloak 26** para identidad, 2FA y JWT, **Mailpit** para correo de desarrollo, **Hangfire** para trabajos programados, **SignalR** para notificaciones y panel en tiempo real, **Firebase** para archivos y el **Mock de Postman** de Universidad Aliada como API externa.

### 1.1 Servicios activos en `docker-compose.yml`

| Servicio / componente | Imagen o stack | Puerto host → contenedor | Base de datos / esquema | Responsabilidad y rutas principales |
|---|---|---|---|---|
| `web` | React 19 + Next.js 16.4.6 (`./src/Web`) | `:3000` → `3000` | — | Portal web. Usa OIDC PKCE contra Keycloak, rewrites de Next.js hacia microservicios y consume las APIs y hubs SignalR a través del Gateway. |
| `gateway` | `Ascenso.Gateway.Api` · .NET 8 · YARP 2.2.0 | `:5000` → `8080` | — | Borde público: enruta `/api/*` y `/hubs/*` a los 8 microservicios, propaga `X-Correlation-Id`, aplica CORS y bloquea con `404` la superficie interna antes de YARP. |
| `postulacion` | `Ascenso.Postulaciones.Api` · .NET 8 | `:5001` → `8080` | `ascenso_postulacion` · esquema `postulaciones` | **Área 1 · Postulaciones**. Perfil, convocatorias, ciclos, documentos, verificación y resultados. Ruta del Gateway: `/api/postulaciones/{**catch-all}` con `PathRemovePrefix` `/api/postulaciones`. |
| `evaluacion` | `Ascenso.Evaluacion.Api` · .NET 8 | `:5002` → `8080` | `ascenso_evaluacion` · esquema `evaluacion` | **Área 2 · Evaluación y Comité**. Comité, rúbrica, asignaciones, evaluaciones, revisión, ranking y lista de espera. Ruta: `/api/evaluacion/{**catch-all}`. |
| `programas` | `Ascenso.Programas.Api` · .NET 8 | `:5003` → `8080` | `ascenso_programas` · esquema `programas` | **Área 3 · Programas, Fondos y Otorgamiento**. Programas, donantes, aportes, universidades, convenios, presupuesto, ofertas y compromisos. Rutas: `/api/programas` y `/api/programas/{**catch-all}`. |
| `desembolsos` | `Ascenso.Desembolsos.Api` · .NET 8 | `:5004` → `8080` | `ascenso_desembolsos` · esquema `desembolsos` | **Área 4 · Desembolsos y Pagos**. Datos de pago, calendario de desembolsos, confirmaciones OTP, fallos, devoluciones y reportes financieros. Ruta: `/api/desembolsos/{**catch-all}`. |
| `gestion-de-becas` | `Ascenso.GestionDeBecas.Api` · .NET 8 | `:5005` → `8080` | `ascenso_seguimiento` · esquema por defecto `public`; Hangfire en `hangfire_gestion_becas` | **Área 5 · Gestión de Becas**. Ofertas, compromisos, ciclo de vida legal de la beca, renovaciones, pausas, seguimiento académico y consecuencias. Ruta: `/api/seguimiento/{**catch-all}`. Recibe el Push del Mock de universidad en `:5005`. |
| `comunicaciones` | `Ascenso.Comunicaciones.Api` · .NET 8 | `:5006` → `8080` | `ascenso_comunicaciones` · esquema `comunicaciones` | **Área 6 · Comunicaciones**. Notificaciones, recordatorios, consultas y canales de correo/SMS. Rutas: `/api/comunicaciones/{**catch-all}`, hubs `/hubs/notificaciones` y `/hubs/consultas`. |
| `administracion` | `Ascenso.Administracion.Api` · .NET 8 | `:5007` → `8080` | `ascenso_identidad` · esquema `administracion` | **Área 7 · Administración**. Identidad, usuarios internos, tipos de usuario, autorización dinámica, OTP compartido, conflictos de interés y calendario académico. Rutas: `/api/identidad/{**catch-all}`, `/api/calendario/{**catch-all}`, `/api/conflictos-de-interes/{**catch-all}`. |
| `reporteria` | `Ascenso.Reporteria.Api` · .NET 8 | `:5008` → `8080` | `ascenso_reporteria` · esquema `reporteria` | **Área 6 · Reportería y Auditoría** (incluye panel de indicadores del Área 7). Proyecciones, reportes de impacto, exportaciones y bitácora consolidada sellada. Rutas: `/api/reporteria/{**catch-all}`, hub `/hubs/indicadores`. |
| `postgres` | `postgres:16-alpine` | `:5432` → `5432` | Bases `ascenso_postulacion`, `ascenso_evaluacion`, `ascenso_programas`, `ascenso_desembolsos`, `ascenso_seguimiento`, `ascenso_comunicaciones`, `ascenso_reporteria`, `ascenso_identidad` + base interna `keycloak` | Database-per-Service: cada microservicio usa solo su base; ningún servicio lee la base de otro. `deploy/postgres/init.sql` crea las 8 bases y la base `keycloak`. |
| `keycloak` | `quay.io/keycloak/keycloak:26.0` | `:8080` → `8080` | Base `keycloak` del mismo PostgreSQL | Proveedor OIDC: login con Authorization Code + PKCE, 2FA TOTP para roles del personal, emisión de JWT, JWKS, clientes M2M `client_credentials` y API de administración. Importa `deploy/keycloak/`. |
| `mailpit` | `axllent/mailpit:v1.21` | `:8025` → `8025` (UI); `:1025` SMTP en la red interna | — | Buzón de desarrollo que captura los correos de verificación, recuperación e invitaciones enviados por Keycloak (y correo SMTP de servicios configurados). En `docker-compose.yml` solo se publica la UI `:8025`. |

### 1.2 Servicios externos al `docker-compose.yml`

| Servicio externo | Integración verificada | Observaciones |
|---|---|---|
| **Firebase Storage** | Los servicios de Postulaciones, Programas, Desembolsos, Gestión de Becas, Comunicaciones y Reportería guardan documentos y PDF mediante adaptadores propios sobre `Google.Cloud.Storage.V1` y credenciales configuradas por variables `FIREBASE_*`. | Fuera del compose; acceso por HTTPS desde la red interna. El código verificado usa Firebase Storage; **Firebase Auth/FCM** se documentan como servicios externos de la plataforma Firebase, pero la autenticación de ASCENSO se resuelve con Keycloak y FCM no está configurado en el compose. |
| **Mock Postman de Universidad Aliada** | **Pull:** Gestión de Becas consulta el reporte académico por HTTP POST usando `GESTION_BECAS_UNIVERSIDADES__A__URL` y `__B__URL` con Bearer, a través de `FabricaDeProveedoresAcademicos`, `ProveedorUniversidadA` y `ProveedorUniversidadB`. **Push:** el Mock envía el certificado a `PUT /internos/becas/{becaId}/periodos/{periodoId}/reporte-certificado` directo al servicio `gestion-de-becas` en `:5005`, autenticado y validado por `azp` contra `GESTION_BECAS_REPORTES_CLIENTES__{universidadId}`. | API externa simulada; se modela como integración externa y no como actor persona. Los tokens y secretos viven en variables de entorno, nunca en el repositorio. |

## 2. Diagrama 1 — Arquitectura de despliegue, borde público y red interna

```mermaid
flowchart TB
    NAV["Navegador del usuario"]

    subgraph BORDE["Borde público"]
        WEB["Portal Next.js 16 (:3000)"]
        GW["API Gateway YARP (:5000)"]
        BLOQ["BloqueoSuperficieInternaMiddleware: /internos, /integracion, /api/postulaciones/internos, /api/postulaciones/integracion, /api/identidad/otp"]
        E404["Respuesta 404 sin llegar a YARP"]
    end

    subgraph INTERNAL["Red interna Docker ascenso"]
        POS["Postulaciones .NET 8 (:5001)"]
        EVA["Evaluación .NET 8 (:5002)"]
        PRO["Programas .NET 8 (:5003)"]
        DES["Desembolsos .NET 8 (:5004)"]
        GES["Gestión de Becas .NET 8 (:5005)"]
        COM["Comunicaciones .NET 8 (:5006)"]
        ADM["Administración .NET 8 (:5007)"]
        REP["Reportería .NET 8 (:5008)"]
        KC["Keycloak 26 (:8080)"]
        PG[("PostgreSQL 16 (:5432) · 8 bases Database-per-Service + base keycloak")]
        MAIL["Mailpit (:8025 UI / :1025 SMTP interno)"]
        M2M["Llamadas M2M directas con client_credentials"]
        FB["Firebase Storage y servicios de plataforma Firebase (externo)"]
        MOCK["Mock Postman de Universidad Aliada (externo)"]
    end

    NAV -->|"HTTP local"| WEB
    WEB -->|"OIDC Authorization Code + PKCE y 2FA TOTP"| KC
    WEB -->|"Rutas /api/* y hubs /hubs/*"| GW
    GW -->|"CorrelacionMiddleware propaga X-Correlation-Id"| BLOQ
    BLOQ -->|"Prefijo bloqueado"| E404

    GW -->|"/api/postulaciones/* con PathRemovePrefix"| POS
    GW -->|"/api/evaluacion/*"| EVA
    GW -->|"/api/programas y /api/programas/*"| PRO
    GW -->|"/api/desembolsos/*"| DES
    GW -->|"/api/seguimiento/*"| GES
    GW -->|"/api/comunicaciones/*, /hubs/notificaciones y /hubs/consultas"| COM
    GW -->|"/api/identidad/*, /api/calendario/* y /api/conflictos-de-interes/*"| ADM
    GW -->|"/api/reporteria/* y /hubs/indicadores"| REP

    POS & EVA & PRO & DES & GES & COM & ADM & REP -->|"Base de datos propia"| PG
    POS & EVA & PRO & DES & GES & COM & ADM & REP -->|"JWT de Keycloak y token M2M"| KC
    KC -->|"Emite tokens client_credentials"| M2M
    M2M -->|"HTTP directo /internos/* y /api/*"| POS
    M2M -->|"HTTP directo /internos/* y /api/*"| EVA
    M2M -->|"HTTP directo /internos/* y /api/*"| GES
    KC -->|"SMTP en desarrollo"| MAIL
    COM -->|"SMTP en desarrollo"| MAIL
    POS & PRO & DES & GES & COM & REP -->|"Documentos y PDF mediante puerto de almacenamiento"| FB
    GES -->|"Pull: POST reporte académico a universidades A y B"| MOCK
    MOCK -->|"Push: PUT /internos/becas/becaId/periodos/periodoId/reporte-certificado a :5005"| GES
```

**Verificación del borde y de las rutas**

- El Gateway bloquea en `:5000`, antes de YARP y sin reenviar, los prefijos `/internos`, `/integracion`, `/api/postulaciones/internos`, `/api/postulaciones/integracion` y `/api/identidad/otp`; la comparación ignora mayúsculas y acepta barra final (`BloqueoSuperficieInternaMiddleware.EsRutaBloqueada`). Responde `404`.
- Rutas del Gateway en `src/Gateway/Ascenso.Gateway.Api/appsettings.json`: `postulaciones-api` (`/api/postulaciones/{**catch-all}` con transform `PathRemovePrefix: /api/postulaciones`), `evaluacion-api` (`/api/evaluacion/{**catch-all}`), `programas-api` y `programas-raiz`, `desembolsos-api`, `gestion-de-becas-api` (`/api/seguimiento/{**catch-all}`), `comunicaciones-api`, `comunicaciones-hub-notificaciones` y `comunicaciones-hub-consultas` (con y sin `/{**catch-all}`), `reporteria-api`, `reporteria-hub-indicadores` (con y sin `/{**catch-all}`), `administracion-identidad`, `administracion-calendario` y `administracion-conflictos-de-interes`.
- En `appsettings.json`, los clusters apuntan por defecto a `http://localhost:5001` … `http://localhost:5008` para ejecución local; `docker-compose.yml` sobrescribe cada destino con el nombre interno (`http://postulacion:8080`, `http://evaluacion:8080`, `http://programas:8080`, `http://desembolsos:8080`, `http://gestion-de-becas:8080`, `http://comunicaciones:8080`, `http://reporteria:8080`, `http://administracion:8080`).
- `CorrelacionMiddleware` genera o propaga `X-Correlation-Id`, lo coloca en la respuesta y registra un log estructurado sin `Authorization`, cookies ni cuerpos.
- En la red interna, los microservicios se llaman directamente por su nombre de servicio (`http://<servicio>:8080`) con JWT M2M `client_credentials` y audiencias por servicio, sin pasar por el Gateway; el Gateway es el borde para el portal y los navegadores.
- Los puertos verificados en el compose son: Administración `:5007` y Reportería `:5008` (el orden de servicios en el compose no coincide con el número de puerto; Reportería es `:5008`). Mailpit publica `:8025` y usa `:1025` dentro de la red para SMTP.

## 3. Diagrama 2 — Arquitectura interna estándar por microservicio (Hexagonal / Clean + CQRS + Outbox)

```mermaid
flowchart LR
    CLIENT["Cliente HTTP: Portal o microservicio M2M"]

    subgraph API["Api · adaptadores de entrada"]
        CTRL["Controladores HTTP con ISender"]
        SEG["Autenticación JWT Keycloak, políticas y 2FA"]
        CORR["ContextoDeUsuarioMiddleware y X-Correlation-Id"]
        HUB["Hubs SignalR en Comunicaciones y Reportería"]
    end

    subgraph APP["Application · casos de uso"]
        BEH["MediatR + FluentValidation + Pipeline Behaviors: RegistroTecnico, Autorizacion, AlcanceDelPrograma, Validacion, Transaccion"]
        HAND["Handlers de comandos y consultas"]
        PORTS["Puertos de salida: repositorios, lecturas CQRS, M2M, autorización, outbox y almacenamiento"]
    end

    subgraph DOM["Domain · núcleo sin dependencias"]
        AGG["Aggregates y raíces de agregado"]
        VO["Value Objects"]
        DE["Domain Events"]
        DS["Servicios de dominio y políticas"]
    end

    subgraph INFRA["Infrastructure · adaptadores de salida"]
        EF["EF Core + PostgreSQL con esquema propio y migraciones"]
        REPO["Repositorios y lecturas CQRS"]
        UOW["Unidad de Trabajo: SaveChanges + bitácora local + outbox transaccional"]
        HF["Hangfire: despacho de outbox y trabajos programados"]
        M2M["Clientes HTTP M2M con client_credentials y adaptadores ACL"]
        SIG["SignalR para notificaciones y panel en tiempo real"]
        FBS["Almacén de archivos Firebase"]
    end

    CLIENT --> CTRL
    SEG --> CTRL
    CORR --> CTRL
    CTRL --> BEH
    HUB --> BEH
    BEH --> HAND
    HAND --> AGG
    AGG --> VO
    AGG --> DE
    AGG --> DS
    HAND --> PORTS
    REPO -.->|"implementa"| PORTS
    UOW -.->|"implementa"| PORTS
    M2M -.->|"implementa"| PORTS
    SIG -.->|"implementa"| PORTS
    FBS -.->|"implementa"| PORTS
    REPO --> EF
    UOW --> EF
    HF --> UOW
    M2M -->|"HTTP /internos/* y /api/*"| EXT["Otros microservicios y sistemas externos"]
```

**Cómo aplica cada capa**

- **Api:** controladores delgados que envían comandos/consultas con MediatR (`ISender`) y devuelven `ProblemDetails`/DTOs; validan el JWT de Keycloak en cada endpoint mediante políticas; `ContextoDeUsuarioMiddleware` traduce el token a `IUsuarioActual` e `ICorrelacion`; los hubs SignalR viven en Comunicaciones y Reportería.
- **Application:** casos de uso con CQRS (`IComando` e `IConsulta` en `Ascenso.Evaluacion.Application/Abstracciones/Mensajes.cs`); el pipeline de behaviors ejecuta log técnico, autorización dinámica, alcance por programa, validación FluentValidation y transacción en ese orden. Los puertos de salida se definen aquí y los implementa Infraestructura.
- **Domain:** agregados con invariantes, Value Objects, eventos de dominio y servicios de dominio puros; no referencia ASP.NET Core, EF Core, MediatR ni infraestructura. Los métodos reciben `ahora` desde `IReloj` en vez de leer el reloj del sistema.
- **Infrastructure:** `DbContext` EF Core + Npgsql con migraciones y esquema propio de la base del servicio; repositorios y lecturas CQRS (`AsNoTracking`); `UnidadDeTrabajo` confirma en la misma transacción el cambio del agregado, las filas de bitácora y los mensajes de outbox; Hangfire despacha el outbox y ejecuta trabajos recurrentes; los clientes HTTP M2M usan `client_credentials` y traductores ACL; SignalR y Firebase implementan los puertos correspondientes.
- **Outbox y entrega:** los eventos de integración se publican después del `SaveChanges` desde la tabla de outbox; la entrega es al menos una vez y cada receptor deduplica por `eventoId` (bandeja de eventos recibidos o `IRegistroDeEventosProcesados`). Si un destino falla, el mensaje queda pendiente para reintento.

## 4. Diagrama 3 — Seguridad, 2FA, autorización dinámica y auditoría

```mermaid
sequenceDiagram
    actor U as Usuario del portal
    participant WEB as Portal Next.js 16 (:3000)
    participant KC as Keycloak 26 (:8080)
    participant GW as API Gateway YARP (:5000)
    participant API as Microservicio .NET 8 (:5001-:5008)
    participant ADM as Administración (:5007)
    participant REP as Reportería (:5008)

    U->>WEB: Inicia sesión en el portal
    WEB->>KC: Authorization Code + PKCE
    KC-->>U: Solicita credenciales y segundo factor TOTP
    U->>KC: Ingresa contraseña y código TOTP
    KC-->>WEB: Código de autorización
    WEB->>KC: Intercambia código por tokens
    KC-->>WEB: Access token JWT y refresh token
    WEB->>GW: Solicitud con Authorization Bearer y X-Correlation-Id
    GW->>GW: CorrelacionMiddleware propaga o genera X-Correlation-Id
    GW->>GW: BloqueoSuperficieInternaMiddleware descarta prefijos internos con 404
    GW->>API: Reenvía la solicitud con JWT y X-Correlation-Id
    API->>API: Valida firma, emisor, audiencia, rol y amr=otp
    API->>ADM: GET /internos/autorizacion/contexto/usuarioId con JWT M2M client_credentials
    Note over API,ADM: Evaluación dinámica en cada solicitud, sin caché entre solicitudes. El adaptador memoiza solo dentro de la misma petición HTTP.
    alt Administración no disponible o respuesta inválida
        ADM-->>API: Error, timeout o 5xx
        API-->>GW: 503 fail-closed
        GW-->>WEB: 503
    else Contexto vigente con activo, tipo, permisos, alcance y programas
        ADM-->>API: Contexto de autorización
        opt Si el servicio requiere decisión centralizada
            API->>ADM: POST /internos/autorizacion/decidir
            ADM-->>API: Permitido o Denegado
        end
        API->>API: AutorizacionBehavior evalúa permiso, alcance y conflictos
        alt Acceso denegado
            API->>ADM: POST /internos/autorizacion/accesos-denegados
            ADM->>ADM: Registra AccesoDenegado en su bitácora
            API->>REP: Envía RegistroDeBitacora del rechazo desde el outbox
            API-->>GW: 403 con respuesta uniforme
            GW-->>WEB: 403
        else Acceso permitido
            API->>API: Ejecuta el caso de uso y confirma transacción con bitácora local y outbox
            API->>REP: Envía RegistroDeBitacora desde el outbox por Hangfire
            API-->>GW: 200 o 201
            GW-->>WEB: 200 o 201
        end
        REP->>REP: Consolida en cadena SHA-256 encadenada por HashAnterior
        Note over REP: El VerificadorDeIntegridad diario recorre la cadena y alerta a Dirección ante una alteración (CA-70.5)
    end
```

**Verificación del flujo de seguridad**

- **Login y 2FA:** el portal usa Authorization Code + PKCE contra Keycloak; los roles del personal (`Coordinador`, `MiembroDelComite`, `AdministradorFinanciero`, `Direccion`, `PersonalInterno`) están compuestos con `RequiereSegundoFactor` y exigen TOTP. Las APIs validan firma, emisor, audiencia, rol y `amr=otp` donde la política lo requiere (ver [matriz de roles](../seguridad/matriz-roles.md)).
- **Correlación:** el Gateway propaga o crea `X-Correlation-Id`; los servicios lo reciben en `ContextoDeUsuarioMiddleware` y lo usan en log técnico y bitácora. CORS permite `Authorization`, `Content-Type`, `X-Correlation-Id`, `X-Requested-With` y `X-SignalR-User-Agent`.
- **Autorización dinámica sin caché entre solicitudes:** el puerto `IAutorizacion` consulta en Administración el contexto vigente (activo, tipo, permisos, alcance y programas). En Evaluación, `AutorizacionHttp` memoiza la consulta solo dentro de la misma solicitud HTTP, con timeout de 5 segundos, y no cachea entre solicitudes (I-T4). Cualquier error de red, timeout, 4xx/5xx o JSON inválido devuelve `null` y el `AutorizacionBehavior` responde **503 fail-closed** (`Error.AutorizacionNoDisponible`).
- **Rutas reales de autorización:** en el código vigente `AutorizacionController` expone `GET /internos/autorizacion/contexto/{usuarioId}`, `POST /internos/autorizacion/decidir` y `POST /internos/autorizacion/accesos-denegados`. El contrato funcional de evaluación dinámica corresponde a la primera y a la segunda; no existe la ruta `POST /internos/autorizacion/evaluar` en el repositorio actual, por lo que se documentan las rutas reales verificadas.
- **Acceso denegado:** la respuesta hacia afuera es uniforme (`403`) sin revelar la existencia del recurso; la denegación sensible se informa a Administración (`/internos/autorizacion/accesos-denegados`), que registra `AccesoDenegado`. El servicio deja el `RegistroDeBitacora` correspondiente en su outbox.
- **Bitácora consolidada:** cada servicio escribe su bitácora local en la misma transacción que la decisión y publica `RegistroDeBitacora` hacia Reportería (`POST /internos/eventos`), además de los eventos de dominio. Reportería consolida en una cadena inmutable donde `Hash = SHA-256(forma canónica + HashAnterior)`; `VerificadorDeIntegridad` verifica la cadena diariamente y alerta a Dirección si detecta una alteración (CA-70.5). Los datos sensibles se sanean antes de salir (RD-25).

## 5. Diagrama 4 — Flujo de eventos de integración y bitácora consolidada

```mermaid
flowchart LR
    subgraph CORE["Flujo macro de negocio"]
        POS["Postulaciones (:5001)"]
        EVA["Evaluación (:5002)"]
        PRO["Programas (:5003)"]
        DES["Desembolsos (:5004)"]
        GES["Gestión de Becas (:5005)"]
        ADM["Administración (:5007)"]
    end

    subgraph SALIDA["Convergencia y salida"]
        COM["Comunicaciones (:5006)"]
        REP["Reportería (:5008)"]
        WEB["Portal Next.js (:3000)"]
    end

    POS -->|"PostulacionEnEvaluacion y expediente"| EVA
    EVA -->|"RankingEmitido, ListaDeEspera y PostulacionRechazada"| PRO
    EVA -->|"RankingEmitido y PostulacionRechazada"| POS
    PRO -->|"OfertaEmitida, OfertaRechazada, OfertaExpirada y BecaRevocada"| EVA
    PRO -->|"OfertaAceptada, CompromisoAprobado y configuración del programa"| GES
    GES -->|"BecaOtorgada, BecaActivada, BecaSuspendida, BecaReactivada, BecaRevocada, BecaRenovada y BecaConcluida"| PRO
    GES -->|"Estado para pagos y ciclo de vida versionado"| DES
    DES -->|"Cuotas programadas y estado financiero"| GES
    DES -->|"DesembolsoPagado, DesembolsoDevuelto y DesembolsoCancelado"| PRO
    PRO -->|"Reservas y liberaciones de presupuesto y cupo"| DES
    PRO -->|"PeriodoDeReporteAbierto y VentanaDeRenovacionAbierta"| GES
    ADM -->|"JWT, autorización dinámica, calendario académico y conflictos"| POS & EVA & PRO & DES & GES & COM & REP

    POS & EVA & PRO & DES & GES & ADM -->|"Eventos de integración por outbox, al menos una vez e idempotentes por eventoId"| COM
    POS & EVA & PRO & DES & GES & COM & ADM -->|"Eventos de dominio y RegistroDeBitacora por outbox"| REP
    COM -->|"RegistroDeBitacora"| REP
    COM -->|"Notificaciones en tiempo real por /hubs/notificaciones y /hubs/consultas"| WEB
    REP -->|"Proyecciones, panel de indicadores y /hubs/indicadores"| WEB
    REP -->|"ReporteDeImpactoEnviado y avisos institucionales"| COM
```

**Lectura del flujo**

- **Núcleo de negocio:** `Postulaciones` alimenta a `Evaluación` con las postulaciones En evaluación; `Evaluación` emite el ranking y los resultados de rechazo; `Programas` emite ofertas y recibe los resultados de lista de espera; `Gestión de Becas` mantiene el estado legal de la beca y lo publica hacia `Desembolsos` y `Programas`; `Desembolsos` publica pagos, devoluciones y cancelaciones para la contabilidad presupuestaria de `Programas`; `Administración` provee identidad, autorización dinámica, calendario y conflictos a todas las áreas.
- **Comunicaciones (`:5006`):** recibe los eventos de integración de todas las áreas por su outbox/bandeja y los traduce en notificaciones, recordatorios y consultas; empuja al portal por SignalR en `/hubs/notificaciones` y `/hubs/consultas`.
- **Reportería (`:5008`):** recibe eventos de dominio y `RegistroDeBitacora` de todos los servicios, consolida proyecciones y la cadena sellada de bitácora, expone el panel por `/hubs/indicadores` y envía sus propios eventos hacia Comunicaciones. La configuración de `EVENTOS_DESTINOS` en `docker-compose.yml` enruta los eventos de cada servicio hacia Comunicaciones y Reportería (con destinos dedicados y autenticados para eventos entre áreas).
- **Garantías:** entrega al menos una vez desde el outbox, reintentos con Hangfire y deduplicación por `eventoId` en el receptor; los eventos no llevan contraseñas, tokens, códigos OTP, secretos 2FA, ingresos familiares ni números de cuenta completos (RD-25).

## 6. Catálogo de patrones de diseño y decisiones arquitectónicas clave

### 6.1 Patrones implementados y archivos reales

| Patrón | Archivos reales de referencia | Uso en ASCENSO |
|---|---|---|
| **API Gateway / Reverse Proxy** | `src/Gateway/Ascenso.Gateway.Api/Program.cs`, `src/Gateway/Ascenso.Gateway.Api/appsettings.json`, `src/Gateway/Ascenso.Gateway.Api/Middleware/BloqueoSuperficieInternaMiddleware.cs`, `src/Gateway/Ascenso.Gateway.Api/Middleware/CorrelacionMiddleware.cs` | YARP enruta `/api/*` y `/hubs/*` a los 8 microservicios; CORS para el portal; bloqueo de superficie interna con `404` antes de YARP; propagación de `X-Correlation-Id`. |
| **Outbox Transaccional** | `src/Evaluacion/Ascenso.Evaluacion.Infrastructure/Persistencia/UnidadDeTrabajo.cs`, `src/Evaluacion/Ascenso.Evaluacion.Infrastructure/Persistencia/Modelos.cs`, `src/Evaluacion/Ascenso.Evaluacion.Infrastructure/Mensajeria/DespachadorDeOutbox.cs`, `src/Evaluacion/Ascenso.Evaluacion.Infrastructure/Mensajeria/Publicadores.cs` | El cambio del agregado, la bitácora local y el mensaje de outbox se confirman en la misma transacción; Hangfire despacha después con reintentos y entrega al menos una vez. El mismo patrón se repite en los demás servicios. |
| **CQRS + Mediator** | `src/Evaluacion/Ascenso.Evaluacion.Application/Abstracciones/Mensajes.cs`, `src/Evaluacion/Ascenso.Evaluacion.Application/DependencyInjection.cs`, `src/Evaluacion/Ascenso.Evaluacion.Infrastructure/Persistencia/Lectura.cs`, `src/Evaluacion/Ascenso.Evaluacion.Api/Controllers/RankingController.cs` | Comandos (`IComando`) para escritura transaccional y consultas (`IConsulta`) sobre modelos de lectura sin transacción (`AsNoTracking`); los controladores despachan con `ISender` de MediatR. |
| **Pipeline Behavior / Decorator (AOP)** | `src/Evaluacion/Ascenso.Evaluacion.Application/Comportamientos/RegistroTecnicoBehavior.cs`, `AutorizacionBehavior.cs`, `AlcanceDelProgramaBehavior.cs`, `ValidacionBehavior.cs`, `TransaccionBehavior.cs` | Preocupaciones transversales encadenadas en el pipeline de MediatR: log técnico, autorización dinámica, alcance por programa, validación FluentValidation y transacción con outbox. |
| **Adapter + Factory para Universidades A/B** | `src/GestionDeBecas/Ascenso.GestionDeBecas.Infrastructure/Universidades/Proveedores.cs`, `src/GestionDeBecas/Ascenso.GestionDeBecas.Api/Controllers/ReportesAcademicosCertificadosController.cs` | `FabricaDeProveedoresAcademicos` elige `ProveedorUniversidadA` o `ProveedorUniversidadB` según la universidad configurada; cada adaptador traduce respuestas JSON heterogéneas a `EstatusAcademicoNormalizado` y comparte el puerto `IProveedorEstatusAcademico`. |
| **Strategy (cifrado, notificaciones, calendario y autorización)** | Cifrado: `src/Postulaciones/Ascenso.Postulaciones.Infrastructure/Persistencia/Cifrado.cs`, `src/Desembolsos/Ascenso.Desembolsos.Infrastructure/Seguridad/ProtectorDeDatos.cs` · Notificaciones: `src/Comunicaciones/Ascenso.Comunicaciones.Application/Notificaciones/PuertosDeNotificaciones.cs`, `src/Comunicaciones/Ascenso.Comunicaciones.Infrastructure/Notificaciones/CanalesDeCorreo.cs`, `CanalesDeSms.cs` · Calendario: `src/Desembolsos/Ascenso.Desembolsos.Domain/Calendario/Estrategias.cs` · Autorización: `src/Administracion/Ascenso.Administracion.Domain/Autorizacion/ServicioDeAutorizacion.cs`, `src/Evaluacion/Ascenso.Evaluacion.Infrastructure/Identidad/Autorizacion.cs` | Estrategias intercambiables para cifrar/proteger datos sensibles, enviar por correo/SMS, calcular calendarios de desembolso y resolver el contexto de autorización según el rol, alcance y conflictos. |
| **Repository + Unit of Work** | `src/Evaluacion/Ascenso.Evaluacion.Application/Abstracciones/Puertos.cs`, `src/Evaluacion/Ascenso.Evaluacion.Application/Abstracciones/IEvaluacionRepository.cs`, `src/Evaluacion/Ascenso.Evaluacion.Infrastructure/Persistencia/Repositorios.cs`, `src/Evaluacion/Ascenso.Evaluacion.Infrastructure/Persistencia/UnidadDeTrabajo.cs` | Un repositorio por raíz de agregado con métodos del negocio y sin exponer `IQueryable`; `IUnidadDeTrabajo.ConfirmarAsync` guarda agregados, bitácora y outbox en una transacción y detecta conflictos de concurrencia optimista. |
| **Anti-Corruption Layer** | `src/Evaluacion/Ascenso.Evaluacion.Infrastructure/Postulaciones/CatalogoDePostulaciones.cs`, `ConsultaDeExpediente.cs`, `src/Evaluacion/Ascenso.Evaluacion.Infrastructure/Ciclos/CatalogoDeCiclos.cs`, `src/Evaluacion/Ascenso.Evaluacion.Infrastructure/Programas/CondicionesDelPrograma.cs`, `src/Evaluacion/Ascenso.Evaluacion.Infrastructure/Identidad/ConflictosDelCoordinador.cs`, `DirectorioDeEvaluadoresKeycloak.cs`, `src/Administracion/Ascenso.Administracion.Infrastructure/Usuarios/ProveedoresDeIdentidad.cs` | Traductores y adaptadores HTTP/Keycloak que aíslan el dominio de modelos externos (Áreas 1, 3 y 7, Keycloak, Universidad Aliada, Firebase); los simulados solo se habilitan en `Development`. |
| **Máquinas de estado de dominio** | `src/Evaluacion/Ascenso.Evaluacion.Domain/Evaluaciones/EstadoEvaluacion.cs`, `src/Evaluacion/Ascenso.Evaluacion.Domain/Ciclos/PeriodoDeRevision.cs`, `src/Evaluacion/Ascenso.Evaluacion.Domain/Rankings/ValoresDelRanking.cs`, `src/Evaluacion/Ascenso.Evaluacion.Domain/ListasDeEspera/ValoresDeListaDeEspera.cs` | Estados y transiciones con los nombres del documento oficial, protegidos dentro de los agregados (`Evaluacion`, `CicloDeEvaluacion`, `Ranking`, `ListaDeEspera`) con `Result`/`Error` para errores de negocio esperados. |
| **Event-driven / Lenguaje publicado** | `src/Evaluacion/Ascenso.Evaluacion.Infrastructure/Mensajeria/Publicadores.cs`, `src/Reporteria/Ascenso.Reporteria.Domain/Bitacora/RegistroDeBitacora.cs`, `src/Reporteria/Ascenso.Reporteria.Domain/Bitacora/VerificadorDeIntegridad.cs`, `src/Reporteria/Ascenso.Reporteria.Infrastructure/Bitacora/AdaptadoresDeBitacora.cs` | Eventos de integración con sobre común `{ eventoId, tipo, origen, ocurridoEn, correlacion, contenido }`; `RegistroDeBitacora` sellado con SHA-256 encadenado y verificado diariamente (CA-70.5). |

### 6.2 Decisiones arquitectónicas clave

| Decisión | Implementación verificada | Consecuencia |
|---|---|---|
| **Borde único y superficie interna cerrada** | Gateway YARP en `:5000`; `BloqueoSuperficieInternaMiddleware` intercepta `/internos`, `/integracion`, `/api/postulaciones/internos`, `/api/postulaciones/integracion` y `/api/identidad/otp` y responde `404`. | El portal no puede invocar rutas M2M/internas ni OTP; los microservicios se comunican entre sí solo por la red interna con M2M. |
| **Database-per-Service** | 8 microservicios con 8 bases `ascenso_*` en PostgreSQL 16; cada `DbContext` usa su esquema propio (salvo Gestión de Becas, que usa el esquema por defecto y `hangfire_gestion_becas`). | No hay lecturas ni escrituras cruzadas entre bases; la integración es por API interna, eventos o ACL. |
| **Identidad y autorización centralizadas** | Keycloak 26 emite JWT con roles, `amr=otp` y atributos; cada API valida firma, emisor, audiencia y política; Administración expone el contexto de autorización dinámica y `POST /internos/autorizacion/decidir`. | Un cambio de permisos aplica en la siguiente operación sin esperar a que expire el token; el fallo del servicio de autorización es **503 fail-closed**. |
| **Outbox + Hangfire + idempotencia** | `UnidadDeTrabajo` escribe bitácora y outbox en la misma transacción; `DespachadorDeOutbox` y trabajos recurrentes corren con Hangfire (`Hangfire__Habilitado: "true"` en los 8 servicios del compose). | La entrega es al menos una vez; los receptores deduplican por `eventoId`. Los procesos programados (recordatorios, vencimientos, cierres) son reintentables. |
| **Bitácora local + consolidación sellada** | Cada servicio escribe su bitácora local y publica `RegistroDeBitacora`; Reportería consolida la cadena con `HashAnterior` y `SHA-256`; `VerificadorDeIntegridad` corre a diario. | Toda decisión queda trazada con actor, correlación y justificación; cualquier alteración rompe la cadena y alerta a Dirección (CA-70.5). |
| **Tiempo real con SignalR a través del Gateway** | Hubs `/hubs/notificaciones` y `/hubs/consultas` en Comunicaciones; `/hubs/indicadores` en Reportería; rutas y CORS configurados en el Gateway. | El portal mantiene un único borde para APIs y WebSockets; el JWT de SignalR se acepta por `?access_token=` solo en `/hubs`. |
| **Integraciones externas detrás de ACL** | Keycloak (`IProveedorDeIdentidad`), Firebase Storage (almacenes de archivos), Mock Postman de Universidad Aliada (`FabricaDeProveedoresAcademicos`) y SMTP/Mailpit. | Los modelos externos no entran al dominio; los adaptadores simulados solo se habilitan en `Development` y los fallos de dependencias sensibles fallan cerrado. |
| **Trazabilidad transversal y mínimo privilegio** | `X-Correlation-Id` en Gateway y servicios; `RegistroTecnicoBehavior` para log técnico; `AutorizacionBehavior` y alcance por programa; saneamiento de campos sensibles antes de eventos y bitácora (RD-25). | Las operaciones son observables de extremo a extremo sin exponer secretos, datos socioeconómicos, contraseñas, OTP ni tokens en eventos, respuestas o documentación. |
