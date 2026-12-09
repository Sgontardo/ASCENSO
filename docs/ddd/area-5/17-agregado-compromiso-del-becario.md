# 17 · Agregado Compromiso del Becario

`CompromisoDelBecario` nace cuando la oferta aceptada lo exige. Se identifica por `compromisoId` y referencia la beca, el becario, la oferta y el programa. Conserva texto y plazo aplicados, estado y versiones de archivo. Cada versión conserva número, referencia, fecha, resultado, revisor y motivo cuando corresponde.

| Estado de origen | Comportamiento |
|---|---|
| Pendiente o Rechazado | El titular carga una versión válida, que pasa En revisión |
| En revisión | El Coordinador responsable, sin conflicto, aprueba o rechaza con motivo |
| Aprobado | La aprobación es definitiva y coordina la activación local |
| Pendiente o Rechazado al vencer | El proceso registra un único aviso de vencimiento |

Las reglas corresponden a INV-COM-01 a INV-COM-07. Las versiones anteriores permanecen consultables. La beca con compromiso obligatorio se activa al aprobar y la beca con compromiso opcional se activa al otorgarse. Desembolsos recibe el estado y la información de exigibilidad por los contratos de Gestión de la Beca. Ver [Beca](06-agregado-beca.md) y [eventos](10-eventos-de-dominio.md).
