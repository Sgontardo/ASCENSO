# 05 – Resumen de agregados

| Agregado | Raíz | Internos | Invariantes clave |
|---|---|---|---|
| Postulante | `Postulante` | `Contacto`, `PerfilSocioeconomico`, `DatosAcademicos` | Campos mínimos; identificación única; universidad con convenio vigente y carrera elegible. |
| Ciclo de postulación | `CicloPostulacion` | `DocumentoRequerido`, `CriteriosAdicionales`, `VentanaCiclo` | apertura < cierre < subsanación; cupo ≤ disponible; ≥1 obligatorio; inmutable si Abierto o Cerrado. |
| Postulación | `Postulacion` | `DocumentoPostulacion` → `VersionDocumento`, `CopiaPerfil`, `CambioDeEstado` | Estados sin saltos; envío solo con obligatorios; retiro solo Recibida/En verificación. |

Además: dos **procesos programados** (cierre y vencimiento de subsanación), un **servicio de dominio de doble beneficio** y modelos de **lectura** (convocatorias abiertas, estado de postulación).

```mermaid
classDiagram
  Postulante "1" <-- "0..*" Postulacion : postulanteId
  CicloPostulacion "1" <-- "0..*" Postulacion : cicloId
  Postulacion *-- "0..*" DocumentoPostulacion
  DocumentoPostulacion *-- "1..*" VersionDocumento
  Postulacion *-- "1" CopiaPerfil
  CicloPostulacion *-- "1..*" DocumentoRequerido
```

## Criterios
- Referencias entre agregados solo por ID.
- Los documentos viven dentro de `Postulacion`: aprobar, rechazar, reemplazar y cambiar de estado deben ser consistentes en una sola transacción (RN-26, RN-15).
- Una transacción modifica un agregado; los procesos recorren las postulaciones una por una.
