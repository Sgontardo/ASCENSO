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

- **HU-78 Calendario académico**: agregado `CalendarioAcademico` (un único Actual, sin solapamiento, Anterior no
  editable, eliminar solo Futuro sin uso), cambio automático diario a las 00:05 de la Fundación, aviso de periodo
  siguiente faltante (08:00) y cambio anticipado con justificación.
  - Servicio abierto (anónimo, lo consumen Postulaciones y Desembolsos): `GET /api/calendario/periodo-actual`,
    `GET /api/calendario/periodos`, `GET /api/calendario/periodos/{id}`, `GET /api/calendario/periodos/por-codigo/{codigo}`
    → `{ id, codigo, fechaInicio, fechaFin, estado }`.
  - Dirección con 2FA: `POST /api/calendario/periodos`, `PUT /api/calendario/periodos/{codigo}`,
    `DELETE /api/calendario/periodos/{codigo}`, `POST /api/calendario/periodos/{codigo}/activacion-anticipada`.

## Pendiente

- HU-79 conflictos de interés (`GET /conflictos-de-interes?declaranteId=&postulanteId=`, ya lo consume Evaluación).
- HU-73 a HU-77 cuentas, 2FA, usuarios internos, tipos de usuario y control de acceso (Keycloak), y el OTP de
  operaciones sensibles que pide Desembolsos (`IDENTIDAD_URL`).
- Consulta de uso de un periodo en las Áreas 1, 3 y 5 (CA-78.6): mientras no exista, fuera de desarrollo no se
  elimina ningún periodo.

## Correr

```powershell
dotnet test
dotnet run --project Ascenso.Administracion.Api   # con POSTGRES_* y KEYCLOAK_* del .env
```
