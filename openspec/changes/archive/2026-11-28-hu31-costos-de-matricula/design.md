# Design: HU-31 Actualizar el costo de matrícula de referencia por periodo

Ver `proposal.md` y `specs/programas-y-fondos/spec.md`. Modelo de partida: `docs/ddd/area-3/08-agregado-universidad-aliada.md` (métodos `RegistrarCostos`, `CorregirCosto`, `ObtenerCosto`; INV-UNI-04 a INV-UNI-06).

## Decisions

### 1. Métodos en `UniversidadAliada`

```csharp
public Result RegistrarCostos(Guid periodoId, IReadOnlyList<CostoNuevo> costos, Guid registradoPor, DateTimeOffset ahora); // → CostoDeMatriculaRegistrado
public Result CorregirCosto(Guid carreraId, Guid periodoId, Dinero nuevo, Justificacion justificacion,
                            bool yaSeUso, Guid registradoPor, DateTimeOffset ahora);                                      // → CostoDeMatriculaCorregido
public CostoDeMatriculaDeReferencia? ObtenerCosto(Guid carreraId, Guid periodoId);
```

- **`RegistrarCostos`** (todo o nada):
  - exige convenio Vigente (`Universidad.SinConvenioVigente`) y al menos un costo (`Costo.SinCostos`);
  - cada carrera debe ser una carrera activa de la universidad (`Carrera.NoEncontrada`), sin repetirse en la misma solicitud;
  - cada monto > 0 (`Costo.MontoInvalido`) y sin costo previo para esa carrera y periodo (`Costo.YaRegistrado`).
  - Los errores señalan la carrera en `Detalles` (`carreraId`), como pide FA-2 ("el sistema señala la carrera").
  - Si alguno falla, no se registra ninguno.
- **`CorregirCosto`:**
  - el costo debe existir (`Costo.NoEncontrado`);
  - si `yaSeUso`, se rechaza (`Costo.YaUsadoEnCalculos`, CA-31.4);
  - el monto nuevo > 0 y distinto del actual (`Costo.SinCambios`);
  - la justificación es obligatoria (5 a 1.000 caracteres, `Costo.JustificacionInvalida`).
  - Se cambia el monto y se agrega una `CorreccionDeCosto` (monto anterior, nuevo, justificación, `RegistradoPor`, `RegistradoEn`) al historial del costo.
- **El agregado no conoce las ofertas ni las renovaciones:** el dato `yaSeUso` lo trae la aplicación (decisión 2).
- **`Version` sube** con cada registro o corrección (token de concurrencia, igual que en la HU-30). Así, una corrección y un uso simultáneos sobre la misma universidad no se pisan.

**Reglas implícitas** (se documentan en `docs/ddd/area-3/08`):
- **RI-31.1 · Solo carreras activas reciben costos nuevos:** una carrera retirada no recibe postulaciones (HU-30 FA-4), así que no necesita tarifa para periodos futuros.
- **RI-31.2 · Una corrección debe cambiar el monto:** corregir al mismo valor no deja rastro útil.
- **RI-31.3 · Los costos se pueden registrar para cualquier periodo existente**, no solo para el siguiente. El documento no restringe el orden y la Dirección puede cargar varios periodos por adelantado.

### 2. Puerto `IUsoDeCostosDeMatricula` y tabla `usos_de_costos`

- **Puerto:** `SeUsoAsync(universidadId, carreraId, periodoId)` dice si el costo se usó en una oferta, una renovación o un desembolso (RD-10).
- **Implementación:** consulta la tabla `programas.usos_de_costos` (`universidad_id`, `carrera_id`, `periodo_academico_id`, `origen`, `origen_id`, `registrado_en`). La llenarán:
  - la HU-34, al emitir una oferta (en su misma transacción);
  - los manejadores de eventos de las Áreas 4 y 5 (renovación y desembolso), por el receptor `POST /internos/eventos`.
- Hoy la tabla está vacía y toda corrección está permitida. CA-31.4 se prueba con la tabla poblada (prueba de integración) y con el puerto falso (aplicación).
- **Consistencia:** la consulta corre en la misma transacción que la corrección. Además, cada oferta guardará una copia del costo aplicado (`CostoDeReferenciaAplicado`, HU-34), así que un cambio de costo nunca altera un monto ya calculado (CA-31.2), aunque la verificación llegara tarde.

### 3. Casos de uso y consultas

- **`RegistrarCostosDeMatriculaCommand(UniversidadId, PeriodoAcademicoId, Costos[{CarreraId, Monto}])`:** verifica que el periodo exista (`Programa.PeriodoInexistente`) y que la universidad exista; luego llama al agregado.
- **`CorregirCostoDeMatriculaCommand(UniversidadId, CarreraId, PeriodoAcademicoId, Monto, Justificacion)`:** consulta `IUsoDeCostosDeMatricula` y llama al agregado.
- **`HistorialDeCostosQuery(UniversidadId)`:** devuelve, por carrera (activas y retiradas), sus costos por periodo con sus correcciones.
- Autorización: escritura solo Dirección con 2FA; consulta Dirección o Coordinador con 2FA.

### 4. Eventos, bitácora y outbox

| Evento | Contenido de integración |
|---|---|
| `CostoDeMatriculaRegistrado` | universidadId, periodoAcademicoId, costos `[{carreraId, monto}]` |
| `CostoDeMatriculaCorregido` | universidadId, carreraId, periodoAcademicoId, montoAnterior, montoNuevo, justificacion |

Ambos van a la bitácora y al outbox en la misma transacción. Las correcciones guardan además la justificación (RN-03).

### 5. API y errores

| Ruta | Respuestas |
|---|---|
| `GET /api/programas/universidades/{id}/costos` | 200, 404 |
| `POST /api/programas/universidades/{id}/costos` | 201, 400, 404, 422 |
| `PUT /api/programas/universidades/{id}/costos/{carreraId}/{periodoId}` | 204, 400, 404, 409, 422 |

| Código | HTTP |
|---|---|
| `Costo.MontoInvalido`, `Costo.JustificacionInvalida`, `Costo.SinCostos`, `Validacion.Error` | 400 |
| `Universidad.NoEncontrada`, `Costo.NoEncontrado` | 404 |
| `Costo.YaUsadoEnCalculos`, `Concurrencia.Conflicto` | 409 |
| `Costo.YaRegistrado`, `Carrera.NoEncontrada`, `Universidad.SinConvenioVigente`, `Costo.SinCambios`, `Programa.PeriodoInexistente` | 422 |

Los errores que señalan carreras devuelven `carreras` (lista de `carreraId`) en el ProblemDetails.

### 6. Persistencia

- **Tabla `programas.correcciones_de_costo`:** `id`, `costo_id`, `monto_anterior`, `monto_nuevo`, `justificacion`, `registrado_por`, `registrado_en`.
- **Tabla `programas.usos_de_costos`**, con su índice por universidad, carrera y periodo.
- **Migración:** `Hu31CostosDeMatricula`.

## Risks / Trade-offs

- **El registro de usos todavía está vacío:** hasta la HU-34, toda corrección está permitida. Es correcto porque hoy no existen ofertas, y la tabla ya está lista para que la HU-34 la llene en su transacción.
- **Usos que llegan por eventos** (renovaciones y desembolsos de otras áreas): pueden llegar con retraso. La copia del costo en cada cálculo (CA-31.2) evita que una corrección tardía altere un monto ya calculado.
