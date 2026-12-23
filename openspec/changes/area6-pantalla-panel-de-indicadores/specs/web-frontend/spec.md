## ADDED Requirements

### Requirement: Panel de indicadores en tiempo real en el portal
El portal MUST ofrecer a la Dirección, en `/reporteria/indicadores`, los postulantes activos, la tasa de aprobación, el presupuesto ejecutado frente al disponible y los becarios en riesgo del periodo elegido, con el detalle de cada indicador, y MUST recalcularlos cuando Reportería avise por `/hubs/indicadores` que los datos cambiaron. (HU-80)

#### Scenario: Indicadores del periodo actual
- **GIVEN** la Dirección abre el panel
- **WHEN** carga sin filtros
- **THEN** ve los cuatro indicadores del periodo actual y la hora de los datos

#### Scenario: Actualización en vivo
- **GIVEN** el panel abierto
- **WHEN** llega `indicadoresActualizados`
- **THEN** el portal vuelve a pedir el panel con los mismos filtros y marca que se actualizó en vivo

#### Scenario: Sin permiso
- **GIVEN** un usuario sin el permiso `VerPanelDeIndicadores`
- **WHEN** abre el panel
- **THEN** ve que no tiene permiso y no se muestran indicadores
