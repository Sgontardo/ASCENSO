# 12 · Agregado `ExportacionParaAuditoria`

**BC:** Auditoría y Cumplimiento · **RF:** RF-36 · **HU:** HU-72
**Propósito:** que la Fundación pueda entregar a un auditor externo, en un solo paquete, la evidencia financiera y documental de un programa y periodo.

## 1. Estructura

| Atributo | Tipo | Notas |
|---|---|---|
| `Id` | `ExportacionId` | |
| `Solicitante` | `Actor` | Administrador financiero o Dirección |
| `Filtros` | `FiltrosDeAuditoria` (VO) | Programa (uno o todos) + periodo **o** rango de fechas (exactamente uno de los dos) |
| `Estado` | `EstadoDeExportacion` | `Solicitada`, `EnProceso`, `Generada`, `SinDatos`, `Fallida` |
| `Manifiesto` | `ManifiestoDeAuditoria` (VO) | Lista de contenidos y documentos incluidos; lista de documentos **faltantes** |
| `Archivo` | `ReferenciaDeArchivo?` | ZIP en Firebase |
| `EnlaceDeDescarga` | `EnlaceTemporal?` (VO: url, venceEn) | Vence a los 7 días (configurable) |

**Contenido del paquete:** resumen financiero (presupuesto total, comprometido, desembolsado, disponible) en CSV y PDF; lista de desembolsos (fecha, monto, destinatario enmascarado, referencia); aportes por donante; comprobantes de desembolso, cartas de otorgamiento, convenios con universidades, actas de ranking y casos límite del comité.

## 2. Comportamiento

`Solicitar(filtros, solicitante)`, `Iniciar()`, `Completar(manifiesto, archivo, enlace)`, `MarcarSinDatos()`, `Fallar(error)`, `RegenerarEnlace()` (crea una nueva exportación; la vieja queda con enlace vencido).

```mermaid
stateDiagram-v2
    [*] --> Solicitada: Solicitar
    Solicitada --> EnProceso: Iniciar
    EnProceso --> Generada: Completar
    EnProceso --> SinDatos: MarcarSinDatos
    EnProceso --> Fallida: Fallar
```

## 3. Invariantes

- **I-E1** Se genera en segundo plano; la solicitud responde de inmediato. (CA-72.2)
- **I-E2** Sin desembolsos ni aportes en los filtros: no se genera archivo y se informa el motivo. (CA-72.3)
- **I-E3** El paquete nunca contiene ingresos familiares, composición familiar ni números de cuenta completos. (CA-72.4)
- **I-E4** Un documento que no se puede recuperar no detiene el paquete: queda en la lista de faltantes y se avisa. (HU-72 FA-2)
- **I-E5** Toda exportación queda en la bitácora con quién, cuándo y filtros. (CA-72.5)

## 4. Comandos y eventos

| Comando | Actor | Eventos |
|---|---|---|
| `SolicitarExportacionParaAuditoria(filtros)` | Administrador financiero / Dirección | `ExportacionParaAuditoriaSolicitada` |
| `GenerarPaqueteDeAuditoria(id)` | Sistema (segundo plano) | `ExportacionParaAuditoriaGenerada`, `ExportacionParaAuditoriaSinDatos`, `DocumentoFaltanteEnExportacion` |
