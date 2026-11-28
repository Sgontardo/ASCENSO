# Design: HU-30 Registrar una universidad aliada y su convenio

Ver `proposal.md` (Why) y `specs/programas-y-fondos/spec.md` (requisitos). Modelo de partida: `docs/ddd/area-3/08-agregado-universidad-aliada.md`, `12-value-objects.md` y `14-eventos-de-dominio.md`. Corre sobre el microservicio de Programas (PostgreSQL, JWT, outbox, Hangfire).

## Context

- **Hoy:**
  - La HU-27 obtiene las universidades de `UniversidadesElegiblesSimuladas`, registrado solo en Development.
  - El Área 1 (`ConveniosHttpAdapter`) llama a `api/convenios/universidades-vigentes` y `api/convenios/universidades/{id}/carreras`, rutas que no existen.
- **Ya disponibles:** `IPeriodoAcademicoReader` (simulado), el outbox con su traductor explícito, la bitácora por eventos y los behaviors de autorización y transacción.
- **El Área 4 ya resolvió el OTP** en su HU-41: dos pasos, puerto `IServicioOtp` y adaptador simulado mientras el Área 7 define su servicio.

## Decisions

### 1. Agregado `UniversidadAliada`

```csharp
public sealed class UniversidadAliada : AggregateRoot
{
    public Guid Id { get; }
    public NombreDeUniversidad Nombre { get; }
    public IdentificacionLegal Identificacion { get; }          // RIF; no cambia
    public ContactoDesignado Contacto { get; private set; }
    public DatosBancariosDeLaUniversidad DatosBancarios { get; private set; }
    public IntegracionAcademica? Integracion { get; private set; }
    public IReadOnlyList<Convenio> Convenios { get; }           // historial; uno solo Vigente
    public IReadOnlyList<CarreraDelConvenio> Carreras { get; }
    public IReadOnlyList<CostoDeMatriculaDeReferencia> Costos { get; }
    public int Version { get; private set; }                    // token de concurrencia

    public static Result<UniversidadAliada> Registrar(NuevaUniversidad datos, DateTimeOffset ahora);                    // → UniversidadAliadaRegistrada
    public Result RenovarConvenio(NuevoConvenio convenio, DateTimeOffset ahora);                                        // → ConvenioRenovado
    public Result AgregarCarrera(NombreDeCarrera nombre, CostoInicial costo, DateTimeOffset ahora);                    // → CarreraDelConvenioAgregada
    public Result RetirarCarrera(Guid carreraId, DateTimeOffset ahora);                                                 // → CarreraDelConvenioRetirada
    public Result VencerSiCorresponde(DateOnly hoy, DateTimeOffset ahora);                                             // → ConvenioVencido (idempotente)
    public Result CambiarDatosBancarios(DatosBancariosDeLaUniversidad nuevos, ComprobanteOtp otp, DateTimeOffset ahora); // → DatosBancariosDeLaUniversidadCambiados
    public bool EstaDisponibleEn(DateOnly fecha);               // convenio Vigente con la fecha dentro de su vigencia
    public IReadOnlyList<CarreraDelConvenio> CarrerasActivas { get; }
}
```

- **Convenio:** `ConvenioId`, `Resumen` (10 a 2.000 caracteres), `Documento` (`ReferenciaDeArchivo`), `VigenciaDelConvenio` y `RegistradoEn`. Estados oficiales: `Vigente` y `Vencido`.
- **Carrera del convenio:** `CarreraId`, `NombreDeCarrera`, `AgregadaEn` y `RetiradaEn?`.
- **Costo de matrícula de referencia:** `CarreraId`, `PeriodoAcademicoId`, `Monto` (`Dinero` > 0) y `RegistradoEn`. La HU-31 le agrega las correcciones.
- **`Version`** sube con cada cambio y es el token de concurrencia, igual que `VersionDeRevision` en el programa.

**Reglas implícitas** (no están escritas en la HU; se documentan en `docs/ddd/area-3/08`):
- **RI-30.1 · No se registra ni se renueva un convenio ya vencido** (fin anterior a hoy): `Convenio.YaVencido`. Registrarlo no tendría efecto útil.
- **RI-30.2 · Convenio con inicio futuro:** nace `Vigente`, pero la universidad no está disponible hasta su fecha de inicio. Por eso disponible significa Vigente y la fecha dentro de la vigencia, no solo el estado. Se evita inventar un tercer estado que el documento oficial no tiene.
- **RI-30.3 · Renovar con un convenio Vigente** lo pasa a `Vencido` en la misma operación: siempre hay uno solo Vigente (INV-UNI-07).
- **RI-30.4 · Nombre de carrera único** entre las carreras activas de la universidad, sin distinguir mayúsculas. Una carrera retirada puede volver a agregarse; entra como carrera nueva, con su costo.
- **RI-30.5 · Un costo por carrera y periodo** también en el registro inicial (INV-UNI-05).
- **RI-30.6 · No se retira la última carrera activa:** el convenio quedaría sin carreras (`Convenio.SinCarreras`, como en CA-30.3).

### 2. Value objects

| VO | Regla |
|---|---|
| `NombreDeUniversidad` | 3 a 200 caracteres, recortado. |
| `IdentificacionLegal` | RIF `[JG]` + 9 dígitos (las universidades públicas usan `G`). Con o sin guiones; se compara normalizada; índice único. |
| `ContactoDesignado` | Nombre (2 a 150), cargo (2 a 100), correo válido, teléfono de 7 a 15 dígitos. |
| `DatosBancariosDeLaUniversidad` | Banco (2 a 100), `TipoDeCuenta` (`Corriente`, `Ahorro`), número de cuenta de **20 dígitos**, titular (2 a 150). `Enmascarada` = `****` + últimos 4. |
| `VigenciaDelConvenio` | Inicio y fin (`DateOnly`), fin > inicio (`Convenio.FechasInvalidas`). `Contiene(fecha)`. |
| `IntegracionAcademica` | URL absoluta `http`/`https`, **sin usuario, contraseña ni parámetros con credenciales**; `FormatoDeNotas` (`Numerica`, `Alfabetica`); escala mínima y máxima si es numérica (mín < máx). |
| `ReferenciaDeArchivo` | Ruta, tipo MIME (`application/pdf`) y tamaño (1 byte a 10 MB). |
| `ComprobanteOtp` | Propósito, huella de la operación y momento de verificación. Solo lo crea `IServicioOtp`. |

### 3. Documento del convenio: puerto `IAlmacenDeDocumentos`

- **Puerto:** `GuardarAsync(contenido, nombre, mime)` devuelve una `ReferenciaDeArchivo`; `EliminarAsync(referencia)` la borra.
- **Adaptadores:**
  - `AlmacenFirebase`: Firebase Storage con `Google.Cloud.Storage.V1`. Lee `FIREBASE_STORAGE_BUCKET` y `FIREBASE_CREDENTIALS_PATH` del `.env`.
  - `AlmacenLocalSimulado`: carpeta temporal, solo en Development y pruebas. Fuera de desarrollo, sin la configuración de Firebase el servicio no arranca (D-A2-08).
- **Orden en el caso de uso:**
  1. Validar todo.
  2. Guardar el documento.
  3. Registrar el agregado.
  4. Si algo falla después de guardarlo (unicidad, concurrencia), borrarlo como compensación. Es el mismo criterio que D-A3-02 usa para la carta de oferta.
- **El documento debe ser PDF de verdad:** se exige la firma `%PDF` al inicio, además del tipo MIME (`Convenio.DocumentoInvalido`).

### 4. Datos bancarios cifrados

- Se guardan con AES-GCM mediante un convertidor de EF Core. La clave sale de `PROGRAMAS_CLAVE_CIFRADO` (Base64 de 32 bytes), sin valor por defecto en el código; si falta, el servicio no arranca. Las pruebas generan una clave al azar.
- **Nunca salen completos:** ni en eventos, ni en bitácora, ni en logs, ni en las respuestas. Siempre van como `****` + últimos 4. El detalle de la universidad muestra banco, tipo de cuenta, número enmascarado y titular.

### 5. Cambio de datos bancarios con OTP (igual que la HU-41 del Área 4)

- **Paso 1** (`SolicitarCambioDeDatosBancarios`):
  - Valida los datos nuevos.
  - Calcula la huella SHA-256 de `universidadId + datos nuevos`.
  - Pide `IServicioOtp.EmitirAsync(actorId, "CambiarDatosBancariosDeLaUniversidad", huella)`.
  - Responde `202` con el vencimiento del código.
- **Paso 2** (`ConfirmarCambioDeDatosBancarios`):
  - Recibe los datos y el código.
  - Valida con `IServicioOtp.ValidarAsync` (misma huella: si los datos cambian, el código no sirve).
  - Si devuelve un `ComprobanteOtp`, llama al agregado.
- **Errores:** `Otp.Incorrecto`, `Otp.Vencido`, `Otp.IntentosAgotados` y `Otp.YaUsado`, iguales a los del Área 4.
- **Adaptador:** `ServicioOtpSimulado` (vigencia 5 minutos, 3 intentos, uso único; en Development escribe el código en el log), hasta que el Área 7 publique su API. Fuera de desarrollo, sin adaptador real el servicio no arranca (D-A2-08).

### 6. Vencimiento diario

- **Trabajo de Hangfire `VencerConveniosCumplidos`:** corre todos los días a las 00:05 hora de Caracas (`America/Caracas`, o `Venezuela Standard Time` en Windows).
  - Busca las universidades con convenio Vigente y fecha de fin anterior a hoy.
  - Llama a `VencerSiCorresponde` una por una, en una transacción por universidad.
  - Si se interrumpe, la siguiente corrida retoma las que siguen Vigentes.
- **`ConvenioVencido`** lleva los `ProgramaIds` de los programas cuya configuración incluye la universidad. Los obtiene el puerto `IProgramasQueUsanUniversidad`, que lee la configuración guardada en JSON. Con ese dato, el Área 6 notifica a la Dirección y a los Coordinadores (paso 8 de la HU).
- **Las becas vigentes no cambian** (FA-5): el evento solo informa.
- **CA-30.4 no depende de la hora del proceso:** las lecturas filtran por `EstaDisponibleEn(hoy)`, así que la universidad desaparece desde el día siguiente al fin aunque el trabajo todavía no haya corrido.

### 7. Lectura para la HU-27 y para el Área 1 (CQRS)

- **`IUniversidadesElegiblesReader` (HU-27):** pasa a tener una implementación real, `UniversidadesAliadasReader`, en todos los entornos; se retira `UniversidadesElegiblesSimuladas`. Devuelve las universidades disponibles hoy con sus carreras activas.
- **Rutas para el Área 1:** se exponen con las respuestas exactas que espera su adaptador.
  - `GET /api/programas/convenios/universidades-vigentes` → `[{ id, nombre, estadoConvenio }]`, solo las disponibles.
  - `GET /api/programas/convenios/universidades/{id}/carreras` → `[{ id, nombre }]` con las carreras activas; `404` si la universidad no existe o no está disponible.
  - Política `ConveniosParaIntegracion`: rol `Integracion`, o Dirección o Coordinador con 2FA.

### 8. Integración académica y Mock API de Postman

La HU-30 **registra** la integración académica: dónde está la API de la universidad y cómo vienen sus notas. **Consumirla** y adaptar las respuestas heterogéneas de cada universidad a un modelo común (Adapter + Strategy/Factory, un adaptador por universidad, contra la Mock API de Postman) es del Área 5: lo dice la nota de la HU, porque son los reportes académicos del becario. Aquí no se llama a la API. El `FormatoDeNotas` registrado es la clave con la que el Área 5 elegirá su adaptador.

### 9. API y errores

Todas las rutas de escritura exigen Dirección con 2FA (`RequiereDireccion2FA`).

| Ruta | Respuestas |
|---|---|
| `POST /api/programas/universidades` (multipart: `datos` en JSON + `documento` PDF) | 201, 400, 403, 409, 422 |
| `GET /api/programas/universidades?buscar=` | 200 (identificación completa, cuenta enmascarada) |
| `GET /api/programas/universidades/{id}` | 200, 404 |
| `POST /api/programas/universidades/{id}/convenios` (multipart, renovar) | 201, 400, 404, 409, 422 |
| `POST /api/programas/universidades/{id}/carreras` | 201, 400, 404, 409, 422 |
| `POST /api/programas/universidades/{id}/carreras/{carreraId}/retiro` | 204, 404, 409, 422 |
| `POST /api/programas/universidades/{id}/datos-bancarios/solicitud` | 202, 400, 404 |
| `PUT /api/programas/universidades/{id}/datos-bancarios` (datos + código) | 204, 400, 404, 409, 422 |

| Código | HTTP |
|---|---|
| Formatos de VO (`Universidad.*Invalido`, `Convenio.FechasInvalidas`, `Convenio.DocumentoInvalido`, `Costo.MontoInvalido`, `Validacion.Error`) | 400 |
| `Universidad.NoEncontrada` | 404 |
| `Universidad.IdentificacionDuplicada` (con `universidadExistenteId`, FA-1), `Concurrencia.Conflicto` | 409 |
| `Convenio.SinCarreras`, `Convenio.YaVencido`, `Carrera.Repetida`, `Carrera.NoEncontrada`, `Costo.YaRegistrado`, `Programa.PeriodoInexistente`, `Otp.*` | 422 |

### 10. Eventos, bitácora y outbox

Los seis eventos se publican por MediatR y producen bitácora y mensaje de outbox, con su traducción explícita en `TraductorDeEventosDeIntegracion`. La prueba que exige traducción para todo evento del dominio obliga a definirla.

| Evento | Contenido de integración |
|---|---|
| `UniversidadAliadaRegistrada` | universidadId, nombre, convenioId, inicio, fin, carreras `[{carreraId, nombre}]` |
| `ConvenioRenovado` | universidadId, convenioId, convenioAnteriorId, inicio, fin |
| `ConvenioVencido` | universidadId, convenioId, fin, programaIds |
| `CarreraDelConvenioAgregada` / `CarreraDelConvenioRetirada` | universidadId, carreraId, nombre |
| `DatosBancariosDeLaUniversidadCambiados` | universidadId, banco, cuentaEnmascarada |

Nunca llevan el contacto designado (correo, teléfono) ni el número de cuenta completo.

### 11. Persistencia

- **Tablas** en el esquema `programas`: `universidades_aliadas`, `convenios`, `carreras_del_convenio` y `costos_de_matricula`.
- **Índice único** `ix_universidades_aliadas_identificacion_normalizada`. `UnitOfWork` traduce la violación (23505) en `IdentificacionDuplicadaDeUniversidadException`, y `TransaccionBehavior` la convierte en 409, igual que con los donantes.
- **Concurrencia:** `Version` es el token de concurrencia.
- **Datos bancarios:** columnas cifradas.
- **Migración:** `Hu30UniversidadAliada`.

### 12. Ajustes surgidos al implementar

- **Rol de servicio sin 2FA:** se agrega el tipo de usuario `Integracion` (cuenta de servicio de otra área, *client credentials*). `AutorizacionBehavior` no le exige segundo factor, porque no hay una persona detrás; solo lo admiten las consultas de convenios para el Área 1.
- **Compensaciones:** el puerto `ICompensaciones` (scoped) guarda acciones que deshacen efectos fuera de la base. `TransaccionBehavior` las ejecuta al revertir (resultado fallido o excepción) y las descarta al confirmar. El caso de uso registra el borrado del PDF solo después de que el agregado acepta el registro; si el agregado lo rechaza, borra el documento en el momento.
- **Duplicado con su error:** `IdentificacionDuplicadaException` lleva el error de dominio (`Universidad.IdentificacionDuplicada` o el de donantes), para que `TransaccionBehavior` devuelva el correcto en cada caso.
- **Firebase:** el adaptador usa `Google.Cloud.Storage.V1` con `GoogleCredential.FromFile(FIREBASE_CREDENTIALS_PATH)`. Se registra solo si `FIREBASE_STORAGE_BUCKET` está configurado; en desarrollo y pruebas se usa el almacén local (carpeta `Almacen:CarpetaLocal`).

## Risks / Trade-offs

- **Firebase real sin credenciales en el equipo:** las pruebas usan el almacén simulado. El adaptador de Firebase se prueba a mano con un proyecto de prueba, cuyas credenciales quedan fuera del repo.
- **OTP simulado:** la seguridad real del cambio bancario depende de la API del Área 7. El contrato queda aislado en `IServicioOtp`, igual que en el Área 4, y cambiarlo no toca el dominio.
- **Programas que usan la universidad:** se leen recorriendo la configuración en JSON. Para el volumen del proyecto es suficiente; con muchos programas convendría una tabla de lectura.
- **Cambio de la HU-27:** al retirar el catálogo simulado, sus pruebas de API deben registrar universidades reales. Se hace con un ayudante en `ApiDePrueba`, como con los donantes en la HU-29.

## Open Questions

- **Área 1:** confirmar el cambio de `AREA3_PROGRAMAS_URL` a la base con prefijo y las rutas relativas `convenios/...`.
- **Área 7:** contrato de su servicio de OTP (el mismo que espera el Área 4).
- **Área 6:** que las notificaciones de `ConvenioVencido` usen `programaIds` para encontrar a los Coordinadores.
- **Firebase:** proyecto y bucket de la Fundación para los documentos (RN-13).
