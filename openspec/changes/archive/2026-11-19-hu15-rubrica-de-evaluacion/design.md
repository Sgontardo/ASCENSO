# Design: HU-15 Configurar la rúbrica de evaluación del ciclo

## Context

Motivación en `proposal.md`, requisitos en `specs/evaluacion/spec.md`. El microservicio `Ascenso.Evaluacion` ya existe desde la HU-14 (`src/Evaluacion/`). Esta HU reutiliza sin cambios estas piezas:

- La base del dominio: `RaizDeAgregado`, `Result`/`Error` e ids tipados.
- La cadena de behaviors de MediatR: `RegistroTecnico` → `AlcanceDelPrograma` → `Validacion` → `Transaccion`.
- La `UnidadDeTrabajo`, que escribe la bitácora y el outbox en la misma transacción.
- `ResultadoHttp`, la validación del JWT de Keycloak y las pruebas con Testcontainers.

Modelo de dominio de referencia:
- `docs/ddd/area-2/07-agregado-ciclo-de-evaluacion.md` (`CicloDeEvaluacion`, `Rubrica`).
- `11-value-objects.md` (`Peso`, `RangoDePuntuacion`, `UmbralDeDiscrepancia`, `PuntajeMinimoDeAprobacion`).
- `13-eventos-de-dominio.md`.
- `16-trazabilidad-reglas.md` (RN-06a, RN-06b, RD-06, RD-08 y las nuevas RD-40 a RD-46).
- Decisiones transversales D-A2-01 a D-A2-10 en `18-decisiones-y-supuestos.md`.

Restricciones:
- El ciclo de postulación es del Área 1 (HU-03, capability `convocatorias`), que todavía no está implementada.
- La primera asignación de evaluadores es de la HU-16, que tampoco existe aún, pero el CA-15.4 ya necesita congelar la rúbrica.

## Goals / Non-Goals

**Goals:**
- Agregado `CicloDeEvaluacion` con su `Rubrica` y la máquina de estados Borrador → Vigente → Congelada, probada sin base de datos (TDD).
- Guardar, consultar y copiar la rúbrica por la API, con autorización en cada endpoint.
- Puerto anticorrupción hacia el ciclo de postulación del Área 1.

**Non-Goals:**
- La asignación de evaluadores, el periodo de revisión y la fecha límite (HU-16). Aquí solo se crea el punto de entrada que congela la rúbrica, sin endpoint.
- El cálculo del puntaje con la rúbrica (`Rubrica.CalcularPuntaje`, HU-18) y el uso del umbral y del puntaje mínimo (HU-20 y HU-21).
- Las pantallas de Next.js.

## Decisions

### 1. `CicloDeEvaluacion` como agregado y `Rubrica` como entidad interna
Se sigue la decisión 8 de `18-decisiones-y-supuestos.md`:
- `CicloDeEvaluacion` comparte el `CicloId` del ciclo de postulación y guarda su `ProgramaId` y su `AperturaDelCiclo` (fecha de apertura del ciclo de postulación, que sirve para saber cuál es el ciclo anterior).
- Nace con la fábrica `CicloDeEvaluacion.Abrir(cicloId, programaId, apertura)`, con la rúbrica en Borrador y sin criterios. El handler de guardar lo crea la primera vez, como el comité en la HU-14.
- La `Rubrica` no se modifica desde fuera del agregado. Así RN-06b (no cambiar la rúbrica iniciada la evaluación) y RD-06 (la primera asignación la congela) se protegen en la misma raíz y con la misma versión `xmin`.

**Alternativa:** que `Rubrica` sea un agregado propio. Se descarta porque el congelamiento y la asignación tendrían que coordinar dos agregados en una transacción, o aceptar una ventana en la que se podría modificar una rúbrica que ya tiene asignaciones.

### 2. Un único `GuardarRubrica` atómico que devuelve `Result`
El DDD (07) separaba `DefinirCriterios` y `GuardarRubrica` y usaba excepciones. Se reemplaza por un solo método:

`Result CicloDeEvaluacion.GuardarRubrica(DefinicionDeRubrica definicion, DateTimeOffset ahora)`

`DefinicionDeRubrica` es el dato de entrada sin validar: criterios (nombre, descripción, peso, mínimo, máximo), umbral y mínimo opcional. El método valida en este orden y devuelve el primer error:

1. Si la rúbrica está Congelada → `Rubrica.Congelada` (FA-4).
2. Por cada criterio, en orden:
   - nombre o descripción vacíos → `Rubrica.CriterioIncompleto`;
   - nombre repetido (normalizado con `Trim` e insensible a mayúsculas) → `Rubrica.CriterioRepetido` (RD-42);
   - `Peso.Crear` o `RangoDePuntuacion.Crear` fallan → `Rubrica.PesoInvalido` o `Rubrica.RangoInvalido`, con el nombre del criterio (FA-2, RD-43).
3. Si la suma de los pesos ≠ 100 → `Rubrica.PesosNoSumanCien`, con "La suma de los pesos debe ser exactamente 100%. Suma actual: {X}%" (FA-1). La suma se formatea sin ceros sobrantes (`95`, `99.5`).
4. `UmbralDeDiscrepancia.Crear` y `PuntajeMinimoDeAprobacion.Crear` → `Rubrica.UmbralInvalido` y `Rubrica.PuntajeMinimoInvalido`.
5. Si todo es válido:
   - si estaba en Borrador, pasa a Vigente y registra `RubricaGuardada`;
   - si estaba Vigente y el contenido cambió, lo reemplaza y registra `RubricaModificada`;
   - si estaba Vigente y el contenido es igual, no hace nada (RD-44).

Si la validación falla, el agregado no cambia (RD-40), y como el `Result` es un fallo, `TransaccionBehavior` revierte la transacción. Los criterios guardados reciben un `CriterioId` nuevo cada vez que cambia la rúbrica: mientras no esté Congelada, ninguna evaluación los referencia.

**Value Objects** (`Domain/Ciclos`), cada uno con su fábrica `Crear → Result<T>`:
- `Peso`: mayor que 0 y hasta 100.
- `RangoDePuntuacion`: mínimo ≥ 0 y máximo > mínimo.
- `UmbralDeDiscrepancia`: entre 0 y 100.
- `PuntajeMinimoDeAprobacion`: entre 0 y 100.

Todos rechazan más de 2 decimales (`decimal.Round(v, 2) != v`, RD-43). Son `record` inmutables.

**Patrones:** Aggregate, Factory Method, Value Object, State (máquina de estados de `EstadoRubrica`), Domain Events y Result.

**Alternativa:** validar todo con FluentValidation en la aplicación. Se descarta porque son reglas del negocio y deben vivir en el dominio. FluentValidation solo valida la forma: ids no vacíos, lista presente y longitud máxima de nombre (100) y descripción (1000).

### 3. Congelamiento: `RegistrarAsignacion` mínimo para el CA-15.4
`Result CicloDeEvaluacion.RegistrarAsignacion(DateTimeOffset ahora)` se comporta según el estado de la rúbrica:

| Estado | Resultado |
|---|---|
| Borrador | `Ciclo.RubricaNoVigente` ("El ciclo necesita una rúbrica Vigente para asignar evaluadores", RD-41) |
| Vigente | pasa a Congelada y registra `RubricaCongelada` (RD-06) |
| Congelada | éxito sin evento (asignaciones posteriores) |

En esta HU no tiene endpoint ni handler. La HU-16 lo llamará desde `AsignarEvaluadores` y le agregará la fecha límite y la apertura del periodo de revisión, sin romper estas pruebas. Es el mismo criterio que la `Evaluacion` mínima de la HU-14.

### 4. El ciclo de postulación por un puerto anticorrupción (precondición HU-03)
Puerto de salida (Application):

`ICatalogoDeCiclos.Obtener(CicloId, ct) → CicloDePostulacion?`

`CicloDePostulacion(CicloId, ProgramaId, DateTimeOffset Apertura)` es el único dato que este contexto necesita del Área 1.

Adaptadores (Infrastructure):
- **`CatalogoDeCiclosHttp`:** hace `GET {AREA1_CICLOS_URL}/ciclos/{cicloId}` y traduce la respuesta. Un 404 se convierte en `null`.
- **`CatalogoDeCiclosSimulado`:** lee los ciclos de `CatalogoDeCiclosSimulado:Ciclos` y se activa con `CatalogoDeCiclos:UsarSimulado=true`. `Program.cs` lo rechaza fuera de `Development`, igual que el directorio simulado. Sin URL y sin simulado, el servicio no arranca (D-A2-08).

Los comandos y consultas de la rúbrica consultan el puerto y aplican RD-46: si el ciclo no existe o su `ProgramaId` no es el de la ruta, devuelven `Ciclo.NoEncontrado` → `404`. El alcance del programa ya lo verificó `AlcanceDelProgramaBehavior`. Esta segunda comprobación impide que un Coordinador use su propio `programaId` en la ruta para llegar a un ciclo ajeno.

**Patrones:** Adapter / Anti-Corruption Layer.

**Alternativa:** consumir un evento `CicloDePostulacionPublicado` del Área 1. Se descarta por ahora porque el transporte entre microservicios aún no está definido. Si se define, solo cambia el adaptador.

### 5. Copia del ciclo anterior como consulta (CQRS)
`ObtenerRubricaDelCicloAnterior(programaId, cicloId)` es una `IConsulta`:
1. Busca en el modelo de lectura el `CicloDeEvaluacion` del mismo programa con la `AperturaDelCiclo` más reciente anterior a la del ciclo actual y con rúbrica Vigente o Congelada (RD-45).
2. Devuelve sus criterios, el umbral y el puntaje mínimo, o `null` (sin rúbrica anterior).

No crea estado ni eventos. El frontend prellena el formulario y el Coordinador guarda con el comando normal. Esto reemplaza `RubricaFactory.CopiarDe` y el comando `CopiarRubricaDelCicloAnterior` del DDD (12 y 14).

`ObtenerRubricaDelCiclo` devuelve el estado, los criterios, el umbral, el mínimo y `hayRubricaAnterior`. Si el ciclo todavía no tiene `CicloDeEvaluacion`, devuelve un Borrador vacío sin escribir nada.

**Alternativa:** guardar la copia como Borrador. Se descarta porque crearía un estado intermedio sin evento de bitácora, y la HU solo define tres eventos.

### 6. API y autorización
Se agrega el controlador `RubricaController`. Todas las rutas cuelgan de `/api/evaluacion/programas/{programaId}/ciclos/{cicloId}`:

| Método y ruta | Caso de uso | Autorización |
|---|---|---|
| `GET /rubrica` | consulta `ObtenerRubricaDelCiclo` | `CoordinadorDelPrograma` + alcance |
| `GET /rubrica/ciclo-anterior` | consulta `ObtenerRubricaDelCicloAnterior` (`204` si no hay) | `CoordinadorDelPrograma` + alcance |
| `PUT /rubrica` `{ criterios: [{ nombre, descripcion, peso, minimo, maximo }], umbralDeDiscrepancia, puntajeMinimoDeAprobacion? }` | comando `GuardarRubricaDelCiclo` | `CoordinadorDelPrograma` + alcance |

- La política `CoordinadorDelComite` se renombra a `CoordinadorDelPrograma` (refactor sin cambio de comportamiento): exige el rol `Coordinador` y `amr` con `otp`.
- Un Administrador financiero no tiene el rol `Coordinador`, así que recibe `403` (CA-15.6).
- La respuesta del `PUT` es el `RubricaDto` actualizado.
- Errores con `ResultadoHttp`:
  - `Ciclo.NoEncontrado` → `404`.
  - `Rubrica.*` y `Ciclo.RubricaNoVigente` → `422` con el mensaje.
  - Forma inválida → `400`.
  - Conflicto de concurrencia → `409`.

### 7. Persistencia, CQRS y concurrencia
- **Escritura:** `ICicloDeEvaluacionRepository.Obtener(cicloId)` y `Agregar(ciclo)`, con EF Core con seguimiento.
- **Lectura:** `ILecturaDeRubricas` (`AsNoTracking`, proyección a DTO), que incluye la búsqueda del ciclo anterior.
- **Tablas nuevas en el esquema `evaluacion`** (migración `Hu15Rubrica`):
  - `ciclo_de_evaluacion` (`ciclo_id` PK, `programa_id`, `apertura_del_ciclo`, `xmin`), con índice (`programa_id`, `apertura_del_ciclo`).
  - `rubrica` (owned 1:1, `ciclo_id` PK/FK, `estado`, `umbral_discrepancia`, `puntaje_minimo` null).
  - `criterio` (owned 1:N, PK `ciclo_id` + `criterio_id`, `orden`, `nombre`, `descripcion`, `peso`, `rango_min`, `rango_max`).
  - Los valores son `numeric(5,2)`.
- **Concurrencia optimista** con `xmin` en `ciclo_de_evaluacion`. Si el Coordinador modifica la rúbrica al mismo tiempo que la HU-16 registra la primera asignación, gana uno y el otro recibe `409`. Al reintentar, encuentra la rúbrica Congelada (`15-consistencia-y-concurrencia.md`). `UnidadDeTrabajo` ya marca la raíz como modificada cuando solo cambian entidades internas.
- **Bitácora:** los eventos llevan `ProgramaId`, así que `SerializadorDeEventos.ProgramaDe` llena `programa_id` sin cambios.
  - `RubricaGuardada` y `RubricaModificada` llevan `CicloId`, `ProgramaId`, criterios (nombre, peso, mínimo, máximo), umbral y puntaje mínimo.
  - `RubricaCongelada` lleva `CicloId`, `ProgramaId` y la fecha.

## Risks / Trade-offs

- **[El Área 1 aún no expone el ciclo de postulación]** → El puerto aísla el contrato. El adaptador simulado permite desarrollar y probar, y la URL se configura cuando el Área 1 publique su API. Hay que acordar con el Área 1 la forma de `GET /ciclos/{id}`.
- **[El Área 7 autoriza por permisos (`ConfigurarRubrica`) y aquí se autoriza por rol]** → Se mantiene el rol `Coordinador`, como en la HU-14, y el nombre está en un solo lugar (`ClaimsDeAscenso`). Si el Área 7 emite permisos en el JWT, solo cambia la política.
- **[`RegistrarAsignacion` mínimo puede cambiar en la HU-16]** → Las pruebas de esta HU fijan solo el congelamiento y RD-41.
- **[Los ids de criterio cambian en cada modificación]** → Solo hasta el congelamiento. Desde ahí son estables y la HU-18 los usa en `NotaDeCriterio`.

## Migration Plan

- Migración aditiva `Hu15Rubrica`: tres tablas nuevas, sin tocar las de la HU-14 y sin datos previos.
- **Rollback:** revertir la migración (nada depende todavía de estas tablas).
- **Configuración:** agregar `AREA1_CICLOS_URL` a `.env.example`, sin valor.

## Open Questions

- Forma exacta del endpoint del ciclo de postulación del Área 1 (ruta y nombres de campos). Solo afecta a `CatalogoDeCiclosHttp`.
- Si el Área 7 publicará permisos en el JWT en lugar de roles. Solo afecta a la política de autorización.
