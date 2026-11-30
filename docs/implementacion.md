# Decisiones de implementación

## Fuentes y alcance

Se revisaron completos AGENT.md, RF.md y RNF.md. El alcance comprende RF-01 a
RF-05: consultar, detallar, cancelar y crear reservas, y registrar vehículos.
Las referencias a registros previamente existentes se interpretan como datos
iniciales compatibles con RF-04/RF-05. Los requisitos se conservan íntegros.

Se reutilizan `RentCar.Api`, `RentCar.Tests` y `RentCar.slnx`, con controladores,
DTO, entidades, un DbContext y SQLite. .NET 10, paquetes Microsoft 10.0.13,
Swagger UI 10.3.1 y xUnit 2.9.3. No se requiere infraestructura adicional.

## Contratos y supuestos

- Todas las operaciones requieren identidad de cliente. El esquema de laboratorio
  usa `X-Lab-Client-Id`, valida existencia, entero positivo y valor único. Solo
  funciona en Laboratory/Testing con habilitación explícita. La autenticación
  real de producción queda pendiente de especificación.
- Listado y detalle filtran por el claim del propietario, usan `AsNoTracking`
  y DTO. Listado ordenado por ID. Reservas ajenas e inexistentes devuelven 404.
- Cancelación idempotente desde cualquier estado: RF-03 no restringe el estado
  previo. Un UPDATE filtra por propietario e ID y confirma antes del éxito.
- RF-04 exige vehículo registrado por `vehiculoId`, fechas válidas y fin no
  anterior al inicio. ID, propietario y estado Confirmada los asigna el servidor.
  Los campos extra no permiten modificar esos valores. Cada POST crea una reserva.
- RF-05 registra placa, marca, modelo, color, año y precio diario. Los límites se
  documentan en README y el DTO. La placa es única sin distinguir mayúsculas,
  normalizada a mayúsculas. Un índice único protege también escrituras concurrentes.
  Duplicados devuelven 409. El registro devuelve 201 con ID y datos normalizados.
- Se asume COP para el precio diario. SQLite guarda centavos enteros para evitar
  pérdida de precisión; el contrato usa decimal con hasta dos decimales.
- No hay reglas especificadas de disponibilidad, solapamientos, duración máxima
  ni fechas respecto al reloj. No se calculan pagos ni totales de alquiler.
- El registro requiere todos los datos; solo los vehículos históricos migrados
  admiten metadatos desconocidos en null.

## Esquema y migración conservadora

`InitialCreate` mantiene su historial. `20261129212113_AddVehicles` agrega la
tabla Vehiculos y la relación obligatoria `Reservas.VehiculoId`, con borrado
restringido e índice. Incluye diez autos de IDs 1–10 mediante `HasData`, con
placas LAB001–LAB010 y datos fijos definidos en `VehiculosIniciales`.

Antes de agregar la clave foránea, la migración:

1. Asocia las descripciones originales `Vehículo de prueba 01`–`10` a esos IDs.
2. Crea un vehículo histórico por cada descripción adicional distinta.
3. Asocia todas las reservas adicionales a esos vehículos.

Las descripciones históricas se preservan en `Reserva.Vehiculo`. Para los autos
adicionales, el texto original queda en Modelo y placa, marca, color, año y precio
permanecen null: no se inventan datos. La igualdad de descripciones es la única
información disponible para agrupar vehículos históricos; no identifica con
certeza vehículos físicos. IDs, propietarios, fechas y estados se conservan.

El seed de clientes/reservas solo agrega IDs iniciales ausentes, dentro de una
transacción; reserva N referencia auto N. Los autos se insertan una vez mediante
la migración. Reiniciar no duplica ni restablece registros modificados. Se
verifican migraciones pendientes y correspondencia del snapshot con el modelo.

## Docker y Swagger

Dockerfile multietapa: SDK oficial para restaurar/build/tests/publicar y runtime
ASP.NET para API, usuario `app`. Target final `api`; target `tests` devuelve el
código de `dotnet test`. Compose configura HTTP interno 8080, publica solo
127.0.0.1:8080 y monta el volumen en `/app/data`. Tests usa perfil test y tmpfs
aislado sin montar la base de API. No necesita API iniciada.

Swagger UI y sus recursos se sirven desde la aplicación en Laboratory/Testing.
OpenAPI describe cinco operaciones, cuerpos, estados y respuestas. Authorize
envía el encabezado de laboratorio. La documentación tiene acceso anónimo
explícito, mientras los controladores requieren autenticación.

## Pruebas y trazabilidad

| Requisito | Pruebas |
| --- | --- |
| RF-01/RF-02 | Listados, detalle completo, estados, lista vacía, aislamiento |
| RF-03/RNF-03 | Todos los estados, idempotencia, relectura y reinicio |
| RF-04 | Creación de ambos clientes, Location, vehículo existente, fechas, protección de campos |
| RF-05 | Registro, normalización, duplicados, campos inválidos, precio exacto y reinicio |
| RNF-01 | Cinco operaciones rechazan ausencia de identidad y esquema inválido/deshabilitado |
| RNF-02 | 100 consultas secuenciales por escenario con diez reservas |
| AGENT §4 | Diez autos completos, FK, seed idempotente, migración desde esquema anterior |
| AGENT §9 | Swagger HTML/JS/CSS, operaciones, respuestas y autenticación |

WebApplicationFactory utiliza archivos SQLite exclusivos, sin pooling; se
eliminan al finalizar. Los casos de reinicio reutilizan solo su archivo temporal.
MigrationTests crea primero el esquema anterior, inserta diez reservas iniciales
y dos históricas, y aplica la actualización: verifica textos, fechas, estados,
agrupación de históricos, ausencia de duplicados y `PRAGMA foreign_key_check`.

RNF-02 se mide en Release, sin paralelismo de xUnit. Cada escenario confirma diez
reservas, realiza dos consultas de calentamiento y mide 100 peticiones alternando
clientes. Stopwatch incluye pipeline HTTP de TestServer, autenticación, SQLite,
serialización y recepción; excluye arranque y calentamiento. Se exigen al menos
95 respuestas estrictamente menores de 500 ms. P95 es el valor ordenado número 95.
Esta métrica local en tmpfs no representa latencia de red ni capacidad productiva.
La API publicada se verifica por HTTP aparte.
