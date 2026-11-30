## 1. Regresiones

- [x] 1.1 Cubrir el aumento de cupo Vigente y el rechazo de disminuciones o cambios de otros datos.
- [x] 1.2 Cubrir el alta en la vista, la reasignación y la reparación de filas existentes.

## 2. Implementación

- [x] 2.1 Reconectar los eventos de programa con el proyector, bitácora y outbox transaccionales.
- [x] 2.2 Habilitar el aumento de cupo por el caso de uso existente y agregar la migración de datos.

## 3. Verificación

- [x] 3.1 Ejecutar pruebas y revisar la trazabilidad de RF-11, RF-12, RF-18 y RN-03. El caso de aumento de cupo falló antes del cambio. `dotnet test src/Programas/Ascenso.Programas.sln --no-restore` pasó los 1072 casos después del cambio, incluidos 215 de integración.
