## Context

Este cambio amplía `src/Web/src/features/seguimiento/` reutilizando `ClienteHttp` (`baseUrl: "/api"`, `cache: "no-store"`, que soporta `FormData` nativo sin forzar `Content-Type`), `ConfirmacionOtp`, tokens de `src/Web/src/app/globals.css` y componentes de `src/Web/src/shared/ui/`.

## Goals / Non-Goals

**Goals:**
- Renderizar dinámicamente las condiciones del programa configuradas en backend para HU-51 y evitar subidas inválidas antes de llamar a la API.
- Permitir al `Coordinador` con 2FA resolver la bandeja de incumplimientos (HU-55) exigiendo OTP cuando confirme o ajuste a `Revocacion`.

**Non-Goals:**
- No implementar endpoints de recepción desde universidad aliada (HU-52 es API M2M) ni alertas automáticas (HU-53 es proceso programado).
- No modificar backend `.NET`, `docker-compose.yml`, `.env.example` ni introducir `Moq`.

## Decisions

### 1. Contratos HTTP verificados contra `Ascenso.GestionDeBecas.Api`

- **HU-51 (`ReportesAcademicosController`, política `Becario`):**
  - `GET /api/seguimiento/mi-beca/reportes/{periodo}?becaId=` → `Formulario { becaId, periodo, fechaLimiteDeEntrega, escalaMinima, escalaMaxima, condiciones: Condicion[], certificado: DatosAcademicos | null, requiereMatricula, reporteId, vigente: DatosAcademicos | null, puedeCorregir }`.
  - `POST /api/seguimiento/mi-beca/reportes` (`multipart/form-data`, `201 Acuse { reporteId, version, entregaTardia, estado }`).
  - `PUT /api/seguimiento/mi-beca/reportes/{reporteId}` (`multipart/form-data`, `200 Acuse` cuando `puedeCorregir === true`).
  - Campos `FormData`: `periodo`, `datos` (JSON serializado con `promedio`, `aprobadas`, `reprobadas`, `matricula` y `valores` por nombre exacto de condición), `becaId` opcional, archivos `notas`, `inscripcion` y constancias dinámicas (`tipoDeDato === 3`) usando el nombre exacto de la condición como clave de `FormData`.
  - Validación cliente: extensión `.pdf`/`.jpg`/`.jpeg`/`.png` y tamaño ≤ 10 MiB (`10485760` bytes) por archivo. Manejar HTTP `409` (versión cambió) y `503` (almacenamiento no disponible).
- **HU-54 (`PermanenciaController`, política `Becario`):**
  - `GET /api/seguimiento/mi-beca/permanencia/{periodo}?becaId=` → `MiPermanencia { becaId, periodo, resultado, evaluadoEn, origenReporte, condicionesIncumplidas, consecuencia, estadoPropuesta, siguientePaso }`.
- **HU-55 (`ConsecuenciasController` + `SolicitudesDeConsecuencia.cs`, política `DecidirConsecuencia`: `Coordinador` + 2FA):**
  - `GET /api/seguimiento/becas/incumplimientos` → `IncumplimientoPendiente[] { id, seguimientoId, becaId, becarioId, programaId, origen, propuestaEn, consecuencia, motivo, accionEsperada, permitidas, detalle }`.
  - `POST /api/seguimiento/becas/consecuencias/{id}/otp` → body `{ justificacion, nuevaConsecuencia, motivo, accionEsperada, fechaDeRevision, revisionIndefinida }` → `EmisionDeOtp { venceEn }`.
  - `POST /api/seguimiento/becas/consecuencias/{id}/confirmar` → mismo body + `codigo` (obligatorio cuando `consecuencia === "Revocacion"`).
  - `POST /api/seguimiento/becas/consecuencias/{id}/ajustar` → mismo body con `nuevaConsecuencia` elegida de `permitidas` y `codigo` cuando sea `"Revocacion"`.
  - `POST /api/seguimiento/becas/consecuencias/{id}/descartar` → body `{ justificacion }`.
  - **Atención:** el campo OTP aquí se llama **`codigo`** (distinto a `codigoOtp` en `RevocacionDeBecasController`).

### 2. Autorización por ruta y bitácora

- `/seguimiento/mi-beca/reportes` y `/seguimiento/mi-beca/permanencia`: `<GuardiaDeRuta rolesPermitidos={["Becario"]}>`.
- `/seguimiento/incumplimientos`: `<GuardiaDeRuta rolesPermitidos={["Coordinador"]} requiereSegundoFactor mensajeSinSegundoFactor="...">`.
- Bitácora en backend: `ReporteAcademicoRecibido`, `ReporteAcademicoTardio`, `ConsecuenciaConfirmada`, `ConsecuenciaAjustada`, `ConsecuenciaDescartada`, correlacionados con `X-Correlation-Id`.

## Risks / Trade-offs

- **Claves dinámicas de `FormData`:** El backend exige que el nombre de campo de un archivo de condición coincida exactamente con el nombre de la condición. Mitigación: usar `condicion.nombre` literal sin normalizar ni truncar y verificarlo en `fuentes.test.ts`.
- **OTP condicional en HU-55:** Solo `Revocacion` exige OTP. Mitigación: abrir `ConfirmacionOtp` únicamente cuando la consecuencia efectiva (confirmada o ajustada) sea `"Revocacion"`.
