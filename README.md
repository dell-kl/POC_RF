# RentCar

API de consulta, creación y cancelación de reservas y registro de vehículos.
ASP.NET Core .NET 10, controladores, EF Core 10, SQLite, Swagger UI y xUnit.

## Ejecutar

El host solo necesita Docker Engine y Docker Compose v2. Desde la raíz:

```sh
docker compose --profile test config --quiet
docker compose up --build -d api
docker compose logs -f api

# Pruebas independientes de la API y de su volumen
docker compose --profile test run --build --rm tests

# Detener conservando los datos
docker compose down
```

La primera construcción requiere acceso a imágenes oficiales y NuGet.
Restauración, build, publicación y pruebas se realizan en contenedores.

**Swagger:** http://127.0.0.1:8080/swagger

Pulsa **Authorize**, introduce `1` (Ana) o `2` (Luis), selecciona una operación,
pulsa **Try it out**, completa sus datos y ejecuta con **Execute**.
OpenAPI: http://127.0.0.1:8080/openapi/v1.json.

La identidad de laboratorio se envía mediante `X-Lab-Client-Id`. Solo funciona
en `Laboratory`/`Testing` con `LaboratoryAuthentication__Enabled=true` (Compose
ya lo configura). Swagger es público en esos entornos; las cinco operaciones
requieren identidad válida. Este encabezado selecciona clientes ficticios.

## Operaciones

| RF | Método y ruta | Resultado |
| --- | --- | --- |
| RF-01 | `GET /api/reservas` | 200, reservas propias o `[]` |
| RF-02 | `GET /api/reservas/{id}` | 200, detalle propio |
| RF-03 | `POST /api/reservas/{id}/cancelacion` | 200, estado Cancelada |
| RF-04 | `POST /api/reservas` | 201, reserva y Location del detalle |
| RF-05 | `POST /api/vehiculos` | 201, vehículo registrado con su ID |

### Registrar un vehículo

Envía a `POST /api/vehiculos`:

```json
{
  "placa": "ABC123",
  "marca": "Toyota",
  "modelo": "Corolla",
  "color": "Blanco",
  "anio": 2024,
  "precioPorDia": 150000.50
}
```

Todos los campos son obligatorios. Placa: 3–12 letras, números o guiones, única
sin distinguir mayúsculas; se guarda en mayúsculas. Marca/color: hasta 40
caracteres; modelo: hasta 80; año: 1886–2100. Precio diario: 0.01–99999999.99,
máximo dos decimales. Se asume **COP** y la respuesta incluye `moneda: "COP"`.
La respuesta devuelve los datos normalizados y un `id` para reservar.

### Reservar un vehículo registrado

Envía a `POST /api/reservas`:

```json
{
  "vehiculoId": 1,
  "fechaInicio": "2027-01-10",
  "fechaFin": "2027-01-13"
}
```

Usa un ID inicial 1–10 o el obtenido al registrar un vehículo. El servidor asigna
cliente, ID y estado `Confirmada`. Las fechas son obligatorias, `yyyy-MM-dd`, con
fin igual o posterior al inicio. La respuesta incluye `vehiculoId` y una
descripción `vehiculo`, además de cliente, fechas, estado e ID de reserva.

**Cambio de contrato:** la creación ahora exige `vehiculoId`; el antiguo campo
de texto `vehiculo` no selecciona ni registra vehículos. Los campos extra se
ignoran y no permiten asignar propietario, ID ni estado de reserva.

### Estados y errores

- Estados: `Confirmada`, `En curso`, `Completada`, `Cancelada`.
- Cancelar no requiere cuerpo; es idempotente desde cualquier estado.
- `400`: entrada inválida, fechas incorrectas o vehículo inexistente.
- `401`: identidad ausente, inválida o deshabilitada.
- `404`: reserva ajena o inexistente.
- `409`: placa ya registrada.

Los errores usan Problem Details. Ejemplos ejecutables:
[`RentCar.Api/RentCar.Api.http`](RentCar.Api/RentCar.Api.http).

## Datos iniciales y persistencia

SQLite reside en `/app/data/rentcar.db`, dentro del volumen nombrado
`rentcar-data` (prefijado por Compose), con permisos para el usuario `app`.
La conexión se configura con `ConnectionStrings__RentCar`.
Las migraciones se aplican automáticamente en laboratorio antes de servir HTTP.

Una base nueva contiene dos clientes, diez reservas y diez vehículos asociados:
reserva N → vehículo N. Ana tiene reservas 1–5 y Luis 6–10.

| ID | Placa | Vehículo | Color | Año | COP/día |
| --- | --- | --- | --- | --- | --- |
| 1 | LAB001 | Toyota Corolla | Blanco | 2024 | 150000 |
| 2 | LAB002 | Renault Logan | Gris | 2023 | 110000 |
| 3 | LAB003 | Chevrolet Onix | Negro | 2024 | 130000 |
| 4 | LAB004 | Kia Picanto | Rojo | 2022 | 95000 |
| 5 | LAB005 | Mazda 3 | Azul | 2024 | 170000 |
| 6 | LAB006 | Nissan Versa | Plata | 2023 | 140000 |
| 7 | LAB007 | Hyundai Accent | Blanco | 2022 | 120000 |
| 8 | LAB008 | Suzuki Swift | Rojo | 2024 | 125000 |
| 9 | LAB009 | Volkswagen Polo | Gris | 2023 | 145000 |
| 10 | LAB010 | Ford Escape | Azul | 2024 | 210000 |

Reiniciar no duplica ni sobrescribe registros. La actualización conserva las
reservas existentes, sus descripciones y cancelaciones. Los vehículos históricos
adicionales se migran con los metadatos desconocidos en null.
`docker compose down` conserva el volumen; `down --volumes` lo eliminaría.

## Documentación y estructura

- `RentCar.Api/Controllers`, `Contracts`: cinco operaciones y sus contratos.
- `RentCar.Api/Models`, `Data`, `Migrations`: persistencia y seed versionado.
- `RentCar.Tests`: funcionalidad, autenticación, migración, persistencia y métricas.
- [Decisiones, supuestos y trazabilidad](docs/implementacion.md).
- [Resultados reales y archivos modificados](docs/verificacion.md).
