# Tasks: HU-02 Verificar el no doble beneficio al iniciar una postulación

Referencias:
- `design.md` (decisiones 1 a 4).
- `docs/ddd/area-1/10-consulta-de-becas-vigentes.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor).

## 1. Modelo de dominio documentado

- [ ] 1.1 Actualizar `10-consulta-de-becas-vigentes.md` con el orden B antes que A, la Regla B independiente del periodo y la falla cerrada (RD-106 a RD-108).
- [ ] 1.2 Actualizar `16-trazabilidad-reglas.md` con RN-01, RD-05 y RD-106 a RD-108.

## 2. Dominio

- [ ] 2.1 Escribir las pruebas de `PoliticaDobleBeneficio` y verificar que fallan:
  - CA-02.1 sin becas; CA-02.5 Concluida y Revocada; CA-02.6 Suspendida;
  - CA-02.2 Regla A; otro periodo no bloquea por A;
  - CA-02.3 acumulación con beca indicada; CA-02.4 y RD-106 Regla B;
  - RD-108 ambas reglas informan B.
- [ ] 2.2 Implementar la política. Verificar que pasan.

## 3. Aplicación

- [ ] 3.1 Escribir las pruebas de `VerificadorDeDobleBeneficio` con dobles de `IHistorialDeBecas` e `IProgramas`: bloqueo con bitácora, permitido sin bitácora, puerto caído (RD-107). Verificar que fallan.
- [ ] 3.2 Implementar el servicio y la consulta `VerificarElegibilidadParaPostular`. Verificar que pasan.

## 4. Infraestructura

- [ ] 4.1 Adaptadores HTTP y simulados de `IHistorialDeBecas` (Áreas 5 y 3) e `IProgramas` (Área 3), con tiempo de espera de 3 s.
- [ ] 4.2 Prueba de integración: el bloqueo queda en la bitácora con postulante, programa, ciclo, beca y regla.

## 5. API y autorización

- [ ] 5.1 Endpoint `GET /ciclos/{cicloId}/verificacion-doble-beneficio` con la política `Postulante`.
- [ ] 5.2 Pruebas de API: 200, 422 con el mensaje de la HU y 503.

## 6. Verificación de la HU

- [ ] 6.1 Verificar que cada escenario del spec (CA-02.1 a CA-02.6, FA-1 a FA-3, RD-106 a RD-108) tiene al menos una prueba.
- [ ] 6.2 Ejecutar `dotnet test src/Postulaciones/Ascenso.Postulaciones.sln`.
- [ ] 6.3 Ejecutar `openspec validate hu02-verificar-no-doble-beneficio --strict`.

- [ ] Acordar los estados y la simultaneidad con las Áreas 3 y 5 y agregar un escenario de coberturas completas sin vigencia concurrente.

## Workflow follow-up

- [ ] Abrir el PR de `feature/hu02-verificar-no-doble-beneficio` hacia `develop`; el merge lo hace Sergio.
- [ ] Tras el merge, archivar con `openspec archive hu02-verificar-no-doble-beneficio --yes`.
