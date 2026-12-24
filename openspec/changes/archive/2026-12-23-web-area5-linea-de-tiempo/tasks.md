## 1. Pruebas primero (TDD — fase roja)

- [x] 1.1 Ampliar `src/Web/src/features/seguimiento/__tests__/fuentes.test.ts` siguiendo patrón AAA y nombres de 3 segmentos (`Unidad_Escenario_ResultadoEsperado`), cubriendo `GET /api/seguimiento/mi-beca`, líneas de tiempo becario e institucional con filtros `tipo`/`periodo` y descarga autenticada de documentos vía `Blob`.
- [x] 1.2 Crear `src/Web/src/features/seguimiento/__tests__/lineaDeTiempo.test.tsx` (AAA, 3 segmentos) cubriendo hub de `Becario` (selector de múltiples becas y enlaces a Área 4/5), `EstadoVacio` para `Postulante` sin llamadas HTTP, filtros `tipo`/`periodo`, `proximoPaso`, alerta `vistaParcial: true`, visibilidad de `actor`/`justificacion`/`documentos` según respuesta del backend, descarga sin token en URL y guardia 2FA.
- [x] 1.3 Ejecutar `npm test` en `src/Web` y confirmar la fase roja esperada antes de implementar código de producción.

## 2. Adaptadores HTTP y simulado

- [x] 2.1 Ampliar `tipos.ts`, `fuenteDeSeguimiento.ts`, `fuenteHttp.ts` y `fuenteSimulada.ts` en `src/Web/src/features/seguimiento/` para `mi-beca`, líneas de tiempo y descarga autenticada de documentos de hitos.

## 3. Componente de línea de tiempo, hub `/seguimiento` y ruta institucional

- [x] 3.1 Crear `components/LineaDeTiempoDeBeca.tsx` y `components/HubMiSeguimiento.tsx` usando tokens de `globals.css` y componentes de `src/shared/ui/`.
- [x] 3.2 Reemplazar `src/Web/src/app/(portal)/seguimiento/page.tsx`, crear `src/Web/src/app/(portal)/seguimiento/becas/[becaId]/linea-de-tiempo/page.tsx` con `<GuardiaDeRuta>` y `requiereSegundoFactor`, y añadir el enlace correspondiente en `DetalleDeBecaSeguimiento.tsx`.

## 4. Verificación, trazabilidad y cierre OpenSpec

- [x] 4.1 Verificar propagación de `X-Correlation-Id`, ausencia de tokens en URLs de descarga y que `Postulante` no dispare llamadas `403` en `/seguimiento`.
- [x] 4.2 Ejecutar `npm test`, `npm run lint` y `npm run build` en `src/Web` y confirmar 0 errores.
- [x] 4.3 Validar `openspec validate web-area5-linea-de-tiempo --strict`, sincronizar el delta en `openspec/specs/web-frontend/spec.md` (conservando `## Purpose` y sin `## ADDED Requirements`), marcar checkboxes `[x]`, archivar el change y ejecutar `openspec validate --specs`.
