# RentCar

POC de consulta y cancelación de reservas existentes. API con controladores ASP.NET Core
(.NET 10), EF Core 10 y SQLite; pruebas xUnit mediante `WebApplicationFactory`.

## Ejecutar

Solo se requieren Docker Engine y Docker Compose v2 (comando `docker compose`).
Desde la raíz del workspace:

```sh
docker compose --profile test config --quiet
docker compose up --build -d api
docker compose logs -f api
```

API: `http://127.0.0.1:8080`. La primera construcción requiere acceso a los registros
de imágenes oficiales y NuGet. No se necesita instalar .NET ni SQLite en el host.
El target predeterminado del Dockerfile es `api`.

```sh
# Ejecuta las pruebas en su propio contenedor; no necesita una API en ejecución.
docker compose --profile test run --build --rm tests

# Detiene los servicios conservando la base de datos.
docker compose down
```

El servicio `tests` está bajo el perfil `test`; su código de salida es el de
`dotnet test` (distinto de cero si falla). Compila ambos proyectos en Release.
No monta el volumen de la API: crea archivos SQLite únicos bajo `/tmp`, en tmpfs.
Los resultados y las métricas de rendimiento aparecen en la salida de pruebas.
La solución está en `RentCar.slnx`, en la raíz del laboratorio. En Rider,
abre esta solución y selecciona la vista File System para navegar también por
la documentación y los archivos de contenedores.

## Identidades y solicitudes

En el entorno `Laboratory` de Compose, enviar `X-Lab-Client-Id: 1` (Ana) o
`X-Lab-Client-Id: 2` (Luis). Son identidades ficticias seleccionables, exclusivas
de la POC local. El mecanismo exige un entorno `Laboratory`/`Testing` **y**
`LaboratoryAuthentication__Enabled=true`; está desactivado por defecto.
En `Production` y `Development` este encabezado no autentica.

| Método | Ruta | Resultado |
| --- | --- | --- |
| GET | `/api/reservas` | `200`, reservas del cliente; `[]` si no tiene |
| GET | `/api/reservas/{id}` | `200`, detalle propio |
| POST | `/api/reservas/{id}/cancelacion` | `200`, detalle con estado `Cancelada` |

Todas las operaciones requieren autenticación (`401` sin identidad válida).
El detalle y la cancelación devuelven `404` tanto para reservas inexistentes
como ajenas. Los errores HTTP utilizan Problem Details.

Ejemplo de detalle:

```json
{
  "id": 1,
  "clienteId": 1,
  "vehiculo": "Vehículo de prueba 01",
  "fechaInicio": "2026-11-02",
  "fechaFin": "2026-11-05",
  "estado": "Confirmada"
}
```

Los estados JSON son `Confirmada`, `En curso`, `Completada` y `Cancelada`.
Las fechas son fechas de calendario (`yyyy-MM-dd`). El identificador es un entero.
La cancelación no requiere cuerpo.

Solicitudes completas: [`RentCar.Api/RentCar.Api.http`](RentCar.Api/RentCar.Api.http).
Si se dispone de curl, también se puede usar:

```sh
curl -H 'X-Lab-Client-Id: 1' http://127.0.0.1:8080/api/reservas
curl -H 'X-Lab-Client-Id: 1' http://127.0.0.1:8080/api/reservas/1
curl -X POST -H 'X-Lab-Client-Id: 1' http://127.0.0.1:8080/api/reservas/1/cancelacion
```

## Swagger UI

Después de iniciar la API, abre **http://127.0.0.1:8080/swagger** para ver los
tres endpoints de reservas, sus parámetros y respuestas.

1. Pulsa **Authorize**.
2. Introduce `1` (Ana) o `2` (Luis) como valor de `X-Lab-Client-Id` y confirma.
3. Selecciona un endpoint, pulsa **Try it out**, completa el `id` si corresponde
   y pulsa **Execute**.

Swagger enviará el encabezado de laboratorio en cada operación. Ana tiene las
reservas 1–5 y Luis las 6–10. Una cancelación ejecutada desde Swagger modifica
la reserva persistida.

La interfaz y `/openapi/v1.json` son accesibles sin identidad únicamente en
`Laboratory`/`Testing`, para poder cargar la documentación y seleccionar el
cliente. Las operaciones de reservas requieren autenticación. Los recursos de
Swagger UI se sirven desde la propia aplicación.

## Persistencia y configuración

- SQLite: `/app/data/rentcar.db`, volumen nombrado `rentcar-data` (Compose lo
  prefija con el nombre del proyecto). El proceso corre como usuario `app`,
  con escritura sobre ese directorio.
- Cadena de conexión: `ConnectionStrings__RentCar`.
- Las migraciones de EF Core se aplican antes de atender solicitudes en
  `Laboratory`/`Testing`. Luego se inicializan dos clientes y diez reservas:
  Ana tiene las reservas 1–5 y Luis las 6–10; cada cliente tiene los cuatro estados.
- La inicialización agrega registros iniciales ausentes por identificador, dentro
  de una transacción; no sobrescribe reservas existentes ni deshace cancelaciones.
- Reiniciar o ejecutar `docker compose down` conserva los datos.
  No utilizar `down --volumes` si se desea conservarlos.

## Organización y documentación

- `RentCar.Api/Controllers`: operaciones HTTP y filtrado por cliente.
- `RentCar.Api/Authentication`: identidades de laboratorio integradas con ASP.NET Core.
- `RentCar.Api/Models`, `Data`, `Migrations`: dominio, SQLite, inicialización y esquema.
- `RentCar.Tests`: contratos, seguridad, persistencia y métricas.
- [`docs/implementacion.md`](docs/implementacion.md): decisiones, supuestos y trazabilidad.
- [`docs/verificacion.md`](docs/verificacion.md): resultados reales de ejecución.
