## Decisions

- **El actor se decide al publicar, no al consultar.** La bitácora es inalterable (HU-70), así que el registro debe nacer con el actor correcto. Resolverlo en Reportería al consultar exigiría llamar a Administración por cada fila.
- **Marcador en el dominio.** Que un evento sea "hecho de la persona" es una regla de negocio (quién actuó), no un detalle técnico. Se expresa con una interfaz de dominio sin dependencias.
- **Búsqueda con caché por transacción.** El nombre y el rol se leen de `usuario` o `cuenta` sin seguimiento, una vez por persona en cada `ConfirmarAsync`.
- **Rol "Desconocido".** Si la persona no está registrada en Administración, se usa ese rol y se conserva su id, así no se atribuye el hecho al servicio.
- **Orden.** Se mantiene el orden cronológico ascendente que exige la spec (CA-71.1).
