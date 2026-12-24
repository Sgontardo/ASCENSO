## Why

Una vez establecida la base `features/seguimiento`, el portal necesita las pantallas académicas y de permanencia que ya soporta `Ascenso.GestionDeBecas.Api`: entrega/corrección de reportes académicos con constancias (HU-51), consulta de permanencia del becario (HU-54) y bandeja del Coordinador para decidir consecuencias por incumplimiento (HU-55).

**Trazabilidad:**
- **RF / Reglas:** RF-24 (reportes académicos), RF-25 (evaluación de permanencia y consecuencias); RN-02, RN-03, RN-11 (OTP cuando aplica revocación), RN-12 (2FA), RN-20, RN-21; almacenamiento seguro de constancias PDF/JPEG/PNG ≤ 10 MiB (RNF).
- **Historias de usuario:** HU-51 (Entregar el reporte académico del periodo), HU-54 (Evaluar el cumplimiento de las condiciones de permanencia — consulta del becario), HU-55 (Aplicar la consecuencia por incumplimiento).
- **Dependencia:** Construye sobre `src/Web/src/features/seguimiento/` y `ConfirmacionOtp` de `web-area5-suspension-reactivacion-y-revocacion`.
- **Microservicio(s) afectado(s):** `src/Web` (consume `Ascenso.GestionDeBecas.Api` vía `/api/seguimiento/:ruta*`; sin cambios C# ni migraciones).

## What Changes

- Ampliación de `FuenteDeSeguimiento`, `fuenteHttp.ts` (soporte `multipart/form-data` para constancias) y `fuenteSimulada.ts`.
- Nuevas rutas Next.js:
  - `/seguimiento/mi-beca/reportes` (`Becario`): formulario dinámico de entrega y corrección de reporte académico por periodo (HU-51), precarga de reporte certificado por universidad y validación cliente de archivos PDF/JPEG/PNG ≤ 10 MiB.
  - `/seguimiento/mi-beca/permanencia` (`Becario`): consulta del resultado de permanencia del periodo (`Cumple`/`NoCumple`, condiciones incumplidas, origen, consecuencia y `siguientePaso`, HU-54).
  - `/seguimiento/incumplimientos` (`Coordinador` + 2FA): bandeja de incumplimientos por decidir (HU-55) con acciones Confirmar, Ajustar (`permitidas`: `LlamadoDeAtencion`, `Suspension`, `Revocacion`), Descartar con justificación y flujo `ConfirmacionOtp` obligatorio cuando la consecuencia es `Revocacion`.
- Entrada en `src/Web/src/shared/auth/navegacionPorRol.ts`: `clave: "incumplimientos-permanencia"`, `etiqueta: "Incumplimientos"`, `ruta: "/seguimiento/incumplimientos"`, `area: "seguimiento"`, `roles: ["Coordinador"]`.

## Capabilities

### New Capabilities

*(Ninguna)*

### Modified Capabilities

- `web-frontend`: Incorpora entrega/corrección de reportes académicos (HU-51), consulta de permanencia del becario (HU-54) y decisión de consecuencias por incumplimiento con OTP para revocación (HU-55).

## Impact

- Ampliación de `src/Web/src/features/seguimiento/` y nuevas rutas bajo `src/Web/src/app/(portal)/seguimiento/`.
- Actualización de `src/Web/src/shared/auth/navegacionPorRol.ts`.
- Sin cambios en backend `.NET`, `docker-compose.yml`, `.env.example`, ni secretos.
