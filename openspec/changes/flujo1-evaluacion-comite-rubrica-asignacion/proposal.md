# Proposal — Flujo 1 del Área 2 en Frontend: Comité Evaluador, Rúbrica y Asignación (`HU-14` a `HU-16`)

## Why

El microservicio del Área 2 (`src/Evaluacion/Ascenso.Evaluacion.Api`) ya tiene el 100% de sus casos de uso, reglas de negocio y bitácora inmutable implementados y verificados (`openspec/specs/evaluacion/spec.md`), y la base del portal web (`src/Web/`) ya cuenta con el Design System oficial de Figma, `clienteHttp` y `AuthProvider` (`openspec/specs/web-frontend/spec.md`). Sin embargo, el Coordinador responsable todavía no dispone de las pantallas operativas para preparar la evaluación de un ciclo: conformar el comité evaluador (`HU-14`), definir la rúbrica (`HU-15`) y asignar las postulaciones `En evaluación` (`HU-16`).

Implementar este primer flujo vertical de extremo a extremo permite conectar el portal Next.js con la API real de `Ascenso.Evaluacion` (`:5002` en desarrollo o API Gateway `:5000`), cubriendo toda la preparación previa al inicio de las revisiones por parte del comité.

## What Changes

- **Módulo de dominio frontend `src/Web/src/features/evaluacion/`:**
  - Contratos TypeScript 1:1 con los DTOs y errores del backend de Área 2 en estricto lenguaje ubicuo del negocio.
  - Adaptador HTTP (`api/evaluacionApi.ts`) sobre `clienteHttp` para los 12 endpoints del Flujo 1 (`ComiteEvaluadorController`, `RubricaController` y `AsignacionController`).
  - Adaptador de contexto Programa/Ciclo (`api/contextoEvaluacion.ts`) que resuelve `programaId` y `cicloId` desde query params, los programas a cargo del JWT (`usuario.programas`) o selector manual de desarrollo mientras Áreas 1 y 3 publican sus catálogos HTTP en el Gateway.
  - Reglas puras testeables sin DOM (`utils/validacionRubrica.ts` y `utils/reglasAsignacion.ts`) para cálculo exacto de pesos a 2 decimales, nombres únicos de criterios, rango/umbral/mínimo de aprobación, mínimo de dos evaluaciones válidas, excepción justificada de evaluador único y fecha límite futura en la primera asignación.
  - Componentes de pantalla (`PanelEvaluacion`, `GestionComiteEvaluador`, `EditorRubrica`, `BandejaAsignacion`, `ModalSeleccionEvaluadores`, `NavegacionFlujo1`) reutilizando exclusivamente los componentes y tokens de `src/Web/src/shared/ui/`.
- **Rutas delgadas en `src/Web/src/app/(portal)/evaluacion/`:**
  - `/evaluacion`: panel de preparación del Flujo 1 con indicador `PasoAPaso` (Comité → Rúbrica → Asignación), contexto de programa/ciclo, KPIs de estado y alertas de reasignación; conserva entrada diferenciada para `MiembroDelComite` sin disparar consultas exclusivas del Coordinador.
  - `/evaluacion/comite`: pantalla **HU-14** (miembros activos/inactivos e Interno/Externo, búsqueda de candidatos con rol `MiembroDelComite`, incorporación múltiple y reactivación, designación/reemplazo de Jefatura única, desactivación con confirmación y alerta de mínimo `< 2` activos y de reasignación).
  - `/evaluacion/rubrica`: pantalla **HU-15** (estados `Borrador`, `Vigente` y `Congelada`, copia no destructiva del ciclo anterior, editor de criterios con suma exacta 100%, umbral y puntaje mínimo opcional, conservación de `Vigente` ante error de validación y bloqueo en `Congelada`).
  - `/evaluacion/asignaciones`: pantalla **HU-16** (bandeja de postulaciones `En evaluación`, bloqueos si rúbrica es `Borrador` o revisión cerrada, fecha límite obligatoria solo en la primera asignación con aviso de congelamiento, marcado de `"Requiere reasignación"`, selector de evaluadores disponibles sin conflictos/duplicados, excepción justificada de evaluador único y confirmación atómica por lote).
- **Extensión de seguridad en `src/Web/src/shared/auth/`:**
  - Soporte opcional `requiereSegundoFactor?: boolean` en `GuardiaDeRuta` para reflejar la exigencia de verificación en dos pasos (`amr: otp`) de las rutas de Área 2 (manteniendo la validación definitiva en el servidor).
  - Alineación de `USUARIOS_DE_PRUEBA` (`prueba-coordinador`, `prueba-miembro`, `prueba-jefatura`) con el UUID de programa de desarrollo `8a2c5d10-3b4e-4f61-8c70-00000000c0a1` configurado en `Ascenso.Evaluacion.Api/appsettings.Development.json`.
- **Habilitación de CORS en `Ascenso.Evaluacion.Api`:**
  - Política CORS configurable (`Cors:OrigenesPermitidos` / `CORS_ORIGENES_PERMITIDOS`, con `http://localhost:3000` por defecto en `Development`) en `Program.cs` permitiendo `Authorization`, `Content-Type` y `X-Correlation-Id` y exponiendo `X-Correlation-Id`, junto a su prueba de integración con `WebApplicationFactory`.

## Capabilities

### New Capabilities
- *(Ninguna: el comportamiento se incorpora como extensión directa de la capacidad `web-frontend`.)*

### Modified Capabilities
- `web-frontend`: incorpora las pantallas, validaciones de UI, extensión de guardia 2FA, integración HTTP real del Flujo 1 del Área 2 (`HU-14` a `HU-16`) y habilitación de CORS local en `Ascenso.Evaluacion.Api`.

## Impact

- **Trazabilidad RF / RNF / Reglas:**
  - **RF-06** (*Conformación del comité evaluador y asignación de evaluadores*): `HU-14`, `HU-16`.
  - **RF-07** (*Configuración de rúbrica de evaluación*): `HU-15`.
  - **RF-37 / RNF Seguridad y Trazabilidad:** control de acceso por rol `Coordinador`, alcance por programa (`programas`) y verificación en dos pasos (`amr: otp`), propagación de `X-Correlation-Id` y preservación de bitácora inmutable en el backend (`MiembroAgregadoAlComite`, `MiembroDesactivadoDelComite`, `JefaturaDelComiteDesignada`, `RubricaGuardada`, `RubricaModificada`, `RubricaCongelada`, `EvaluadorAsignado`, `ExcepcionDeEvaluadorUnicoAutorizada`).
  - **Reglas cubiertas:** `RN-02`, `RN-03`, `RN-06a`, `RN-06b`, `RN-07`, `RD-06`, `RD-07`, `RD-08`, `RD-37` a `RD-55`.
- **Microservicios / Módulos afectados:**
  - `src/Web/` (módulo `features/evaluacion/`, rutas `app/(portal)/evaluacion/`, `shared/auth/`).
  - `src/Evaluacion/Ascenso.Evaluacion.Api/` (únicamente configuración CORS en `Program.cs` y `appsettings.Development.json`, más prueba de integración CORS; sin cambios de dominio, aplicación ni base de datos).
  - `.env.example` (documentación de `CORS_ORIGENES_PERMITIDOS`, `NEXT_PUBLIC_EVALUACION_PROGRAMA_DEFECTO` y `NEXT_PUBLIC_EVALUACION_CICLO_DEFECTO`, sin secretos).
