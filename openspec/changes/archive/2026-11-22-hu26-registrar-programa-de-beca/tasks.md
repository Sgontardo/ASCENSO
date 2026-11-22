# Tasks: HU-26 Registrar un programa de becas

Convención: cada tarea es atómica y verificable. Escribir la prueba antes (o junto) con la implementación. Referenciar el código CA/FA en el nombre de cada prueba.

---

## Fase 1: Dominio (Entidades, Value Objects y Tests Unitarios)

### 1.1 Value Objects
- [x] 1.1.1 Crear `Dinero` (decimal con 2 decimales, suma, multiplicación, sin negativos donde aplique).
- [x] 1.1.2 Test: `Dinero` suma correctamente y rechaza valores con más de 2 decimales.
- [x] 1.1.3 Crear `NombrePrograma` (3–120 caracteres, recortado, comparación normalizada).
- [x] 1.1.4 Test: `NombrePrograma` rechaza vacío, corto y largo.
- [x] 1.1.5 Crear `Cupo` (> 0).
- [x] 1.1.6 Test: `Cupo` rechaza 0 y negativos.
- [x] 1.1.7 Crear `DuracionEnPeriodos` (> 0).
- [x] 1.1.8 Test: `DuracionEnPeriodos` rechaza 0 y negativos.

### 1.2 Cobertura (Strategy)
- [x] 1.2.1 Crear `Cobertura` abstracta con `Validar()` y `CalcularMonto()`.
- [x] 1.2.2 Crear `CoberturaTotal` y su test (monto = costo de referencia).
- [x] 1.2.3 Crear `CoberturaParcial` y tests: porcentaje 1, 50, 99 válidos; 0, 100 y negativos inválidos (FA-4).
- [x] 1.2.4 Test: cobertura parcial 50% sobre 1.200 devuelve 600 (base de CA-34.1).
- [x] 1.2.5 Crear `CoberturaMontoFijo` y tests: > 0 válido; 0 y negativo inválidos (FA-4).

### 1.3 Aporte
- [x] 1.3.1 Crear entidad `Aporte` inmutable (sin setters ni método de borrado) (RD-10).
- [x] 1.3.2 Test: un aporte con monto 0 o negativo no se crea (FA-2).
- [x] 1.3.3 Test: no existe API pública para modificar el monto de un aporte (CA-29.4 como guardia).

### 1.4 Agregado `ProgramaDeBeca`
- [x] 1.4.1 Crear `EstadoPrograma` (`EnConfiguracion`, `PendienteDeAprobacion`, `Vigente`).
- [x] 1.4.2 Crear `ProgramaDeBeca.Registrar(...)` con constructor privado.
- [x] 1.4.3 Test CA-26.1: aportes 30.000 + 20.000 → presupuesto 50.000, estado `EnConfiguracion`.
- [x] 1.4.4 Test CA-26.2: sin aportes se rechaza.
- [x] 1.4.5 Test FA-2: único aporte en cero se rechaza.
- [x] 1.4.6 Test CA-26.4: `PresupuestoTotal` no tiene setter (verificación por reflexión) y se recalcula al agregar un aporte.
- [x] 1.4.7 Test: el registro levanta `ProgramaDeBecaRegistrado`.
- [x] 1.4.8 Implementar `AgregarAporte` y test: suma al presupuesto (CA-29.2 coherente).
- [x] 1.4.9 Implementar `AumentarCupo` y tests: aumento válido; igual o menor se rechaza.
- [x] 1.4.10 Implementar `Modificar` para estado `EnConfiguracion` con validaciones repetidas y evento `ProgramaDeBecaModificado` (FA-5).
- [x] 1.4.11 Test FA-5b: en estado `Vigente` solo se permite agregar aportes y aumentar cupo.
- [x] 1.4.12 Implementar `AsignarCoordinador` y tests: cambia responsable, levanta `CoordinadorDeProgramaAsignado`; mismo coordinador no genera evento (FA-6).

### 1.5 Errores y eventos
- [x] 1.5.1 Definir `ProgramaErrors` con códigos estables (`NombreRepetido`, `SinAportes`, `PorcentajeInvalido`, `MontoFijoInvalido`, `DonanteInactivo`, `PeriodoInexistente`, `CoordinadorInvalido`, `AccesoDenegado`).
- [x] 1.5.2 Definir los tres eventos de dominio con actor, fecha/hora y datos relevantes.

**Salida de la fase:** cobertura de Dominio ≥ 90 %, sin referencias a infraestructura.

---

## Fase 2: Aplicación (Casos de uso, DTOs, Puertos y Mocks)

### 2.1 Puertos
- [x] 2.1.1 Definir `IProgramaRepository` (`AgregarAsync`, `ObtenerPorIdAsync`, `ExisteNombreAsync`).
- [x] 2.1.2 Definir `IPeriodoAcademicoReader`.
- [x] 2.1.3 Definir `IDonanteReader` (`ObtenerInactivosAsync`, `ObtenerActivosAsync`).
- [x] 2.1.4 Definir `IUsuarioReader` (`EsCoordinadorAsync`).
- [x] 2.1.5 Definir `IBitacora`, `INotificador`, `IUnitOfWork`, `IReloj`, `IUsuarioActual`.

### 2.2 DTOs y validación
- [x] 2.2.1 Crear `RegistrarProgramaCommand` y DTOs anidados (`CoberturaDto`, `AporteDto`); sin `presupuestoTotal` ni `estado`.
- [x] 2.2.2 Crear `ProgramaRegistradoDto` de salida.
- [x] 2.2.3 Crear `RegistrarProgramaValidator` (formato, obligatorios, longitudes, listado de aportes no vacío).
- [x] 2.2.4 Tests del validador: un test por campo de la tabla de restricciones (sección 4.2 del proposal).
- [x] 2.2.5 Test: el validador acumula todos los errores en una sola respuesta.

### 2.3 Handler de registro
- [x] 2.3.1 Implementar `RegistrarProgramaHandler`.
- [x] 2.3.2 Mock-test CA-26.1: camino feliz guarda el programa y devuelve el DTO con presupuesto 50.000.
- [x] 2.3.3 Mock-test CA-26.3 / FA-1: nombre repetido en el periodo → error, no se guarda.
- [x] 2.3.4 Mock-test FA-1b: mismo nombre en otro periodo → éxito.
- [x] 2.3.5 Mock-test FA-3: donante inactivo → error.
- [x] 2.3.6 Mock-test: periodo inexistente → error.
- [x] 2.3.7 Mock-test: usuario asignado sin rol Coordinador → error.
- [x] 2.3.8 Mock-test CA-26.5: se despacha la notificación al Coordinador.
- [x] 2.3.9 Mock-test: si falla el notificador, el registro sigue válido y se encola reintento.

### 2.4 Otros casos de uso
- [x] 2.4.1 Implementar `ModificarProgramaHandler` y tests (FA-5, FA-5b).
- [x] 2.4.2 Implementar `CambiarCoordinadorHandler` y tests (FA-6): el anterior pierde acceso, el nuevo es notificado.

### 2.5 Pipeline (Decorators)
- [x] 2.5.1 `AutorizacionBehavior`: exige rol Dirección y verificación en dos pasos (RN-12).
- [x] 2.5.2 Test CA-26.6: rol distinto de Dirección → acceso denegado, el handler no se ejecuta.
- [x] 2.5.3 Test RN-12: Dirección sin 2FA → acceso denegado.
- [x] 2.5.4 `ValidacionBehavior` con FluentValidation.
- [x] 2.5.5 `TransaccionBehavior`: confirma solo si todo tuvo éxito.
- [x] 2.5.6 Test RN-03: si falla bitácora o aportes, no se confirma nada (todo o nada).

### 2.6 Bitácora y eventos
- [x] 2.6.1 Manejadores de eventos: `ProgramaDeBecaRegistrado`, `ProgramaDeBecaModificado`, `CoordinadorDeProgramaAsignado` → `IBitacora`.
- [x] 2.6.2 Test: cada entrada incluye actor, fecha, hora y justificación.

### 2.7 Arquitectura
- [x] 2.7.1 Prueba de arquitectura: Dominio no depende de Aplicación ni Infraestructura; Aplicación no depende de Infraestructura.

**Salida de la fase:** cobertura de Aplicación ≥ 90 %, todos los puertos con dobles de prueba, sin base de datos real.

---

## Fase 3: Infraestructura, API y Verificación de Cobertura

### 3.1 Persistencia (EF Core)
- [x] 3.1.1 Configurar `ProgramaDeBeca` en `BecasDbContext` (Value Objects con `OwnsOne` / `HasConversion`; `Cobertura` con discriminador).
- [x] 3.1.2 Configurar `Aporte` (tabla propia, FK al programa, sin operaciones de actualización).
- [x] 3.1.3 Crear índice único `(PeriodoInicioId, NombreNormalizado)`.
- [x] 3.1.4 Generar la migración y revisarla. *(Al archivar: se usó `EnsureCreated` con SQLite; la migración a PostgreSQL queda como deuda técnica en la HU-29.)*
- [x] 3.1.5 Implementar `ProgramaRepository`.
- [x] 3.1.6 Implementar `IPeriodoAcademicoReader`, `IDonanteReader` e `IUsuarioReader`.
- [x] 3.1.7 Implementar `UnitOfWork` con transacción.
- [x] 3.1.8 Test de integración: guardar y recuperar un programa con sus aportes y cobertura.
- [x] 3.1.9 Test de integración: el índice único rechaza nombre duplicado en el mismo periodo, incluso en inserciones concurrentes.
- [x] 3.1.10 Test de integración: la transacción revierte programa, aportes y bitácora ante un fallo.

### 3.2 Bitácora y notificaciones
- [x] 3.2.1 Implementar `BitacoraWriter` (misma transacción que el agregado).
- [x] 3.2.2 Implementar el adaptador de notificación al Coordinador con reintento en segundo plano.
- [x] 3.2.3 Test de integración: la entrada de bitácora se persiste con actor, fecha, hora y justificación.

### 3.3 API
- [x] 3.3.1 `POST /api/programas` (201 con el DTO; 400 por validación; 403 por acceso; 409 por nombre repetido; 422 por regla de negocio).
- [x] 3.3.2 `PUT /api/programas/{id}` para modificar.
- [x] 3.3.3 `PUT /api/programas/{id}/coordinador` para cambiar responsable.
- [x] 3.3.4 Política de autorización `RequiereDireccion2FA`.
- [x] 3.3.5 Mapeo uniforme de `Result` a `ProblemDetails`.
- [x] 3.3.6 Test de API: rechaza el campo `presupuestoTotal` enviado por el cliente (CA-26.4).
- [x] 3.3.7 Test de API: Coordinador intenta registrar → 403 (CA-26.6).
- [x] 3.3.8 Test de API: flujo completo CA-26.1 de extremo a extremo.
- [x] 3.3.9 Documentar los endpoints en OpenAPI.

### 3.4 Verificación final
- [x] 3.4.1 Ejecutar la suite completa y medir cobertura (línea y rama).
- [x] 3.4.2 Confirmar cobertura ≥ 90 % en Dominio y Aplicación; configurar el umbral como puerta de CI. *(Al archivar: el repositorio no tiene CI; el umbral queda pendiente del equipo.)*
- [x] 3.4.3 Confirmar que cada CA-26.x y FA-x tiene al menos una prueba que lo referencia.
- [x] 3.4.4 Revisar que ningún DTO expone entidades de dominio.
- [x] 3.4.5 Revisar el spec técnico `specs/bitacora-auditoria.spec.md` contra la implementación.
- [x] 3.4.6 Marcar el cambio como listo para archivar en OpenSpec.

---

## Dependencias con otras HU

| HU | Relación |
|---|---|
| HU-29 | Provee donantes y registro de aportes posteriores; HU-26 consume `IDonanteReader`. |
| HU-27 | Continúa la configuración del programa (el Coordinador responsable). |
| HU-28 | Aprueba el programa; lo cambia a Vigente. |
| HU-33 / HU-34 | Reutilizan el agregado y `Cobertura.CalcularMonto`. |
