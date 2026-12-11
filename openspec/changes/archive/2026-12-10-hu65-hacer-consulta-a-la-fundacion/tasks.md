# Tasks: HU-65 Hacer una consulta a la Fundación

Referencias:
- `design.md` (decisiones 1 a 6).
- `docs/ddd/area-6/08-agregado-consulta.md` y `13-value-objects.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor). Depende del esqueleto de `Ascenso.Comunicaciones` de la HU-62.

## 1. Dominio

- [x] 1.1 Escribir las pruebas de `Asunto`, `Participante` y `ReferenciaDeExpediente` y verificar que fallan.
- [x] 1.2 Escribir las pruebas de `Consulta` y verificar que fallan:
  - CA-65.1: abrir → Abierta con el primer mensaje y `ConsultaAbierta`;
  - CA-65.3: escribir en Respondida → Abierta;
  - CA-65.4: escribir en Cerrada → error;
  - FA-2: cerrar → Cerrada y `ConsultaCerrada`;
  - FA-5: texto vacío o de solo espacios → error.
- [x] 1.3 Implementar el agregado y la entidad `Mensaje`. Verificar que pasan.

## 2. Aplicación

- [x] 2.1 Escribir las pruebas de `AbrirConsulta`, `EscribirEnConsulta` y `CerrarConsulta` y verificar que fallan: CA-65.5 (expediente ajeno), FA-4 (mismo `IdCliente` dos veces → un solo mensaje), aviso al Coordinador.
- [x] 2.2 Implementar los casos de uso y el puerto `IConsultaDeExpedientes`. Verificar que pasan.

## 3. Infraestructura y API

- [x] 3.1 Repositorio EF Core con índice único `(ConsultaId, IdCliente)` y migración `Hu65Hu66Consultas` (compartida con la HU-66).
- [x] 3.2 Adjuntos con validación de formato y tamaño, guardados en la base del servicio.
- [x] 3.3 Hub de SignalR y prueba de integración de CA-65.2.
- [x] 3.4 Endpoints del solicitante con autorización por expediente propio.

## 4. Cierre

- [x] 4.1 Verificar que cada escenario de `specs/consultas/spec.md` tiene al menos una prueba.
- [x] 4.2 Ejecutar `openspec validate hu65-hacer-consulta-a-la-fundacion --strict`.
