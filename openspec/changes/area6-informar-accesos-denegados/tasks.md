## 1. Pruebas primero

- [x] 1.1 `AccesoDenegadoBehaviorTests` en Reportería y Comunicaciones: informa sin permiso, dato ajeno, nada en éxito u otro error, nada sin usuario y respuesta intacta si falla el registro.

## 2. Implementación

- [x] 2.1 Puerto y motivos en Application.
- [x] 2.2 `AccesoDenegadoBehavior`, registrado después de `RegistroTecnicoBehavior`.
- [x] 2.3 Adaptadores HTTP y de log, y DI junto a la autorización.

## 3. Verificación

- [x] 3.1 `dotnet test` de ambos servicios.
- [x] 3.2 Prueba real: un 403 de Reportería aparece como `AccesoDenegado` en la bitácora.
- [x] 3.3 `openspec validate area6-informar-accesos-denegados`.
