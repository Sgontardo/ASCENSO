## ADDED Requirements

### Requirement: Hub de seguimiento del becario y selector de becas

La ruta `/seguimiento` MUST reemplazar el placeholder por un hub accesible a `Postulante` y `Becario`. Si es `Becario`, MUST cargar `GET /api/seguimiento/mi-beca`, permitir elegir beca y enlazar a reportes, permanencia, renovaciones, pausas y mis desembolsos; si solo es `Postulante`, MUST mostrar un `EstadoVacio` sin llamar a la API.

#### Scenario: Hub del becario con enlaces y selector

- **WHEN** un `Becario` con una o más becas abre `/seguimiento`
- **THEN** se muestra el resumen de la beca seleccionada (`estado`, `periodoActual`), el selector de becas (si hay varias) y los accesos directos a Área 4 y Área 5

#### Scenario: Vista informativa para Postulante sin beca

- **WHEN** un usuario con solo rol `Postulante` abre `/seguimiento`
- **THEN** se muestra un `EstadoVacio` informativo con enlaces a `/postulacion` y `/programas/mi-oferta`, sin invocar `/api/seguimiento/mi-beca`

### Requirement: Línea de tiempo de mi beca y descarga de documentos del becario (HU-61)

En `/seguimiento`, el componente `LineaDeTiempoDeBeca` MUST mostrar al `Becario` la cronología de la beca seleccionada con filtros por `tipo` y `periodo`, `proximoPaso` cuando exista, aviso si `vistaParcial` es verdadero y descarga autenticada de documentos vía `Blob`.

#### Scenario: Filtros y descarga autenticada de documentos

- **WHEN** el `Becario` filtra por `tipo` o `periodo` o descarga un documento de un hito
- **THEN** la UI consulta `/api/seguimiento/mi-beca/linea-de-tiempo` con los filtros y descarga el documento mediante `fetch` con `Authorization` sin exponer el token en la URL

### Requirement: Línea de tiempo institucional de beca con filtros y vista parcial (HU-61)

La ruta `/seguimiento/becas/[becaId]/linea-de-tiempo` MUST exigir 2FA a `Coordinador`, `Direccion` y `AdministradorFinanciero`, mostrar `actor` y `justificacion` cuando el backend los envíe, alertar ante `vistaParcial: true` y mostrar botones de descarga solo cuando `hito.documentos` no esté vacío.

#### Scenario: Consulta institucional y vista parcial

- **WHEN** un usuario autorizado con 2FA abre `/seguimiento/becas/[becaId]/linea-de-tiempo` y el backend responde `vistaParcial: true`
- **THEN** se muestra una `Alerta` con `aviso` sin ocultar los hitos locales, mostrando `actor`, `justificacion` y botones de descarga únicamente para los documentos devueltos
