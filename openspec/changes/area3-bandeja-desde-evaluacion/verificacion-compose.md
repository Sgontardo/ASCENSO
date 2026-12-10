# Verificación en Docker Compose

Se levantaron PostgreSQL, Keycloak, Postulaciones, Evaluación y Programas. Se prepararon un ranking preliminar y expedientes sintéticos. Se usó un catálogo de ciclo de prueba para la precondición de emitir el ranking. Los eventos se publicaron por los outbox y la bandeja se alimentó por los receptores autenticados.

| Comprobación | Resultado |
|---|---|
| Ciclo de prueba | `96c3778e-c72d-48af-8469-a06eb9fd7cf6` |
| Ranking emitido por API | Evaluación envió el identificador de la postulación. Programas consultó a Postulaciones con JWT y la agregó con origen `Ranking`. |
| Rechazo de la primera oferta | `341a2108-a7cf-4f79-b9fe-b8b977fc1ebd` liberó 1.200. |
| Propuesta de Evaluación | `ce654b6c-b232-4fea-a83c-9939f4ce1cc9`, de 900, pasó a `Propuesta` y entró en Programas con origen `ListaDeEspera`. |
| Emisión del reemplazo | La oferta `78e6e8be-d146-4119-87a7-9c987f51a69b` dejó al candidato de 900 en `Llamada`. El candidato de 1.350 siguió `EnEspera`. |
