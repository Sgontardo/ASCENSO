## 1. Contrato de Programas

- [x] 1.1 Exponer el POST con la forma esperada en la HU-20 y aplicar la política JWT de integración.
- [x] 1.2 Consultar el ciclo y sus postulaciones por HTTP. Reutilizar los cálculos de cupo, presupuesto y cobertura.

## 2. Verificación de Programas

- [x] 2.1 Verificar el JSON, la autorización, la rebaja por reservas y el monto estimado sobre PostgreSQL. `dotnet test src/Programas/Ascenso.Programas.sln --no-restore` pasó las 1.087 pruebas, incluidas 230 de integración.
