## 1. Regresiones

- [x] 1.1 Reproducir por HTTP la corrección de un costo ya usado en una oferta.
- [x] 1.2 Verificar cobertura fija y emisión rechazada.
- [x] 1.3 Verificar la carrera entre emisión y corrección sobre PostgreSQL.

## 2. Implementación

- [x] 2.1 Consultar ofertas y constancias de uso.
- [x] 2.2 Adquirir el bloqueo de la Universidad Aliada para calcular o corregir.

## 3. Verificación

- [x] 3.1 Ejecutar la solución de Programas y actualizar la trazabilidad de CA-31.4. Las coberturas total y parcial devolvían 204 antes de la corrección. Después del cambio, `dotnet test src/Programas/Ascenso.Programas.sln --no-restore` pasó 1072 casos, incluidos 217 de integración.
