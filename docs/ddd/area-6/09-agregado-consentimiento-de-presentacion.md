# 09 · Agregado `ConsentimientoDePresentacion`

**BC:** Reportería e Indicadores · **RF:** RF-33 · **HU:** HU-67
**Propósito:** que un becario aparezca de forma individual en el reporte a su donante solo si lo autorizó, y solo con los datos que eligió.

El contexto Reportería e Indicadores es casi todo **lado de lectura (CQRS)**. Tiene pocos agregados (lo que se decide aquí) y varias **proyecciones** (lo que se consulta aquí):

| Tipo | Elemento | HU | Documento |
|---|---|---|---|
| Agregado | `ConsentimientoDePresentacion` | HU-67 | este |
| Agregado | `ReporteDeImpacto` | HU-68 | [10](10-agregado-reporte-de-impacto.md) |
| Agregado | `ProgramacionDeReporteDeImpacto` | HU-68 FA-5 | [10](10-agregado-reporte-de-impacto.md) |
| Agregado | `ExportacionDeReporte` | HU-69 FA-1 | [10](10-agregado-reporte-de-impacto.md) |
| Proyección | `ProyeccionInstitucional` | HU-69 | [10](10-agregado-reporte-de-impacto.md) |
| Proyección | `ProyeccionDeImpactoPorDonante` | HU-68 | [10](10-agregado-reporte-de-impacto.md) |
| Proyección | `ProyeccionDeIndicadores` | HU-80 (Área 7) | [`area-7/11`](../area-7/11-modelo-de-lectura-panel-de-indicadores.md) |

---

## 1. Estructura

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

## 2. Comportamiento

| Método | Efecto | Evento |
|---|---|---|
| `Otorgar(datos, testimonio?, ahora)` | → `Otorgado` con los datos autorizados | `ConsentimientoOtorgado` |
| `Retirar(ahora)` | → `Retirado` | `ConsentimientoRetirado` |
| `CambiarDatosAutorizados(datos, ahora)` | Equivale a un nuevo otorgamiento | `ConsentimientoOtorgado` |
| `AplicaA(fechaDeCorteDelReporte, estadoDeLaBeca)` → bool | Dice si el consentimiento vale para un reporte | — |

```mermaid
stateDiagram-v2
    [*] --> Otorgado: Otorgar
    Otorgado --> Otorgado: CambiarDatosAutorizados
    Otorgado --> Retirado: Retirar
    Retirado --> Otorgado: Otorgar
```

## 3. Invariantes

- **I-CO1** Sin otorgamiento explícito, el becario no aparece de forma individual. (CA-67.1)
- **I-CO2** `DatoAutorizado` **no tiene** valores para ingreso familiar, composición familiar ni identificación: es imposible autorizarlos. (CA-67.4, RN-22)
- **I-CO3** Solo el propio becario, con una beca vigente (RD-05), otorga o retira.
- **I-CO4** Un retiro aplica a todo reporte generado **después**; los ya enviados no cambian. (HU-67 FA-1, CA-67.3)
- **I-CO5** Si la beca está Concluida o Revocada, el consentimiento no aplica a reportes de periodos posteriores. (HU-67 FA-3)
- **I-CO6** Cada otorgamiento y retiro queda en el historial y en la bitácora con fecha y hora.

## 4. Acceso

Solo el propio becario ve y cambia su consentimiento.
