# 05 · BC-6.2 Reportería e Indicadores (modelo táctico)

**RF:** RF-33, RF-34, RF-40 · **HU:** HU-67, HU-68, HU-69, HU-80
**Propósito:** que un donante reciba en minutos cómo se usó su aporte, que la Dirección vea la gestión global y sus indicadores al instante, sin exponer datos sensibles y sin frenar la operación diaria.

Este contexto es casi todo **lado de lectura (CQRS)**. Tiene pocos agregados (lo que se decide aquí) y varias **proyecciones** (lo que se consulta aquí).

| Tipo | Elemento | HU |
|---|---|---|
| Agregado | `ConsentimientoDePresentacion` | HU-67 |
| Agregado | `ReporteDeImpacto` | HU-68 |
| Agregado | `ProgramacionDeReporteDeImpacto` | HU-68 FA-5 |
| Agregado | `ExportacionDeReporte` | HU-69 FA-1 (exportación en segundo plano) |
| Proyección | `ProyeccionInstitucional` | HU-69 |
| Proyección | `ProyeccionDeIndicadores` | HU-80 |
| Proyección | `ProyeccionDeImpactoPorDonante` | HU-68 |

---

## 1. Agregado `ConsentimientoDePresentacion`

**Raíz:** `ConsentimientoDePresentacion` · **Identidad:** `ConsentimientoId` · **Única por** `BecaId`.

| Atributo | Tipo | Notas |
|---|---|---|
| `BecaId` | `BecaId` | El consentimiento es por beca (HU-67 paso 4) |
| `BecarioId` | `PersonaId` | |
| `Estado` | `EstadoDeConsentimiento` | `Otorgado`, `Retirado`. Si no existe el agregado, **no hay consentimiento** |
| `DatosAutorizados` | conjunto de `DatoAutorizado` | `Nombre`, `Universidad`, `Carrera`, `Promedio`, `Testimonio` |
| `Testimonio` | `Testimonio?` (VO: hasta 1.000 caracteres) | Solo si `Testimonio` está autorizado |
| `Historial` | lista de `CambioDeConsentimiento` (VO: estado, datos, fecha y hora) | Nunca se borra |
| `VigenteDesde` / `RetiradoEn` | `DateTimeOffset` | |

**Comportamiento:** `Otorgar(datos, testimonio?, ahora)`, `Retirar(ahora)`, `CambiarDatosAutorizados(datos, ahora)` (equivale a un nuevo otorgamiento), `AplicaA(fechaDeCorteDelReporte, estadoDeLaBeca)` → bool.

**Invariantes:**

- **I-CO1** Sin otorgamiento explícito, el becario no aparece de forma individual. (CA-67.1)
- **I-CO2** `DatoAutorizado` **no tiene** valores para ingreso familiar, composición familiar ni identificación: es imposible autorizarlos. (CA-67.4, RN-22)
- **I-CO3** Solo el propio becario, con una beca vigente (RD-05), otorga o retira.
- **I-CO4** Un retiro aplica a todo reporte generado **después**; los ya enviados no cambian. (HU-67 FA-1, CA-67.3)
- **I-CO5** Si la beca está Concluida o Revocada, el consentimiento no aplica a reportes de periodos posteriores. (HU-67 FA-3)
- **I-CO6** Cada otorgamiento y retiro queda en el historial y en la bitácora con fecha y hora.

## 2. Agregado `ReporteDeImpacto`

**Raíz:** `ReporteDeImpacto` · **Identidad:** `ReporteDeImpactoId`

| Atributo | Tipo | Notas |
|---|---|---|
| `DonanteId` | `DonanteId` | |
| `Programas` | lista de `ProgramaId` | Uno o todos los que financia el donante |
| `Periodo` | `CodigoDePeriodo` | |
| `FechaDeCorte` | `DateTimeOffset` | Momento de los datos |
| `SeccionAgregada` | `ResumenDeImpacto` (VO) | Por programa: becarios, distribución por universidad y carrera (con "Otras"), aporte del donante vs. comprometido y desembolsado, promedio académico agregado, tasas de renovación, conclusión y revocación |
| `PerfilesIndividuales` | lista de `PerfilIndividual` (VO) | Solo becarios con consentimiento que aplica; solo datos autorizados |
| `Archivo` | `ReferenciaDeArchivo?` | PDF en Firebase |
| `Estado` | `EstadoDeReporte` | `Generado`, `Enviado`, `GeneradoSinEnvio` |
| `GeneradoPor` | `Actor` | Dirección o Sistema (programado) |
| `EnviadoA` | `Correo?` | Contacto registrado del donante |

**Comportamiento:** `Generar(datosDeProyeccion, consentimientos, politica)` (fábrica), `AdjuntarArchivo(ref)`, `MarcarEnviado(correo, ahora)`, `MarcarSinEnvio(motivo)`.

**Invariantes:**

- **I-RI1** Ningún reporte contiene ingreso familiar, composición familiar ni identificación de ningún becario. (CA-68.2)
- **I-RI2** La sección individual contiene **exactamente** a los becarios con consentimiento que aplica a la fecha de corte. (CA-68.3)
- **I-RI3** Un grupo (carrera o universidad) con menos becarios que el umbral (5 por defecto) se suma en "Otras". (CA-68.4) Si "Otras" también queda por debajo del umbral, se suma al grupo más pequeño restante (supresión complementaria).
- **I-RI4** Un reporte generado no se modifica; si se necesita otro, se genera uno nuevo.
- **I-RI5** Sin aportes ni becarios en el periodo no se genera reporte. (HU-68 FA-3)
- **I-RI6** Si el donante no tiene correo válido, el reporte queda `GeneradoSinEnvio` y se puede descargar. (HU-68 FA-4)

**Servicio de dominio `PoliticaDeAnonimizacion`:** aplica I-RI1 e I-RI3 sobre cualquier conjunto agregado. La usan el reporte de impacto, el consolidado institucional exportado y la exportación para auditoría.

## 3. Agregado `ProgramacionDeReporteDeImpacto`

`DonanteId`, `Programas`, `Disparador` (al cierre de cada periodo = evento `PeriodoActualCambiado`), `Activa`. Invariante: una sola programación activa por donante y conjunto de programas. Al dispararse genera el reporte en segundo plano **con las mismas reglas** (HU-68 FA-5).

## 4. Agregado `ExportacionDeReporte`

Para exportaciones del consolidado institucional que tardan (HU-69 FA-1): `Solicitante`, `Filtros`, `Formato` (CSV, PDF), `Estado` (`EnProceso`, `Lista`, `Fallida`), `Archivo`. Al quedar `Lista` se notifica al solicitante y se registra `ReporteInstitucionalExportado`.

## 5. Proyecciones (modelos de lectura)

Todas se alimentan **solo** de eventos de integración (Áreas 1–5 y 7), guardan la `FechaDeActualizacion` y **nunca** se usan para decidir operaciones transaccionales (lección de la revisión del profesor sobre HU-22).

### 5.1 `ProyeccionInstitucional` (HU-69)

Hechos por `(periodo, programa, universidad, carrera)`:

| Medida | Cómo se actualiza |
|---|---|
| Postulaciones por estado | +1/−1 con cada cambio de estado de postulación (`PostulacionRecibida`, `PostulacionEnVerificacion`, `PostulacionEnEvaluacion`, `PostulacionNoElegible`, `PostulacionOtorgada`, `PostulacionRechazada`, `PostulacionRetirada`) |
| Becarios con beca Activa o Renovada | `BecaActivada`, `BecaRenovada`, `BecaSuspendida`, `BecaReactivada`, `BecaConcluida`, `BecaRevocada` |
| Presupuesto gestionado | `AporteRegistrado`, `AporteAjustado` (suma de aportes, RD-09) |
| Presupuesto desembolsado | `DesembolsoPagado` (+), `DesembolsoDevuelto` (−) |

### 5.2 `ProyeccionDeIndicadores` (HU-80)

| Indicador | Definición |
|---|---|
| Postulantes activos por ciclo | Postulaciones en Recibida, En verificación o En evaluación, por ciclo |
| Tasa de aprobación | Otorgadas ÷ (Otorgada + Rechazada + No elegible). Si el divisor es 0, se muestra "Sin datos" |
| Presupuesto ejecutado vs. disponible | Por programa: desembolsado, comprometido (`PresupuestoReservado` − `PresupuestoLiberado` − desembolsado), disponible = total − comprometido − desembolsado |
| Becarios en riesgo | Becas en estado activo (Otorgada, Activa, Suspendida, Renovada — RD-15) con `PermanenciaIncumplida` vigente, `CompromisoNoEntregadoATiempo` o `ReporteAcademicoNoEntregado` sin resolver |

Cada evento que cambia un indicador publica `IndicadoresActualizados` (técnico) para empujar el cambio por tiempo real.

### 5.3 `ProyeccionDeImpactoPorDonante` (HU-68)

Por `(donante, programa, periodo)`: aporte del donante, becarios del programa, distribución por universidad y carrera, promedio académico agregado (de `ReporteAcademicoRecibido`/certificado), renovaciones, conclusiones y revocaciones, comprometido y desembolsado del programa.

## 6. Comandos

| Comando | Actor | Agregado | Eventos |
|---|---|---|---|
| `OtorgarConsentimiento(beca, datos, testimonio?)` | Becario | ConsentimientoDePresentacion | `ConsentimientoOtorgado` |
| `RetirarConsentimiento(beca)` | Becario | ConsentimientoDePresentacion | `ConsentimientoRetirado` |
| `GenerarReporteDeImpacto(donante, programas, periodo)` | Dirección | ReporteDeImpacto | `ReporteDeImpactoGenerado` |
| `EnviarReporteDeImpacto(reporte)` | Dirección | ReporteDeImpacto | `ReporteDeImpactoEnviado` |
| `ProgramarReporteDeImpacto(donante, programas)` | Dirección | ProgramacionDeReporteDeImpacto | `ReporteDeImpactoProgramado` |
| `ExportarConsolidadoInstitucional(filtros, formato)` | Dirección | ExportacionDeReporte | `ReporteInstitucionalExportado` |

Consultas (sin comando ni bitácora): `ConsultarConsolidadoInstitucional(filtros)`, `ConsultarPanelDeIndicadores(filtros)`, `VerDetalleDeIndicador(indicador, filtros)`.

## 7. Eventos consumidos

Ver `09-eventos-de-dominio-e-integracion.md` §3 (columna "Reportería").

## 8. Puertos de salida

| Puerto | Implementación prevista |
|---|---|
| `IConsentimientoRepository`, `IReporteDeImpactoRepository`, `IProgramacionRepository`, `IExportacionDeReporteRepository` | PostgreSQL, esquema `reporteria` |
| `IProyeccionStore` | Tablas de lectura en esquema `reporteria_lectura` (o réplica de lectura) |
| `IGeneradorDePdf` | Librería de PDF |
| `IAlmacenDeArchivos` | Firebase Storage |
| `IConsultaDeDonantes` (Cliente/Proveedor) | Área 3: donantes, programas que financia, correo del contacto |
| `INotificador` | Comunicaciones (envío del PDF al donante y avisos de exportación lista) |
| `IEmisorEnTiempoReal` | WebSocket (panel) |
| `IServicioDeAutorizacion` | Identidad y Acceso |
| `IBitacora` | Auditoría (Shared Kernel) |

## 9. Reglas de acceso de este contexto

| Vista / acción | Quién |
|---|---|
| Consentimiento | Solo el propio becario |
| Reporte de impacto | Dirección (permiso `generar reporte de impacto`) |
| Consolidado institucional | Solo Dirección; Coordinador y Administrador financiero reciben acceso denegado (CA-69.5) |
| Panel de indicadores | Permiso `ver panel de indicadores` (base: Dirección); el detalle muestra datos socioeconómicos solo con ese permiso (RD-25) |
