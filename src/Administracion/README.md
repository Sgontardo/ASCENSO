# Ascenso.Administracion (Área 7)

Microservicio **Administración**: Identidad y Acceso + Calendario Académico (RF-37 a RF-39, HU-73 a HU-79).
Sigue la plantilla del Área 2 (`src/Evaluacion`): hexagonal en cuatro proyectos, MediatR con behaviors
(registro técnico → validación → transacción), EF Core + PostgreSQL (esquema `administracion`), bitácora local y
outbox despachado por Hangfire con el sobre común de eventos.

| | |
|---|---|
| Puerto local | 5007 (`dotnet run`) · `ADMINISTRACION_PORT` en el compose |
| Base | `ascenso_identidad` |
| Audiencia del JWT | `administracion-api` |
| Salud | `GET /salud` |
| Eventos entrantes | `POST /internos/eventos` (se guardan en `eventos_recibidos`) |

## Hecho

- Esqueleto del servicio: capas hexagonales, PostgreSQL con bitácora, outbox e inbox, seguridad con Keycloak y Docker.

## Pendiente

- HU-78 calendario académico.
- HU-79 conflictos de interés (`GET /conflictos-de-interes?declaranteId=&postulanteId=`, ya lo consume Evaluación).
- HU-73 a HU-77 cuentas, 2FA, usuarios internos, tipos de usuario y control de acceso (Keycloak), y el OTP de
  operaciones sensibles que pide Desembolsos (`IDENTIDAD_URL`).

## Correr

```powershell
dotnet test
dotnet run --project Ascenso.Administracion.Api   # con POSTGRES_* y KEYCLOAK_* del .env
```
