## 1. Regresiones

- [x] 1.1 Reproducir devoluciones parciales, fuera de orden y reentregadas. Las dos regresiones fallaron antes de la corrección.
- [x] 1.2 Verificar que la migración conserva el saldo previo en PostgreSQL, partiendo del esquema original de HU-39.

## 2. Implementación

- [x] 2.1 Actualizar el modelo de lectura y su migración.
- [x] 2.2 Proyectar los eventos de forma atómica y consultar el neto.

## 3. Verificación

- [x] 3.1 Ejecutar la solución completa y validar OpenSpec. `dotnet test src/Programas/Ascenso.Programas.sln --no-restore` pasó 1072 pruebas, incluidas 217 de integración. El delta pasó `openspec validate hu39-descontar-devoluciones-parciales --strict`.
