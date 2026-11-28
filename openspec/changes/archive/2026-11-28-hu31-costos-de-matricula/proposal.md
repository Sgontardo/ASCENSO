# Proposal: HU-31 Actualizar el costo de matrícula de referencia por periodo

- **Área:** 3 – Programas, Fondos y Otorgamiento de Becas · **RF:** RF-14 · **Prioridad:** Debe tener
- **Actor principal:** Dirección de la Fundación
- **Reglas:** RD-10 (los valores usados no se modifican), RN-03 (bitácora)
- **Depende de:** HU-30 (agregado `UniversidadAliada` con sus costos iniciales)
- **Habilita:** HU-34 (monto de la oferta con el costo del periodo, CA-31.3 y CA-31.5), renovaciones del Área 5 y `condiciones-de-otorgamiento` del Área 2 (HU-33)
- **Microservicio:** `src/Programas/Ascenso.Programas.*`

## Why

El monto de cada beca sale del costo de matrícula de referencia de la carrera **en el periodo** de la beca. La HU-30 registra solo el costo inicial de cada carrera; sin esta HU:

1. **No hay tarifa para los periodos nuevos.** Una oferta de 2027-1 no tendría con qué calcularse.
2. **Corregir un costo podría reescribir montos ya calculados**, contra RD-10.

## What Changes

- **Registrar los costos de un periodo** (pasos 3 a 5, CA-31.1, FA-2): la Dirección elige un periodo existente e ingresa el costo de una o varias carreras activas de una universidad con convenio Vigente. Todo o nada:
  - cada costo debe ser mayor que cero (se señala la carrera);
  - no puede existir ya un costo de esa carrera para ese periodo (se señala la carrera).
  - Se registra `CostoDeMatriculaRegistrado` con todos los costos del periodo.
- **Corregir un costo** (FA-1, CA-31.4): solo si todavía **no se usó** en ninguna oferta, renovación ni desembolso, y siempre con justificación. Cada corrección queda en el historial del costo (monto anterior, nuevo, justificación, quién y cuándo) y registra `CostoDeMatriculaCorregido`. Si ya se usó, se rechaza.
- **Historial de costos** (paso 2): por carrera, todos sus costos por periodo con sus correcciones.
- **Costo de un periodo para otras HU** (paso 6, CA-31.2): `ObtenerCosto(carrera, periodo)` devuelve el costo de ese periodo o nada; los periodos anteriores conservan el suyo. La HU-34 lo usará para calcular la oferta y bloquearla si falta (CA-31.3, CA-31.5, FA-3).
- **Registro de usos de costos:** una tabla donde la HU-34 (ofertas) y los eventos de las Áreas 4 y 5 (renovaciones y desembolsos) dejarán constancia de cada uso. Hoy está vacía; la corrección la consulta en la misma transacción.

## Capabilities

### Modified Capabilities
- `programas-y-fondos`: costos de matrícula por periodo, su corrección con justificación y su historial.

## Impact

- **API nueva:** `GET`/`POST /api/programas/universidades/{id}/costos` y `PUT /api/programas/universidades/{id}/costos/{carreraId}/{periodoId}`. Dirección con 2FA para escribir; Dirección o Coordinador con 2FA para consultar.
- **Fuera de alcance:**
  - bloquear la oferta y alertar a la Dirección cuando falta un costo (FA-3, CA-31.5): ocurre al emitir la oferta, en la HU-34;
  - llenar el registro de usos: HU-34 y los eventos de las Áreas 4 y 5.
