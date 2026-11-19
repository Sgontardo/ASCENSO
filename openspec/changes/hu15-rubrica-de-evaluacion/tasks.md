# Tasks: HU-15 Configurar la rúbrica de evaluación del ciclo

Referencias:
- `design.md` (decisiones 1 a 7).
- `docs/ddd/area-2/07-agregado-ciclo-de-evaluacion.md` y `11-value-objects.md`.
- Las decisiones transversales D-A2-01 a D-A2-10 de `docs/ddd/area-2/18-decisiones-y-supuestos.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor). Todo se ejecuta sobre la solución `src/Evaluacion/Ascenso.Evaluacion.sln`.

## 1. Dominio: Value Objects de la rúbrica

- [ ] 1.1 Escribir las pruebas de `Peso`, `RangoDePuntuacion`, `UmbralDeDiscrepancia` y `PuntajeMinimoDeAprobacion` y verificar que fallan (rojo). Deben cubrir:
  - peso 0, −1, 100,01 y 33,333 → fallo; peso 0,01, 33,33 y 100 → éxito;
  - rango 10–5, 5–5 y −1–10 → fallo; rango 0–10 → éxito;
  - umbral −0,01 y 101 → fallo; umbral 0 y 100 → éxito;
  - puntaje mínimo −5 y 100,5 → fallo; puntaje mínimo 60 → éxito;
  - más de 2 decimales → fallo (RD-43).
- [ ] 1.2 Agregar el id tipado `CriterioId` en `Domain/Comun/Identificadores.cs` e implementar los cuatro Value Objects en `Domain/Ciclos` como `record` inmutables con `Crear → Result<T>`. Implementar también `RubricaErrors` con códigos estables (`Rubrica.PesoInvalido`, `Rubrica.RangoInvalido`, `Rubrica.UmbralInvalido`, `Rubrica.PuntajeMinimoInvalido`). Verificar que las pruebas de 1.1 pasan.

## 2. Dominio: agregado `CicloDeEvaluacion` con su `Rubrica`

- [ ] 2.1 Escribir las pruebas de `CicloDeEvaluacion.Abrir` y `GuardarRubrica` y verificar que fallan:
  - el ciclo abierto queda con la rúbrica en Borrador y sin criterios;
  - CA-15.1: pesos 40-40-20 y rango 0–10 → Vigente con `RubricaGuardada`;
  - CA-15.2: 40-40-15 → `Rubrica.PesosNoSumanCien` con "Suma actual: 95%" y sigue en Borrador;
  - sin criterios → "Suma actual: 0%";
  - CA-15.3: rango 10–5 → `Rubrica.RangoInvalido`, que nombra el criterio;
  - peso 0;
  - nombre o descripción vacíos → `Rubrica.CriterioIncompleto`;
  - "Ensayo" y " ensayo " → `Rubrica.CriterioRepetido` (RD-42);
  - 33,33 + 33,33 + 33,34 → Vigente;
  - umbral 101 y puntaje mínimo −5 rechazados.
- [ ] 2.2 Escribir las pruebas de modificación y verificar que fallan:
  - Vigente modificada válidamente → sigue Vigente con `RubricaModificada`;
  - Vigente con una modificación inválida → conserva su contenido Vigente sin evento (RD-40);
  - Vigente guardada sin cambios → sin evento (RD-44).
- [ ] 2.3 Implementar en `Domain/Ciclos`: `CicloDeEvaluacion`, `Rubrica`, `Criterio`, `EstadoRubrica`, `DefinicionDeRubrica` y `DefinicionDeCriterio`, los eventos `RubricaGuardada` y `RubricaModificada` (con `CicloId`, `ProgramaId`, criterios, umbral y mínimo) y los errores `Rubrica.PesosNoSumanCien`, `Rubrica.CriterioIncompleto`, `Rubrica.CriterioRepetido` y `Rubrica.Congelada`. Seguir el orden de validación de la decisión 2 del design. Verificar que las pruebas de 2.1 y 2.2 pasan.
- [ ] 2.4 Escribir las pruebas de `RegistrarAsignacion` y de la rúbrica Congelada, e implementarlas (`RubricaCongelada`, `CicloErrors.RubricaNoVigente`). Verificar que pasan. Deben cubrir:
  - CA-15.4: Vigente → Congelada con `RubricaCongelada`;
  - una segunda asignación no registra otro evento;
  - Borrador → `Ciclo.RubricaNoVigente` y sigue en Borrador (RD-41);
  - CA-15.5: con la rúbrica Congelada, cambiar un peso o agregar un criterio → `Rubrica.Congelada` con "La rúbrica está congelada porque la evaluación del ciclo ya comenzó", sin cambios ni eventos.

## 3. Aplicación: comandos y consultas de la rúbrica

- [ ] 3.1 Definir los puertos y los DTOs y verificar con `dotnet build`:
  - `ICatalogoDeCiclos` con `CicloDePostulacion(CicloId, ProgramaId, Apertura)`;
  - `ICicloDeEvaluacionRepository` (`Obtener`, `Agregar`);
  - `ILecturaDeRubricas` (`ObtenerRubrica`, `ObtenerRubricaAnterior`, `HayRubricaAnterior`);
  - los DTOs `RubricaDto` y `CriterioDto`;
  - el error `Ciclo.NoEncontrado`.
- [ ] 3.2 Escribir con NSubstitute las pruebas de `GuardarRubricaDelCicloHandler` y verificar que fallan:
  - crea el `CicloDeEvaluacion` con la apertura del catálogo si no existe;
  - usa el existente si ya existe;
  - ciclo inexistente → `Ciclo.NoEncontrado`;
  - ciclo de otro programa → `Ciclo.NoEncontrado` sin tocar el repositorio (RD-46);
  - propaga `Rubrica.Congelada` y `Rubrica.PesosNoSumanCien`;
  - devuelve el `RubricaDto`.
- [ ] 3.3 Implementar el comando `GuardarRubricaDelCiclo` (`IComando`, `IRequiereProgramaACargo`), su validador FluentValidation (ids no vacíos, lista presente, nombre ≤ 100 y descripción ≤ 1000 caracteres → `Validacion.Datos`) y el handler. Verificar que pasan las pruebas de 3.2 y la del validador.
- [ ] 3.4 Escribir las pruebas e implementar las consultas `ObtenerRubricaDelCiclo` (Borrador vacío con `hayRubricaAnterior` si aún no hay ciclo; `Ciclo.NoEncontrado` por RD-46) y `ObtenerRubricaDelCicloAnterior` (`null` si no hay, RD-45) como `IConsulta` con `IRequiereProgramaACargo`. Verificar que pasan.

## 4. Infraestructura: persistencia, lectura y catálogo de ciclos

- [ ] 4.1 Mapear `CicloDeEvaluacion` en `EvaluacionDbContext`:
  - `ciclo_de_evaluacion` con `xmin`;
  - `rubrica` owned 1:1;
  - `criterio` owned 1:N con `orden`;
  - Value Objects como `numeric(5,2)`, `EstadoRubrica` como texto, conversor de `CriterioId`.

  Crear la migración `Hu15Rubrica` y verificar que se aplica sobre PostgreSQL en las pruebas de integración (`BaseDeDatosFixture`).
- [ ] 4.2 Implementar `CicloDeEvaluacionRepository` y `LecturaDeRubricas`, incluida la búsqueda del ciclo anterior más reciente del programa con rúbrica Vigente o Congelada. Verificar con pruebas de Testcontainers:
  - guarda y recupera la rúbrica completa con sus criterios en orden;
  - reemplaza los criterios al modificar;
  - la lectura del ciclo anterior ignora los Borradores, los ciclos posteriores y los de otros programas;
  - una modificación y un congelamiento concurrentes producen `Concurrencia.Conflicto`.
- [ ] 4.3 Verificar con una prueba de integración que guardar, modificar y congelar dejan las filas `RubricaGuardada`, `RubricaModificada` y `RubricaCongelada` en `bitacora` (con actor, `programa_id` y datos de la rúbrica) y en `outbox`, y que un guardado rechazado no deja ninguna.
- [ ] 4.4 Implementar `CatalogoDeCiclosHttp` (`AREA1_CICLOS_URL`, `GET /ciclos/{id}`, 404 → `null`) y `CatalogoDeCiclosSimulado` (`CatalogoDeCiclos:UsarSimulado`, ciclos desde la configuración) y registrarlos en `DependencyInjection`. Sin URL ni simulado, el servicio no arranca, y `Program.cs` rechaza el simulado fuera de `Development`. Verificar con una prueba con un servidor HTTP simulado que se traducen la respuesta y el 404.

## 5. API y autorización

- [ ] 5.1 Renombrar la política `CoordinadorDelComite` a `CoordinadorDelPrograma` en `ClaimsDeAscenso`, `ConfiguracionDeSeguridad` y `ComiteEvaluadorController`. Verificar que las pruebas de la HU-14 siguen en verde.
- [ ] 5.2 Implementar `RubricaController` con `GET /rubrica`, `GET /rubrica/ciclo-anterior` (`204` si no hay) y `PUT /rubrica`, y registrar el catálogo simulado en `ApiDePrueba`. Verificar con pruebas de API (`WebApplicationFactory` + PostgreSQL en Testcontainers):
  - el flujo CA-15.1 de punta a punta (`PUT` → Vigente; `GET` la devuelve);
  - CA-15.2 → `422` con "Suma actual: 95%";
  - CA-15.6: token con el rol `AdministradorFinanciero` → `403` y la rúbrica no cambia;
  - Coordinador de otro programa → `403`;
  - sin 2FA → `403`;
  - ciclo de otro programa → `404` (RD-46);
  - la copia del ciclo anterior.
- [ ] 5.3 Agregar `AREA1_CICLOS_URL` sin valor a `.env.example` y documentar los endpoints en Swagger. Verificar que `/swagger` lista los tres endpoints de la rúbrica con su esquema de seguridad.

## 6. Verificación de la HU

- [ ] 6.1 Recorrer los escenarios de `specs/evaluacion/spec.md` y comprobar que cada uno (CA-15.1 a CA-15.6, FA-1 a FA-4, RD-40 a RD-46 y bitácora) está cubierto por al menos una prueba. Verificar con `dotnet test src/Evaluacion/Ascenso.Evaluacion.sln` en verde.
- [ ] 6.2 Ejecutar `openspec validate hu15-rubrica-de-evaluacion --strict` y verificar que pasa.

## Workflow follow-up

- Revisar el código; el merge de `feature/hu15-rubrica-de-evaluacion` lo hace Sergio.
- Ejecutar `openspec archive hu15-rubrica-de-evaluacion --yes` en la rama, antes del merge, para fusionar los requisitos en `openspec/specs/evaluacion/spec.md`.
