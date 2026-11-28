# 17 – Arquitectura hexagonal y antipatrones

```
area1-postulacion/
├── domain/
│   ├── postulante/ ciclo/ postulacion/
│   ├── service/   (PoliticaDobleBeneficio, PoliticaCompletitudDocumental, ...)
│   └── event/
├── application/
│   ├── port/in/   (casos de uso CU-01..CU-15)
│   ├── port/out/  (repositorios y puertos externos)
│   ├── process/   (cierre de ciclo, vencimiento de subsanación)
│   └── query/     (ConvocatoriaAbiertaView, EstadoPostulacionView)
└── infrastructure/
    ├── adapter/in/  (REST, planificador)
    └── adapter/out/ (persistencia, Firebase, outbox, clientes Área 3/7)
```

| Puerto | Adaptador |
|---|---|
| Entrada: casos de uso | Controladores REST |
| Entrada: tiempo | Planificador (apertura, cierre, subsanación) |
| `AlmacenArchivos` | Firebase de la Fundación |
| `PublicadorEventos` | Outbox hacia notificaciones y bitácora |
| `ProgramaPort`, `ConvenioPort`, `BecasVigentesPort` | ACL hacia Área 3 |

Dependencias: `infrastructure → application → domain`.

## Antipatrones a evitar
| Antipatrón | Mitigación |
|---|---|
| Modelo anémico | Reglas en `Postulacion` y `CicloPostulacion`. |
| Cambiar estados con setters | Solo métodos de comportamiento. |
| Lógica de estados en el planificador | El planificador solo invoca casos de uso. |
| Validar la ventana con la hora del cliente | `RelojPort` en servidor. |
| Borrar versiones de documentos | Solo se agregan versiones. |
| Verificar promedio/ingreso por cuenta propia | No está en alcance; se publican como criterios. |
| Exponer datos socioeconómicos en DTOs generales | Proyecciones por rol. |
| Fugas de objetos Firebase o ORM al dominio | Mapeo en adaptadores. |
| Hacer más de un agregado por transacción | Eventos y procesos por postulación. |
