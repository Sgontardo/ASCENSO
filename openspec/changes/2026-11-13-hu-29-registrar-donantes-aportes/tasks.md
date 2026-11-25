# Tasks: HU-29 Registrar donantes y sus aportes

Referencias:
- `design.md` (decisiones 1 a 9).
- `docs/ddd/area-3/07-agregado-donante.md`, `06-agregado-programa-de-beca.md`, `12-value-objects.md`, `14-eventos-de-dominio.md` y `19-decisiones-y-supuestos.md`.
- INV-DON-01 a INV-DON-04, INV-PRG-01 a INV-PRG-04, INV-PRG-12 y las filas CA-29.x de `docs/ddd/area-3/17-trazabilidad-reglas.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor). Cada prueba lleva el código del CA o FA en su nombre. Todo se ejecuta sobre los proyectos `src/Becas.*` y `tests/Becas.*`.

## 1. Modelo de dominio documentado

- [x] 1.1 Revisar `docs/ddd/area-3/07-agregado-donante.md`, `06-agregado-programa-de-beca.md`, `12-value-objects.md` y `14-eventos-de-dominio.md` contra este `design.md` y corregir lo que no coincida (formatos de identificación, `NuevoAporte`, `AjusteDeAporte`, regla del neto del aporte, errores). Actualizar en `19-decisiones-y-supuestos.md` la tabla de deuda técnica (decisión 9).

## 2. Dominio: donantes, aportes y ajustes

- [x] 2.1 Escribir las pruebas de los VO del donante y verificar que fallan (rojo):
  - `IdentificacionFiscal`: RIF de empresa válido e inválido; cédula y RIF personal para persona y egresado; normalización (`j-12345678-9` y `J123456789` son iguales);
  - `NombreODenominacion`: 2 a 150 caracteres, recortado;
  - `ContactoDelDonante`: persona obligatoria, correo válido y de 254 caracteres como máximo, teléfono válido.
- [x] 2.2 Implementar los VO, `TipoDeDonante` y `EstadoDonante` hasta verde.
- [x] 2.3 Escribir las pruebas del agregado `Donante` y verificar que fallan:
  - registro Activo con `DonanteRegistrado`;
  - FA-6 actualizar contacto con `DonanteActualizado` (sin evento si no cambia) y sin forma de cambiar la identificación;
  - FA-5 desactivar con `DonanteDesactivado`, idempotente;
  - `PuedeAportar`.
- [x] 2.4 Implementar `Donante`, sus eventos y `DonanteErrors` hasta verde.
- [x] 2.5 Escribir las pruebas de aportes y ajustes en `ProgramaDeBeca` y verificar que fallan:
  - CA-29.2 `RegistrarAporte` suma al total, completa los datos del aporte y registra `AporteRegistrado`;
  - FA-3 monto 0 o negativo → `Aporte.MontoInvalido`; fecha futura y referencia vacía o larga;
  - aportes iniciales de la HU-26 con periodo de inicio, fecha y referencia estándar;
  - FA-4 ajuste negativo y positivo con `AporteAjustado`; el aporte original no cambia;
  - ajuste de monto 0, sin justificación o sobre un aporte ajeno → rechazo;
  - CA-29.5 disponible 5.000 y ajuste de -8.000 → `Programa.DisponibleInsuficiente`; ajuste de -5.000 → disponible 0;
  - neto del aporte negativo → `Aporte.NetoNegativo`;
  - `VersionDeRevision` sube con aportes y ajustes;
  - CA-29.4 `Aporte` y `AjusteDeAporte` sin setters públicos ni métodos de cambio (reflexión).
- [x] 2.6 Implementar `NuevoAporte` ampliado, los cambios en `Aporte`, `AjusteDeAporte`, `MontoDeAjuste`, `Justificacion`, `RegistrarAporte`, `RegistrarAjuste`, `Disponible`, eventos y `AporteErrors` hasta verde. Verificar que las pruebas de la HU-26, la HU-27 y la HU-28 siguen en verde.

## 3. Aplicación: comandos, consultas y bitácora

- [x] 3.1 Escribir las pruebas de `RegistrarDonanteHandler`, `ActualizarContactoDelDonanteHandler` y `DesactivarDonanteHandler` con dobles y verificar que fallan:
  - CA-29.1 / FA-1 identificación duplicada → `Donante.IdentificacionDuplicada` con el id existente en `Detalles`;
  - publicación de los eventos; donante inexistente → `Donante.NoEncontrado`.
- [x] 3.2 Escribir las pruebas de `RegistrarAporteHandler` y `RegistrarAjusteDeAporteHandler` y verificar que fallan:
  - CA-29.2 y FA-2 aporte válido;
  - periodo inexistente, donante inactivo (FA-5) o no registrado;
  - el donante sigue registrado si su primer aporte falla;
  - FA-4 y CA-29.5 ajustes;
  - RN-03 con `TransaccionBehavior`.
- [x] 3.3 Escribir las pruebas de `ObtenerAportes`, `BuscarDonantes` y `ObtenerDonante` y verificar que fallan: CA-29.3 por donante, programa y periodo con ajustes y neto; sin criterio → error de validación; la búsqueda enmascara la identificación.
- [x] 3.4 Escribir las pruebas de autorización y verificar que fallan: CA-29.6 Coordinador → acceso denegado; Dirección y Finanzas con 2FA → pasan; RN-12 sin 2FA → acceso denegado.
- [x] 3.5 Implementar comandos, consultas, DTO, validadores FluentValidation, los puertos `IDonanteRepository` e `IAportesReader`, `IdentificacionDuplicadaException` y su traducción en `TransaccionBehavior` hasta verde.
- [x] 3.6 Cambiar `RegistrarProgramaHandler` (HU-26) para exigir donantes registrados y activos (`Programa.DonanteNoRegistrado`, `Programa.DonanteInactivo`), con sus pruebas.
- [x] 3.7 Escribir las pruebas de los manejadores de bitácora de los cinco eventos (sin identificación, correo ni teléfono en los datos) y luego implementarlos hasta verde. Prueba de arquitectura en verde.

## 4. Infraestructura: persistencia, unicidad e inmutabilidad

- [x] 4.1 Escribir las pruebas de integración y verificar que fallan:
  - guardar y recuperar un donante y un programa con aportes completos y ajustes;
  - índice único: dos contextos que registran la misma identificación → el segundo falla con `IdentificacionDuplicadaException`;
  - el interceptor rechaza modificar o borrar un aporte o un ajuste;
  - dos ajustes simultáneos sobre el mismo programa → `ConflictoDeConcurrenciaException`;
  - `IAportesReader` por donante, programa y periodo.
- [x] 4.2 Mapear `Donante`, las columnas nuevas de `Aporte`, `AjusteDeAporte` y el índice único; implementar `DonanteRepository` (también `IDonanteReader`), `AportesReader`, `InmutabilidadDeAportesInterceptor` y la traducción del error de unicidad en `UnitOfWork`. Retirar el `DonanteReader` simulado.

## 5. API y autorización

- [x] 5.1 Escribir las pruebas de API y verificar que fallan:
  - alta de donante → 201;
  - CA-29.1 duplicado → 409 con el id existente;
  - CA-29.2 aporte → 201 y el presupuesto sube;
  - FA-4 ajuste → 201;
  - CA-29.5 → 422;
  - CA-29.3 consultas;
  - FA-5 y FA-6;
  - CA-29.6 Coordinador → 403; sin 2FA → 403;
  - CA-29.4: OpenAPI no tiene `PUT`, `PATCH` ni `DELETE` de aportes o ajustes.
- [x] 5.2 Agregar la política `RequiereFinanzasODireccion2FA`, `DonantesController`, `AportesController` y el mapeo de errores (decisión 7) hasta verde.
- [x] 5.3 Agregar a `ApiDePrueba` un ayudante para registrar donantes y usarlo en las pruebas de API de la HU-26, la HU-27 y la HU-28.

## 6. Verificación de la HU

- [x] 6.1 Recorrer los escenarios de `specs/donantes-aportes-inmutables.spec.md` y comprobar que cada uno (CA-29.1 a CA-29.6, FA-1 a FA-6, RN-03, RN-12) está cubierto por al menos una prueba. `dotnet test` en los tres proyectos en verde y sin advertencias.
- [x] 6.2 Medir la cobertura de Dominio y Aplicación de la HU (≥ 90 % de líneas y ramas).
- [x] 6.3 Validar el change con `openspec validate 2026-11-13-hu-29-registrar-donantes-aportes --strict` si el CLI está instalado; si no, revisión manual de estructura y rutas. *(CLI no instalado: revisión manual hecha; `proposal.md`, `design.md`, `tasks.md` y `specs/donantes-aportes-inmutables.spec.md` con 7 requisitos y 31 escenarios GIVEN/WHEN/THEN, rutas de archivos verificadas.)*

## Workflow follow-up

- Un solo commit en `feature/hu29-registrar-donantes-y-aportes` y PR hacia `develop`.
- Avisar en el PR que registrar un programa (HU-26) ahora exige donantes registrados.
- Proponer el cambio técnico `chore/programas-postgresql-y-estructura` (design, decisión 9).
