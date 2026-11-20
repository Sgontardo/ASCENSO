# 10 · Agregado `ReporteDeImpacto` (y reportes institucionales)

**BC:** Reportería e Indicadores · **RF:** RF-33, RF-34 · **HU:** HU-68, HU-69
**Propósito:** que un donante reciba en minutos cómo se usó su aporte y que la Dirección vea la gestión global, sin exponer datos sensibles y sin frenar la operación diaria.

## 1. Agregado `ReporteDeImpacto`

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

```mermaid
stateDiagram-v2
    [*] --> Generado: Generar
    Generado --> Enviado: MarcarEnviado
    Generado --> GeneradoSinEnvio: MarcarSinEnvio (donante sin correo válido)
```

**Invariantes:**

- **I-RI1** Ningún reporte contiene ingreso familiar, composición familiar ni identificación de ningún becario. (CA-68.2)
- **I-RI2** La sección individual contiene **exactamente** a los becarios con consentimiento que aplica a la fecha de corte. (CA-68.3)
- **I-RI3** Un grupo (carrera o universidad) con menos becarios que el umbral (5 por defecto) se suma en "Otras". (CA-68.4) Si "Otras" también queda por debajo del umbral, se suma al grupo más pequeño restante (supresión complementaria).
- **I-RI4** Un reporte generado no se modifica; si se necesita otro, se genera uno nuevo.
- **I-RI5** Sin aportes ni becarios en el periodo no se genera reporte. (HU-68 FA-3)
- **I-RI6** Si el donante no tiene correo válido, el reporte queda `GeneradoSinEnvio` y se puede descargar. (HU-68 FA-4)

**Servicio de dominio `PoliticaDeAnonimizacion`:** aplica I-RI1 e I-RI3 sobre cualquier conjunto agregado. La usan el reporte de impacto, el consolidado institucional exportado y la exportación para auditoría.

## 2. Agregado `ProgramacionDeReporteDeImpacto`

`DonanteId`, `Programas`, `Disparador` (al cierre de cada periodo = evento `PeriodoActualCambiado` del Área 7), `Activa`. Invariante: una sola programación activa por donante y conjunto de programas. Al dispararse genera el reporte en segundo plano **con las mismas reglas** (HU-68 FA-5).

## 3. Agregado `ExportacionDeReporte`

Para exportaciones del consolidado institucional que tardan (HU-69 FA-1): `Solicitante`, `Filtros`, `Formato` (CSV, PDF), `Estado` (`EnProceso`, `Lista`, `Fallida`), `Archivo`. Al quedar `Lista` se notifica al solicitante y se registra `ReporteInstitucionalExportado`.

## 4. Proyecciones (modelos de lectura)

Todas se alimentan **solo** de eventos de integración (Áreas 1–5 y 7), guardan la `FechaDeActualizacion` y **nunca** se usan para decidir operaciones transaccionales (lección de la revisión del profesor sobre HU-22).

### 4.1 `ProyeccionInstitucional` (HU-69)

Hechos por `(periodo, programa, universidad, carrera)`:

| Medida | Cómo se actualiza |
|---|---|
| Postulaciones por estado | +1/−1 con cada cambio de estado de postulación (`PostulacionRecibida`, `PostulacionEnVerificacion`, `PostulacionEnEvaluacion`, `PostulacionNoElegible`, `PostulacionOtorgada`, `PostulacionRechazada`, `PostulacionRetirada`) |
| Becarios con beca Activa o Renovada | `BecaActivada`, `BecaRenovada`, `BecaSuspendida`, `BecaReactivada`, `BecaConcluida`, `BecaRevocada` |
| Presupuesto gestionado | `AporteRegistrado`, `AporteAjustado` (suma de aportes, RD-09) |
| Presupuesto desembolsado | `DesembolsoPagado` (+), `DesembolsoDevuelto` (−) |

### 4.2 `ProyeccionDeImpactoPorDonante` (HU-68)

Por `(donante, programa, periodo)`: aporte del donante, becarios del programa, distribución por universidad y carrera, promedio académico agregado (de `ReporteAcademicoRecibido`/certificado), renovaciones, conclusiones y revocaciones, comprometido y desembolsado del programa.

### 4.3 `ProyeccionDeIndicadores` (HU-80, Área 7)

Se implementa con la misma técnica y en el mismo almacén de lectura que las anteriores, pero su definición es del Área 7: ver [`area-7/11-modelo-de-lectura-panel-de-indicadores.md`](../area-7/11-modelo-de-lectura-panel-de-indicadores.md).

## 5. Reglas de acceso

| Vista / acción | Quién |
|---|---|
| Reporte de impacto | Dirección (permiso `GenerarReporteDeImpacto`) |
| Consolidado institucional | Solo Dirección; Coordinador y Administrador financiero reciben acceso denegado (CA-69.5) |

Consultas (sin comando ni bitácora): `ConsultarConsolidadoInstitucional(filtros)`.
