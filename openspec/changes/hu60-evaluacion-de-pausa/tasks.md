# Tasks: HU-60 Evaluar la solicitud de pausa

Referencias: `design.md` y `docs/ddd/area-5/06`, `10`, `11`, `12`, `13`. Pruebas antes que el código (TDD).

## 1. Dominio

- [ ] 1.1 Escribir las pruebas de `AprobarPausa` y `RechazarPausa` (motivo obligatorio, solo Pendiente, beca Activa o Renovada); implementar y verificar
- [ ] 1.2 Escribir las pruebas de `AplicarPausa`: CA-60.1, CA-60.2, tipo pausa con revisión = fin, no concluye ni revoca (CA-60.3), beca cambiada (FA-3), una sola vez; implementar y verificar (reutiliza `Beca.Suspender` de HU-55)

## 2. Aplicación

- [ ] 2.1 Escribir las pruebas e implementar `AprobarPausa` (aplica de inmediato si el inicio es hoy) y `RechazarPausa` con NSubstitute (conflicto de interés, `IReloj`)
- [ ] 2.2 Escribir las pruebas e implementar el proceso diario de inicio de pausas (idempotente por `(solicitud, día)`)
- [ ] 2.3 Implementar la consulta de la bandeja (integrando `IConsultaDeDesembolsosPendientes` con degradación si Área 4 no responde) y la notificación al Becario

## 3. Infraestructura y API

- [ ] 3.1 Crear la migración (campo "aplicada") y registrar el proceso en Hangfire; verificar con pruebas de integración la bitácora en la misma transacción y la aplicación única
- [ ] 3.2 Implementar los endpoints de la decisión 4 con la política `Coordinador` (2FA); verificar de punta a punta CA-60.1 a CA-60.4

## 4. Verificación de la HU

- [ ] 4.1 Recorrer los escenarios de `specs/seguimiento/spec.md` y comprobar que cada uno tiene al menos una prueba; `dotnet test` en verde
- [ ] 4.2 Ejecutar `openspec validate hu60-evaluacion-de-pausa --strict` y verificar que pasa

## Verificación de la frontera del servicio

- [ ] Verificar el evento de suspensión hacia Desembolsos, la reactivación en Gestión de la Beca para CA-60.5 y la bandeja con detalle financiero temporalmente indisponible.

## Workflow follow-up

- Revisar el código y hacer el merge de `feature/hu60-evaluacion-de-pausa`.
- `openspec archive hu60-evaluacion-de-pausa`.
- Pendiente fuera de este change: CA-60.5 (regreso de la pausa) cuando exista la reactivación (HU-47).
