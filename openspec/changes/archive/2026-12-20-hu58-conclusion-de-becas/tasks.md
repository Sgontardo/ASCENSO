# Tasks: HU-58 Concluir las becas sin renovación o con la duración cumplida

Referencias: `design.md` y `docs/ddd/area-5/06`, `10`, `11`, `12`, `13`, `15`. Pruebas antes que el código (TDD).

## 1. Dominio

- [x] 1.1 Escribir las pruebas de `CausaDeConclusion` y de `Beca.Concluir` (Activa, Renovada, con solicitud Pendiente, Suspendida, con excepción autorizada, finales); implementar y verificar
- [x] 1.2 Escribir las pruebas de la marca "sin solicitud", de `AutorizarSolicitudTardia` y de la actualización de `Beca.SolicitarRenovacion` (HU-56) para aceptar solicitudes dentro de un plazo tardío autorizado; implementar y verificar

## 2. Aplicación

- [x] 2.1 Definir `IConsultaDeDesembolsosPendientes` (con adaptador simulado hasta acordar el contrato) y las consultas masivas en `IBecasQueries`
- [x] 2.2 Escribir las pruebas e implementar el proceso de cierre de ventana (CA-58.1) con avisos; verificar con NSubstitute e `IReloj`
- [x] 2.3 Escribir las pruebas e implementar el proceso de fin de periodo: CA-58.2 a CA-58.5, plazo de gracia, alerta de Suspendidas, idempotencia y reanudación
- [x] 2.4 Escribir las pruebas e implementar `AutorizarSolicitudTardia` (solo programas con excepción)

## 3. Infraestructura y API

- [x] 3.1 Crear la migración (marca, excepción, avance de procesos) y registrar los procesos en Hangfire; verificar con pruebas de integración la idempotencia por `(beca, periodo, día)` y la bitácora en la misma transacción
- [x] 3.2 Implementar el endpoint de la decisión 5 con la política `Coordinador` (2FA); verificar 401, 403 y escenarios de la excepción

## 4. Verificación de la HU

- [x] 4.1 Recorrer los escenarios de `specs/seguimiento/spec.md` y comprobar que cada uno tiene al menos una prueba; `dotnet test` en verde
- [x] 4.2 Ejecutar `openspec validate hu58-conclusion-de-becas --strict` y verificar que pasa

## Verificación de la frontera del servicio

- [x] Verificar los consumidores de `BecaConcluida` para cancelación y liberación, y el aplazamiento de la conclusión cuando no se pueda consultar el detalle financiero.

Se revisaron los consumidores de Programas y Desembolsos contra el contenido serializado en `ContratoConclusionTests`. `ProcesosDeConclusionTests` verifica concurrencia, aplazamiento, autorización, gracia, suspensión y recuperación del outbox con PostgreSQL y dobles. La comprobación extremo a extremo con consumidores desplegados queda pendiente antes de la conmutación, según D12, D14, D5 y 6A.

## Workflow follow-up

- Revisar el código y hacer el merge de `feature/hu58-conclusion-de-becas`.
- `openspec archive hu58-conclusion-de-becas`.
