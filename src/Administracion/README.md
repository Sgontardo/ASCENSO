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

- **HU-79 Conflictos de interés**: registro único `ConflictoDeInteres` (irreversible, uno por declarante y
  postulante, ligado a la persona) y `ResponsableAlterno` (pendiente hasta que la Dirección asigna otro Coordinador
  o, si declaró la Dirección, otro usuario de Dirección, sin conflicto con el postulante).
  - Contrato que ya consume Evaluación (anónimo): `GET /api/conflictos-de-interes?declaranteId=&postulanteId=` →
    `{ "tieneConflicto": true|false }`. En Evaluación, `AREA7_CONFLICTOS_URL=http://administracion:8080/api`.
  - Coordinador o Dirección: `POST /api/conflictos-de-interes` `{ postulanteId, causa, explicacion, confirmado, origenId? }`
    (422 `Conflictos.YaDeclarado` si ya existe) y `GET /api/conflictos-de-interes/mios`.
  - Dirección con 2FA: `GET /api/conflictos-de-interes/reasignaciones?estado=` y
    `PUT /api/conflictos-de-interes/reasignaciones/{id}/alterno` `{ alternoId }`.
  - Evento `ConflictoDeInteresDeclarado` `{ conflictoId, declaranteId, rolDelDeclarante, postulanteId, causa, origenId }`
    (sin la explicación) y `ResponsableReasignado`. Los conflictos del comité que publica Evaluación (HU-17) entran
    por `/internos/eventos` y un trabajo de Hangfire los consolida cada minuto.

## Pendiente

- Directorio del personal para validar al alterno: hasta HU-75 (Keycloak) solo hay uno simulado en desarrollo
  (`DirectorioDePersonal:UsarSimulado`); fuera de desarrollo la asignación responde 503.
- Búsqueda del postulante (nombre, cédula, programa) para la pantalla de declaración: la da el Área 1.
- HU-73 a HU-77 cuentas, 2FA, usuarios internos, tipos de usuario y control de acceso (Keycloak), y el OTP de
  operaciones sensibles que pide Desembolsos (`IDENTIDAD_URL`).
- Consulta de uso de un periodo en las Áreas 1, 3 y 5 (CA-78.6): mientras no exista, fuera de desarrollo no se
  elimina ningún periodo.

## Correr

```powershell
dotnet test
dotnet run --project Ascenso.Administracion.Api   # con POSTGRES_* y KEYCLOAK_* del .env
```
