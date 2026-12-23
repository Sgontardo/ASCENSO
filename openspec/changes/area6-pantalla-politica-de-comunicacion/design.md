## Decisions

- **Tres formularios independientes.** Cada valor tiene su propio endpoint y su propia vigencia (antelaciones desde mañana; comité y consultas de inmediato), así que se guardan por separado y cada uno dice cuándo rige.
- **Validación espejo del dominio.** Entre 1 y 5 valores, de 1 a 90 días o de 1 a 720 horas, sin repetidos; días sin respuesta de 1 a 30. El servidor sigue siendo la autoridad.
- **El alcance lo decide el servidor.** El selector lista los programas del catálogo; si el usuario no cubre el programa, el 403 se muestra como «No tiene permiso» y no se ofrecen los formularios.
