# Design: HU-40 Registrar los datos de pago del becario

## Context

Ver `proposal.md` (Why) y `specs/desembolsos/spec.md` (requisitos). Es la primera HU del Área 4: todavía no existe código del microservicio `Ascenso.Desembolsos` en `main`. El modelo de dominio ya está documentado en `docs/ddd/area-4/`; este diseño lo concreta para la HU-40:

- Agregado `DatosDePagoDelBecario`: `docs/ddd/area-4/07-agregado-datos-de-pago.md`.
- Términos y tablas: `02-lenguaje-ubicuo.md`. Value Objects: `08-value-objects.md`. Eventos: `10-eventos-de-dominio.md`. Casos de uso: `11-casos-de-uso.md`. Reglas y dónde se protegen: `13-trazabilidad-reglas.md`. Estructura y anti-patrones: `14-arquitectura-hexagonal-y-antipatrones.md`. Decisiones del área: `15-decisiones-y-supuestos.md`.

Restricciones:
- Los usuarios, los roles y la verificación en dos pasos los gestiona Keycloak (Área 7).
- El estado de la beca (Otorgada, Activa…) lo es dueño el microservicio Seguimiento (Área 5); aquí solo se consulta.
- La notificación al Administrador financiero la envía Comunicaciones (Área 6).
- La bitácora la escribe **este servicio** en su transacción; el Área 6 la consolida después (D-A2-03).
- Coherencia con las HU-14 (Área 2) y HU-26 (Área 3): MediatR, behaviors, FluentValidation y `Result<T>`/`Error`, con las decisiones D-A2-01, 02, 03, 05, 06 y 08 (`docs/ddd/area-2/18-decisiones-y-supuestos.md`).

## Goals / Non-Goals

**Goals:**
- Esqueleto hexagonal del microservicio `Ascenso.Desembolsos` (Domain, Application, Infrastructure, Api y pruebas), reutilizable por las HU-41 a HU-50.
- Agregado `DatosDePagoDelBecario` con sus invariantes probadas sin base de datos (TDD).
- Comandos y consultas de la HU-40 expuestos por la API, con autorización en cada endpoint.
- Número de cuenta cifrado en reposo y enmascarado en toda respuesta.
- Bitácora propia, de solo inserción, en la misma transacción que el cambio; publicación confiable de eventos por outbox.

**Non-Goals:**
- Pantallas de Next.js.
- La modificación de los datos de pago y el código de un solo uso (HU-41).
- El aviso "no necesita registrar datos propios" cuando todos los desembolsos van a la universidad aliada (HU-40 FA-4): depende del calendario y se implementa en la HU-42.
- Los datos bancarios de la universidad aliada (Área 3, HU-30).
- El envío real de notificaciones y la consolidación de la bitácora (Área 6).

## Decisions

### 1. Microservicio `Ascenso.Desembolsos` en capas hexagonales
```
src/Desembolsos/
├── Ascenso.Desembolsos.sln
├── Ascenso.Desembolsos.Domain/          (sin referencias a EF Core, MediatR ni ASP.NET)
├── Ascenso.Desembolsos.Application/     (MediatR, FluentValidation, puertos, DTOs)
├── Ascenso.Desembolsos.Infrastructure/  (EF Core + Npgsql, Hangfire, adaptadores)
├── Ascenso.Desembolsos.Api/             (controladores, JWT, composición)
└── tests/
    ├── Ascenso.Desembolsos.Domain.Tests/
    ├── Ascenso.Desembolsos.Application.Tests/
    ├── Ascenso.Desembolsos.Integration.Tests/
    └── Ascenso.Desembolsos.ArchitectureTests/
```
.NET 8 y las mismas librerías de pruebas que las otras áreas (xUnit, FluentAssertions, NSubstitute, NetArchTest, Testcontainers).
Los tipos base (`RaizDeAgregado`, `IEventoDeDominio`, `Result`, `Result<T>`, `Error`, ids tipados `BecarioId`, `BecaId`, `UsuarioId`) se crean en `Domain/Comun` con los nombres en español del DDD.
**Alternativa:** compartir solución y tipos base con otros servicios. Se descarta porque cada microservicio debe compilarse y desplegarse solo.

### 2. `DatosDePagoDelBecario` como agregado, con errores como `Result`
Un registro por becario, identificado por `BecarioId`. Fábrica `DatosDePagoDelBecario.Registrar(becarioId, DatosBancarios, confirmaTitularTercero, ahora)` → `Result<DatosDePagoDelBecario>`:
- `DatosBancarios.Crear(banco, tipoDeCuenta, numero, titular, ReglaDeCuenta)` valida que todo esté completo y que el número cumpla la longitud y el patrón del banco (`DatosDePago.DatosIncompletos`, `DatosDePago.FormatoDeCuentaInvalido`). Expone `Enmascarado()` y `UltimosCuatro()`.
- Si la identificación del titular difiere de la del becario y no hay confirmación, devuelve `DatosDePago.TitularTerceroSinConfirmar`.
- Si hay cambio, registra `DatosDePagoRegistrados(becarioId, ultimosCuatro, titularTerceroConfirmado)`.

**Invariantes:** un solo registro por becario (clave primaria `becario_id`; el segundo guardado produce `DatosDePago.YaRegistrados`); los datos son completos y con formato válido; el número completo nunca sale del agregado (solo `UltimosCuatro`).
**Patrones:** Aggregate, Factory Method, Value Object (`DatosBancarios`, `ReglaDeCuenta`, ids tipados), Domain Events, Result.

### 3. Formato de cuenta por banco como puerto configurable
`IReglasDeCuentaPorBanco.Obtener(banco)` devuelve la `ReglaDeCuenta` (longitud y patrón). El adaptador lee la tabla `reglas_de_cuenta_por_banco`, que se siembra desde configuración. El PRD no entrega esas reglas (decisión 6 del DDD); mientras no se definan, la tabla se llena con los bancos que indique la Fundación.
**Alternativa:** reglas fijas en el código. Se descarta porque cambian por banco y por periodo.

### 4. Casos de uso con MediatR y behaviors (AOP)
Comando `RegistrarDatosDePago` y consulta `ObtenerMisDatosDePago` (CQRS). Cadena de behaviors de los comandos, en orden:
1. `RegistroTecnicoBehavior`: log técnico estructurado con id de correlación, actor, comando, duración y resultado (sin el número de cuenta).
2. `ValidacionBehavior`: FluentValidation (campos obligatorios, longitud del titular) → `Error.Validacion`.
3. `TransaccionBehavior`: abre la transacción, ejecuta el handler y, si el `Result` es éxito, llama a `IUnidadDeTrabajo.ConfirmarAsync()` (decisión 7) y confirma; si es fallo o hay excepción, revierte.

El handler solo orquesta: 1) verifica con `IConsultaEstadoBeca` que la beca es del becario y está Otorgada o Activa; 2) obtiene la regla del banco; 3) llama al agregado; 4) guarda con `IDatosDePagoRepository`; 5) si el agregado devuelve `EsFallo`, lo propaga. No escribe la bitácora ni publica.

### 5. Estado de la beca como puerto hacia Seguimiento
`IConsultaEstadoBeca.Obtener(becaId)` devuelve `{ becarioId, estado }` o null. Adaptadores:
- `ConsultaEstadoBecaSeguimiento` (Infrastructure): HTTP hacia el microservicio Seguimiento; URL desde `SEGUIMIENTO_URL`.
- `ConsultaEstadoBecaSimulada`: solo en `Development` y en pruebas. En producción, si falta la configuración, el servicio no arranca (D-A2-08).
**Alternativa:** leer la réplica local `becas_para_pagos` alimentada por `BecaOtorgada` en lugar de hacer la consulta HTTP.
**Patrones:** Adapter / Anti-Corruption Layer.

### 6. Autorización por JWT de Keycloak
Se valida el JWT real de Keycloak (`AddJwtBearer`, con authority y audiencia desde `KEYCLOAK_*`). El esquema de prueba existe solo en `Integration.Tests` (D-A2-06). La política `Becario` exige el rol `Becario` y el claim `becarioId`; `IUsuarioActual` expone `BecarioId`, `Identificacion`, `Rol` y `Tiene2FA`. El Becario solo accede a lo suyo: el `becarioId` sale del token, nunca de la URL.

| Método y ruta (`/api/desembolsos`) | Caso de uso | Autorización |
|---|---|---|
| `POST /mi-beca/datos-de-pago` `{ becaId, banco, tipoDeCuenta, numeroDeCuenta, titular: { nombre, identificacion }, confirmaTitularTercero }` | comando `RegistrarDatosDePago` | `Becario` |
| `GET /mi-beca/datos-de-pago` | consulta `ObtenerMisDatosDePago` | `Becario` |

`ResultadoHttp` traduce `Error.Codigo` a HTTP:

| Código | HTTP |
|---|---|
| `*.AccesoDenegado` | `403` |
| `*.NoEncontrado` | `404` |
| `Concurrencia.Conflicto` y `DatosDePago.YaRegistrados` | `409` |
| `Validacion.*` | `400` |
| Resto de errores de negocio (p. ej. `DatosDePago.FormatoDeCuentaInvalido`, `DatosDePago.TitularTerceroSinConfirmar`) | `422` con `ProblemDetails` y el mensaje del error |

Todas las respuestas devuelven solo el DTO enmascarado (`•••• 1234`).

### 7. Persistencia, cifrado, bitácora y outbox
- **Base de datos:** PostgreSQL (Npgsql) con **migraciones** de EF Core, nunca `EnsureCreated` (D-A2-05). Esquema `desembolsos`: `datos_de_pago` (`becario_id` PK, `banco`, `tipo_de_cuenta`, `numero_cifrado`, `ultimos_cuatro`, `titular_nombre`, `titular_identificacion`, `titular_tercero_confirmado`, `registrado_en`), `reglas_de_cuenta_por_banco`, `bitacora`, `outbox` y `eventos_procesados`. Concurrencia optimista con `xmin`.
- **Cifrado:** `IProtectorDeDatos` (Application) con adaptador sobre ASP.NET Core Data Protection; el número se cifra al guardar y solo se descifra cuando un caso de uso autorizado lo pide (ninguno en esta HU). Las claves vienen de la configuración del entorno.
- **Bitácora y outbox:** `IUnidadDeTrabajo.ConfirmarAsync()` recoge los eventos pendientes de los agregados, escribe por cada uno una fila en `desembolsos.bitacora` (id, evento, actor y rol de `IUsuarioActual`, `becario_id`, datos del evento en JSON, fecha y hora UTC de `IReloj`, id de correlación) y un mensaje en `desembolsos.outbox`, y ejecuta `SaveChanges`. Si falla la bitácora, falla toda la transacción (RN-03, D-A2-03).
- **Bitácora inmutable:** un disparador rechaza `UPDATE` y `DELETE` sobre `bitacora`, y el usuario de la aplicación solo tiene `INSERT` y `SELECT`.
- **Despachador:** Hangfire recurrente publica los mensajes hacia Comunicaciones y Auditoría; entrega "al menos una vez" y los consumidores deduplican por id de evento.

## Risks / Trade-offs

- [El claim `becarioId` y el de `identificacion` dependen de cómo el Área 7 configure Keycloak] → constantes en un solo lugar (`ClaimsDeAscenso`), pendientes de confirmar con el Área 7 (ver `docs/ddd/area-7/19-decisiones-y-supuestos.md`, §3).
- [El contrato HTTP con Seguimiento aún no existe] → el puerto `IConsultaEstadoBeca` y el adaptador simulado aíslan la decisión; solo cambia el adaptador.
- [El transporte del outbox hacia el Área 6 no está definido] → el despachador usa un adaptador HTTP configurable y, en desarrollo, uno que solo registra en el log.
- [Las reglas de cuenta por banco no vienen del PRD] → tabla configurable; si falta el banco, el registro se rechaza con un mensaje claro.
- [El esqueleto de HU-40 es grande] → solo contiene lo que las HU-41 a HU-50 reutilizan; ninguna otra HU lo reescribe.

## Migration Plan

Es un servicio nuevo, sin datos previos.
- **Primera migración:** esquema `desembolsos`, `datos_de_pago`, `reglas_de_cuenta_por_banco`, `bitacora` (con el disparador de solo inserción), `outbox` y `eventos_procesados`.
- **Rollback:** revertir la migración (aún no hay dependencias externas).

## Open Questions

- Reglas de longitud y formato de cuenta por banco (Fundación).
- Si el Administrador financiero puede ver el número completo para ejecutar la transferencia: la HU-40 solo prohíbe verlo a Coordinadores y comité. Decisión pendiente; hoy ningún endpoint lo expone completo.
- Nombre del claim de identificación del becario y del `becarioId` en Keycloak (Área 7), y contrato HTTP con Seguimiento. No cambia el comportamiento, solo adaptadores y constantes.
- Contrato de `estado-para-pagos` con el Área 5: HU-40 necesita `becarioId` y estado exacto, no solo Habilitada/NoHabilitada.