# Verificación RF-01 a RF-05 y actualización de AGENT.md

**Fecha:** 29 de noviembre de 2026. Ejecución real mediante Docker Compose.

## Resultados

| Comprobación | Resultado |
| --- | --- |
| `docker compose --profile test config --quiet` | Código 0 |
| `docker compose --profile test run --build --rm tests` | Código 0; **97/97 pruebas aprobadas** |
| Compilación Release de ambos proyectos | **0 errores, 0 advertencias** |
| `docker compose up --build -d api` | Código 0, publicación y migración correctas |
| `docker compose restart api` | Código 0; persistencia verificada por HTTP |
| `docker compose ps` | API activa en 127.0.0.1:8080 |
| `docker compose exec -T api id` | uid=1654(app), gid=1654(app) |
| `git diff --check` | Sin errores |

Extracto de pruebas:

```text
RNF-02 listado: n=100; reservas=10; <500ms=100/100;
  p95=12.10ms; max=25.33ms; media=7.91ms.
RNF-02 detalle: n=100; reservas=10; <500ms=100/100;
  p95=12.02ms; max=22.82ms; media=6.86ms.
Test Run Successful.
Total tests: 97
     Passed: 97
 Total time: 25.0993 Seconds
```

Las pruebas usan WebApplicationFactory y SQLite real de archivo aislado en tmpfs.
Las métricas corresponden al pipeline local de TestServer; no son mediciones de
red ni de capacidad productiva. Metodología en `docs/implementacion.md`.

Evidencia local de esta ejecución:
`/tmp/opencode/rentcar-vehicles-tests.log` y
`/tmp/opencode/rentcar-vehicles-publish.log` (archivos temporales de sesión).

## Cobertura de la actualización

- Diez vehículos iniciales completos y relación de cada reserva inicial con su auto.
- RF-05: registro para ambos clientes, normalización, validación de 19 entradas
  inválidas, placa duplicada, índice case-insensitive y precio decimal exacto.
- Registro persistido tras reiniciar y uso de su ID para reservar.
- RF-04: contrato `vehiculoId`, rechazo de auto inexistente y del antiguo cuerpo
  basado solo en texto; fechas, propietario, Location y persistencia.
- SQLite rechaza relaciones inválidas y eliminación de vehículos referenciados.
- Migración desde InitialCreate con diez reservas iniciales canceladas y dos
  históricas adicionales: conserva textos, fechas y estados, agrupa el auto
  histórico y deja metadatos desconocidos en null. `foreign_key_check` sin errores.
- Dos migraciones aplicadas, ninguna pendiente y snapshot consistente.
- Cinco operaciones verificadas con identidad ausente, inválida o deshabilitada.
- Swagger: recursos HTML/JS/CSS, cinco operaciones, registro y respuestas HTTP.
- Regresión de consultas, cancelación idempotente, aislamiento y RNF-02/RNF-03.

## Verificación HTTP y conservación de datos

Antes de publicar se consultaron ambos clientes: había once reservas, incluidas
cancelaciones previas en IDs 1, 5 y 11. Después de migrar se verificaron IDs,
propietarios, textos, fechas y estados de las once reservas.

| Solicitud/comprobación | Resultado real |
| --- | --- |
| Swagger y OpenAPI | HTTP 200; RF-05 documentado |
| Reservas iniciales 1–10 | Conservadas y asociadas a vehículos 1–10 |
| Reserva histórica 11 | Texto y cancelación conservados; asociada al vehículo histórico 11 |
| Registrar sin identidad | 401 |
| Reservar vehículo inexistente | 400 |
| Registrar placa VRF005 | 201, vehículo ID 12, precio 150000.50 COP/día |
| Repetir placa como vrf005 | 409 |
| Reservar vehículo 12 como Ana | 201, reserva ID 12, Confirmada |
| Consultar reserva 12 como Luis | 404 |
| Cancelar reserva 12 como Ana | 200, Cancelada |
| Consultar después de reiniciar | Reserva 12 sigue Cancelada y referencia vehículo 12 |
| Repetir registro después de reiniciar | 409, placa persistida |
| Listar después de reiniciar | Ana: 7; Luis: 5; total: 12 reservas |

**Estado de entrega:** API y Swagger activos. El volumen original se conservó.
La reserva 12 creada para verificar RF-04/RF-05 queda cancelada; el vehículo 12
queda registrado. El seed en una base limpia sigue siendo de diez autos y diez
reservas. Tests no utiliza el volumen de API.

Los logs muestran la aplicación de AddVehicles y, al reiniciar, ninguna migración
pendiente. EF emitió su aviso de reconstrucción SQLite (`PRAGMA foreign_keys = 0`
fuera de transacción); la migración terminó correctamente. Una interrupción en
ese paso requeriría recuperación manual. También aparecieron avisos de
DataProtection sobre claves no persistidas/cifradas; el esquema de laboratorio
no utiliza cookies ni esas claves.

## Archivos creados y modificados

| Archivos | Actualización |
| --- | --- |
| `RentCar.Api/Models/Vehiculo.cs`, `Reserva.cs` | Entidad vehículo y referencia obligatoria |
| `RentCar.Api/Data/VehiculosIniciales.cs` | Diez autos deterministas con datos de arriendo |
| `RentCar.Api/Data/RentCarDbContext.cs`, `DatabaseInitializer.cs` | Índices, conversión a centavos, restricciones, relaciones y seed |
| `RentCar.Api/Migrations/20261129212113_AddVehicles.cs`, diseñador y snapshot | Esquema nuevo y migración conservadora de datos antiguos |
| `RentCar.Api/Contracts/` | DTO de registro, respuesta y creación de reserva por vehículo existente |
| `RentCar.Api/Controllers/VehiculosController.cs`, `ReservasController.cs` | RF-05 y actualización de RF-04/respuestas |
| `RentCar.Api/OpenApi/LaboratorySecurityTransformer.cs` | Descripción de reservas y vehículos |
| `RentCar.Tests/VehicleTests.cs`, `MigrationTests.cs` | Registro, validaciones, integridad, precio, reinicio y upgrade |
| `RentCar.Tests/CreationTests.cs`, `AuthenticationTests.cs`, `PersistenceTests.cs`, `ReservationTests.cs`, `SwaggerTests.cs` | Contrato actualizado y cobertura de la quinta operación |
| `README.md`, `RentCar.Api/RentCar.Api.http`, `docs/implementacion.md`, este informe | Uso, ejemplos, decisiones, supuestos y resultados actuales |

Se mantienen los ajustes de la entrega anterior en Program, configuración,
Compose y las referencias de pruebas. Dockerfile, solución y proyectos se
reutilizan. No se instalaron dependencias en el host ni se hicieron commits/pushes.

Los hashes de requisitos coinciden con los tomados antes de la actualización
(sus cambios previos del usuario se preservan):

```text
ec651e6b6db78d075da310a1224248c0f0c610067a4b96911ad4745326e316d9  AGENT.md
5732e13a7ef71ab10a82139e55df652e5b8bc9156e810caf54664f142738e64a  docs/requisitos/RF.md
fcccfbfc800bd176e8f2c20ac8ef6c4e44945b31bdf480057e5647c75ec20d50  docs/requisitos/RNF.md
```

## Supuestos pendientes de definición

Moneda COP y límites de campos son decisiones documentadas para el laboratorio.
Disponibilidad/solapamientos, autenticación de producción y reglas adicionales
de cancelación requieren especificación. Los metadatos históricos desconocidos
permanecen en null. No hay errores de compilación ni pruebas fallidas pendientes.
