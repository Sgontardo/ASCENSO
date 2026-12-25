# ASCENSO

**Plataforma de Becas y Ayudas Estudiantiles** — Proyecto de la materia **Desarrollo de Software** de Ingeniería Informática de la UCAB, semestre **septiembre–enero 2026**.

ASCENSO digitaliza el ciclo completo de una beca o ayuda estudiantil: registro y verificación de postulantes, evaluación por comité, programas y fondos, otorgamiento, desembolsos y pagos, seguimiento académico, comunicación, reportería, auditoría y administración. El sistema se organiza en **7 áreas funcionales** desplegadas sobre **8 microservicios .NET 8**, un **API Gateway YARP** y un **portal web React + Next.js 16**.

Arquitectura y stack: **React 19 + Next.js 16.4.6** · **API Gateway YARP** (`:5000`) · **8 microservicios .NET 8** con **DDD, arquitectura hexagonal/Clean, CQRS, máquinas de estado, Outbox transaccional y pruebas TDD** · **8 bases PostgreSQL 16** (Database-per-Service, más la base interna de Keycloak) · **Keycloak 26** con Authorization Code + PKCE, JWT y **2FA TOTP** para el personal · **Hangfire** para tareas programadas y despacho de Outbox · **SignalR** para notificaciones y panel en tiempo real · **Firebase Storage** para documentos y PDF · **Mailpit** para correo de desarrollo · **Mock Postman de Universidad Aliada** como API externa simulada.

Cobertura funcional: **40 requisitos funcionales** (`RF-01` a `RF-40`), **80 historias de usuario** (`HU-01` a `HU-80`) y **25 especificaciones OpenSpec** vigentes. La trazabilidad completa está en el [Índice maestro de trazabilidad (40 RF → 80 HU)](docs/indice-maestro-rf-hu.md).

## Componentes y puertos

Tabla fiel a `docker-compose.yml`. Todos los servicios son accesibles desde el host en los puertos indicados; los microservicios escuchan en el puerto `8080` dentro de la red de Compose.

| Servicio / componente | Stack / imagen | Puerto host | Base de datos | Responsabilidad |
|---|---|---:|---|---|
| `web` | React 19 + Next.js 16.4.6 (`./src/Web`) | `3000` | — | Portal web con OIDC PKCE contra Keycloak y consumo de APIs y hubs SignalR a través del Gateway. |
| `gateway` | `Ascenso.Gateway.Api` · .NET 8 · YARP | `5000` | — | Borde público: enruta `/api/*` y `/hubs/*`, propaga `X-Correlation-Id`, aplica CORS y bloquea la superficie interna con `404`. Expone `GET /salud`. |
| `postulacion` | `Ascenso.Postulaciones.Api` · .NET 8 | `5001` | `ascenso_postulacion` | **Área 1 · Postulaciones**: perfil, convocatorias, ciclos, documentos, verificación y resultados. |
| `evaluacion` | `Ascenso.Evaluacion.Api` · .NET 8 | `5002` | `ascenso_evaluacion` | **Área 2 · Evaluación y Comité**: comité, rúbrica, asignaciones, evaluaciones, revisión, ranking y lista de espera. |
| `programas` | `Ascenso.Programas.Api` · .NET 8 | `5003` | `ascenso_programas` | **Área 3 · Programas, Fondos y Otorgamiento**: programas, donantes, aportes, universidades, convenios, presupuesto, ofertas y compromisos. |
| `desembolsos` | `Ascenso.Desembolsos.Api` · .NET 8 | `5004` | `ascenso_desembolsos` | **Área 4 · Desembolsos y Pagos**: datos de pago, calendario, confirmaciones con OTP, fallos, devoluciones y reportes financieros. También expone alertas de revisión de suspensión y la interfaz OTP compartida. |
| `gestion-de-becas` | `Ascenso.GestionDeBecas.Api` · .NET 8 | `5005` | `ascenso_seguimiento` | **Área 5 · Gestión de Becas**: ciclo de vida legal de la beca, reportes académicos, permanencia, renovaciones, pausas, consecuencias y línea de tiempo. Recibe el Push M2M del Mock de Universidad Aliada. |
| `comunicaciones` | `Ascenso.Comunicaciones.Api` · .NET 8 | `5006` | `ascenso_comunicaciones` | **Área 6 · Comunicaciones**: notificaciones, recordatorios, consultas y canales de correo/SMS; hubs `/hubs/notificaciones` y `/hubs/consultas`. |
| `administracion` | `Ascenso.Administracion.Api` · .NET 8 | `5007` | `ascenso_identidad` | **Área 7 · Administración**: identidad, usuarios internos, tipos de usuario, autorización dinámica, OTP compartido, conflictos de interés y calendario académico. |
| `reporteria` | `Ascenso.Reporteria.Api` · .NET 8 | `5008` | `ascenso_reporteria` | **Área 6 · Reportería, Auditoría y Panel**: consentimiento, reporte de impacto, consolidado institucional, bitácora sellada, exportación para auditoría, panel de indicadores y hub `/hubs/indicadores`. |
| `postgres` | `postgres:16-alpine` | `5432` | 8 bases `ascenso_*` + base `keycloak` | Motor transaccional compartido con una base por microservicio (Database-per-Service). `deploy/postgres/init.sql` crea las bases. |
| `keycloak` | `quay.io/keycloak/keycloak:26.0` | `8080` | base `keycloak` | Proveedor OIDC: login PKCE, 2FA TOTP para el personal, JWT, JWKS, clientes M2M `client_credentials` y API de administración. |
| `mailpit` | `axllent/mailpit:v1.21` | `8025` | — | Buzón de correo de desarrollo para verificación, recuperación e invitaciones (UI `:8025`; SMTP `:1025` dentro de la red interna). |

## Estructura del repositorio

```text
ASCENSO/
├── src/
│   ├── Postulaciones/          # Área 1 · Ascenso.Postulaciones.sln (:5001)
│   ├── Evaluacion/             # Área 2 · Ascenso.Evaluacion.sln (:5002)
│   ├── Programas/              # Área 3 · Ascenso.Programas.sln (:5003)
│   ├── Desembolsos/            # Área 4 · Ascenso.Desembolsos.sln (:5004)
│   ├── GestionDeBecas/         # Área 5 · Ascenso.GestionDeBecas.sln (:5005)
│   ├── Comunicaciones/         # Área 6 · Ascenso.Comunicaciones.sln (:5006)
│   ├── Reporteria/             # Área 6 · Ascenso.Reporteria.sln (:5008)
│   ├── Administracion/         # Área 7 · Ascenso.Administracion.sln (:5007)
│   ├── Gateway/                # API Gateway YARP · Ascenso.Gateway.sln (:5000)
│   └── Web/                    # Portal React 19 + Next.js 16 (:3000, 76 rutas page.tsx)
├── docs/
│   ├── arquitectura/           # Arquitectura general y diagramas Mermaid
│   ├── ddd/                    # 7 áreas DDD, Context Map global y diagramas
│   ├── seguridad/              # Matriz de roles, endpoints y menú
│   ├── acuerdos/               # Contratos interáreas y base común
│   ├── operacion/              # Runbooks de Keycloak demo y despliegue web
│   ├── historias-de-usuario-completas-ascenso.md
│   ├── stack-tecnologico.md
│   └── indice-maestro-rf-hu.md # Trazabilidad 40 RF → 80 HU → 25 specs
├── deploy/
│   ├── keycloak/               # Realm ascenso, aprovisionamiento y verificación
│   ├── postgres/               # init.sql con las bases por microservicio
│   ├── demo/                   # Orquestador, siembras, verificaciones, datos y Excel de certificación
│   ├── postman/                # Mock de Universidad Aliada (colección y entorno)
│   └── firebase/               # Reglas de almacenamiento
├── openspec/
│   ├── specs/                  # 25 especificaciones OpenSpec vigentes
│   └── changes/                # Cambios OpenSpec del proyecto
├── .github/workflows/ci.yml    # CI: matriz backend (9 soluciones) + frontend (lint, tipos, tests, build)
├── docker-compose.yml          # Infraestructura común + 8 microservicios + Gateway + Web
├── .env.example                # Variables locales sin valores secretos
└── README.md
```

## Requisitos previos y puesta en marcha con Docker

### Requisitos

- **.NET 8 SDK**
- **Node.js 20+**
- **Docker Desktop** con **Docker Compose v2**
- **PowerShell 5.1+**

### Paso 1 — Configurar variables de entorno locales

Copie `.env.example` a `.env` y complete las variables locales. `.env` está ignorado por git y nunca debe versionarse.

```powershell
Copy-Item .env.example .env
```

### Paso 2 — Levantar el entorno con Docker Compose

```powershell
docker compose up -d --build
```

### Paso 3 — Verificar la salud del borde

El Gateway expone el endpoint público de salud; debe responder `200 OK` con `estado: "Saludable"` y `X-Correlation-Id`:

```powershell
Invoke-RestMethod http://localhost:5000/salud
# GET http://localhost:5000/salud
```

### Paso 4 — Preparar el entorno de demostración completo

Con Docker en ejecución y el `.env` configurado, un solo orquestador aprovisiona Keycloak (realm, clientes y **7 usuarios demo**), sincroniza la semilla del Área 7, asegura el calendario académico, siembra los datos de las **7 áreas** y ejecuta los verificadores:

```powershell
./deploy/demo/preparar-entorno-demo.ps1
```

Antes de ejecutarlo, defina en la sesión las variables de aprovisionamiento documentadas en la [guía de preparación y semilla demo](deploy/demo/README.md) (sin guardar secretos en el repositorio). El detalle del realm y sus claims está en [Operación de Keycloak demo](docs/operacion/keycloak-demo.md). El orquestador admite `-WhatIf` y `-SoloVerificar`; consulte los flags en la guía demo.

Perfiles demo creados (sin contraseñas en el repositorio):

| Cuenta demo | Rol / perfil |
|---|---|
| `direccion.demo@ascenso.test` | `Direccion` |
| `coordinador.demo@ascenso.test` | `Coordinador` |
| `finanzas.demo@ascenso.test` | `AdministradorFinanciero` |
| `evaluador1.demo@ascenso.test` | `MiembroDelComite` (interno) |
| `evaluador2.demo@ascenso.test` | `MiembroDelComite` (externo) |
| `postulante.demo@ascenso.test` | `Postulante` |
| `becario.demo@ascenso.test` | `Becario` (cuenta con roles `Postulante` + `Becario`) |

Los **5 roles internos** (`Coordinador`, `MiembroDelComite`, `AdministradorFinanciero`, `Direccion` y `PersonalInterno`) exigen **2FA TOTP** en Keycloak; `Postulante` y `Becario` no lo requieren.

Tras el arranque: portal `http://localhost:3000`, Gateway `http://localhost:5000`, Keycloak `http://localhost:8080` y Mailpit `http://localhost:8025`.

## Integración con Universidad Aliada (Mock Postman)

La Universidad Aliada es una **API externa simulada con Mock en Postman**, alineada con el código real de `GestionDeBecas`. En el sentido **Pull**, Gestión de Becas consulta el reporte académico a Universidad A o B mediante **Adapter + Factory** (`FabricaDeProveedoresAcademicos`, `ProveedorUniversidadA`, `ProveedorUniversidadB`), normalizando respuestas heterogéneas a un modelo común. En el sentido **Push**, el Mock envía el reporte certificado por **M2M directo** a `gestion-de-becas` en `:5005` (`PUT /internos/becas/{becaId}/periodos/{periodoId}/reporte-certificado`) con token `client_credentials` y validación de `azp` contra el cliente autorizado de la universidad.

El **Gateway bloquea con `404`** los prefijos internos (`/internos`, `/integracion`, `/api/postulaciones/internos`, `/api/postulaciones/integracion`, `/api/identidad/otp`) antes de YARP: solo expone la superficie pública `/api/*` y `/hubs/*`. Por eso el Push M2M entra directo al servicio en `:5005` (o por la red interna de Compose) y nunca a través de `:5000`. Colección, entorno y guion de defensa en [Mock de Universidad Aliada en Postman](deploy/postman/README.md).

## Pruebas y verificación

### Backend: 9 soluciones .NET 8

Desde la raíz del repositorio:

```powershell
dotnet test src/Gateway/Ascenso.Gateway.sln
dotnet test src/Postulaciones/Ascenso.Postulaciones.sln
dotnet test src/Evaluacion/Ascenso.Evaluacion.sln
dotnet test src/Programas/Ascenso.Programas.sln
dotnet test src/Desembolsos/Ascenso.Desembolsos.sln
dotnet test src/GestionDeBecas/Ascenso.GestionDeBecas.sln
dotnet test src/Comunicaciones/Ascenso.Comunicaciones.sln
dotnet test src/Reporteria/Ascenso.Reporteria.sln
dotnet test src/Administracion/Ascenso.Administracion.sln
```

### Frontend web

```powershell
cd src/Web
npm test
npm run lint
npm run build
```

### Pruebas aisladas de semilla (Testcontainers)

Crean un PostgreSQL 16 desechable con Docker (contenedores Linux), siembran dos veces, verifican y destruyen el entorno al terminar:

```powershell
./deploy/demo/sembrar-areas1-2-3-demo.ps1 -Aislado
./deploy/demo/sembrar-areas4-5-demo.ps1 -Aislado
./deploy/demo/sembrar-areas6-7-demo.ps1 -Aislado
```

### Validaciones de Compose y OpenSpec

```powershell
docker compose config --quiet
openspec validate --specs
```

El flujo equivalente de integración continua está en `.github/workflows/ci.yml` (matriz backend de 9 soluciones + lint, verificación de tipos, pruebas y build del frontend).

## Documentación y artefactos de entrega

| Artefacto | Enlace |
|---|---|
| Arquitectura general y diagramas | [docs/arquitectura/arquitectura-general.md](docs/arquitectura/arquitectura-general.md) |
| Índice DDD y Context Map global (7 áreas) | [docs/ddd/README.md](docs/ddd/README.md) |
| Índice maestro de trazabilidad (40 RF → 80 HU) | [docs/indice-maestro-rf-hu.md](docs/indice-maestro-rf-hu.md) |
| Historias de usuario completas | [docs/historias-de-usuario-completas-ascenso.md](docs/historias-de-usuario-completas-ascenso.md) |
| Matriz de roles, endpoints (321) y menú | [docs/seguridad/matriz-roles.md](docs/seguridad/matriz-roles.md) |
| Contratos interáreas (Áreas 6 y 7) | [docs/acuerdos/contratos-interareas-areas6-7.md](docs/acuerdos/contratos-interareas-areas6-7.md) |
| Stack tecnológico | [docs/stack-tecnologico.md](docs/stack-tecnologico.md) |
| Guía de preparación y semilla demo | [deploy/demo/README.md](deploy/demo/README.md) |
| Libro maestro de certificación (80 HU) | [deploy/demo/excel/ASCENSO-Certificacion-80-HU.xlsx](deploy/demo/excel/ASCENSO-Certificacion-80-HU.xlsx) |
| Mock de Universidad Aliada en Postman | [deploy/postman/README.md](deploy/postman/README.md) |
| Operación de Keycloak demo | [docs/operacion/keycloak-demo.md](docs/operacion/keycloak-demo.md) |
| Despliegue web | [docs/operacion/despliegue-web.md](docs/operacion/despliegue-web.md) |
