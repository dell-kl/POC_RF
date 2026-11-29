# Decisiones de implementación

## Análisis inicial

Se leyeron íntegramente `AGENT.md`, `docs/requisitos/RF.md` y
`docs/requisitos/RNF.md`, y se inspeccionaron todos los archivos fuente y de
configuración del proyecto existente. Había una plantilla ASP.NET Core con
WeatherForecast, `net10.0`, OpenAPI 10.0.13, una solución `.slnx` dentro de
`RentCar.Api`, configuración de lanzamiento y artefactos locales de IDE/build.
No había persistencia, autenticación, contenedores ni pruebas.

Se reutilizan el proyecto y la solución. Se eliminó WeatherForecast y se enlazó
`RentCar.Tests` desde la solución existente. Los archivos de requisitos se
conservan íntegros.

## Estructura técnica

- Controladores, entidades, un `DbContext` y un inicializador: organización simple.
  El controlador proyecta DTO y usa `AsNoTracking` para las lecturas.
- .NET 10 y paquetes Microsoft ASP.NET Core/EF Core 10.0.13, compatibles con el
  proyecto original. `global.json` usa una versión base real de SDK (10.0.100),
  con actualización al último minor estable de .NET 10 disponible en la imagen.
- SQLite embebido, migración inicial versionada y snapshot de EF. Clave foránea
  al cliente, índice por propietario y restricciones de fechas/estados.
  No se usa `EnsureCreated` ni el proveedor InMemory.
- Dockerfile multietapa: SDK para restaurar/compilar/probar/publicar;
  ASP.NET Runtime para servir. La API se ejecuta como usuario no root.
- Un volumen persistente exclusivo para API. Pruebas con archivos SQLite
  temporales independientes, conexiones sin pooling y eliminación al finalizar.
  Cada caso parte de los mismos dos clientes y diez reservas.

## Contrato y supuestos funcionales

1. **Propiedad:** «sus reservas» aplica a listado, detalle y cancelación.
   El cliente se obtiene exclusivamente de los claims de la identidad autenticada.
   Cuerpo, ruta y query no pueden seleccionar otro propietario.
2. **Cancelación:** RF-03 no limita estados ni fechas. Se admite desde Confirmada,
   En curso, Completada y Cancelada. Repetirla es idempotente y devuelve `200`
   con el mismo detalle; no se inventan penalizaciones ni plazos.
3. **Identificadores ajenos/inexistentes:** ambos producen `404`; no se revela
   si existe una reserva de otro cliente. Listados sin resultados devuelven `[]`.
4. **Datos:** identificadores enteros y fechas `DateOnly`; vehículo representado
   por un texto descriptivo, suficiente para consultar una reserva.
   Las fechas semilla son fijas y el estado no se deduce del reloj.
5. **Respuesta:** campos camelCase, estados legibles en español. `EnCurso` es el
   nombre interno/SQLite; `En curso` es su representación JSON.
   MVC y OpenAPI comparten la configuración de enums string, con tipo explícito
   en el esquema para clientes generados.
6. **Persistencia de cancelación:** un `UPDATE` atómico incluye ID y propietario;
   la respuesta exitosa se emite después de que SQLite complete la escritura.
   No se borra la reserva. Al repetir/reiniciar, el seeding respeta su estado.

Estos supuestos resuelven las ambigüedades sin impedir el alcance solicitado.
Si posteriormente se desea impedir cancelaciones de reservas en curso/completadas,
se necesitaría definir esa regla de negocio.

## Autenticación de laboratorio

El esquema de ASP.NET Core valida que `X-Lab-Client-Id` contenga exactamente un
entero positivo correspondiente a un cliente registrado y emite los claims.
Todas las acciones del controlador tienen autorización, y existe una política
fallback autenticada para evitar exponer endpoints añadidos accidentalmente.

El esquema solo funciona en `Laboratory`/`Testing` con habilitación explícita.
La configuración general lo desactiva y Compose lo activa para el laboratorio.
El encabezado identifica al cliente de prueba; no representa un secreto ni
verifica la identidad real de una persona. La API se publica exclusivamente
en `127.0.0.1:8080`. No hay registro ni sesiones.

### Documentación interactiva Swagger

`Swashbuckle.AspNetCore.SwaggerUI` 10.3.1 incorpora la interfaz y sus recursos
estáticos en `/swagger`. Se utiliza el documento existente de
`Microsoft.AspNetCore.OpenApi` en `/openapi/v1.json`.

La interfaz y el JSON se habilitan únicamente en `Laboratory`/`Testing`. La UI
se sirve antes del middleware de autorización y el endpoint del documento lleva
`AllowAnonymous`, de modo que el navegador puede cargar la documentación antes
de elegir un cliente. Las rutas de reservas siguen pasando por autenticación y
autorización.

`LaboratorySecurityTransformer` describe el encabezado `X-Lab-Client-Id` como un
esquema OpenAPI `apiKey` y lo exige para las operaciones del documento. Esto
habilita **Authorize** y el envío de la identidad mediante **Try it out**.
La configuración se comprueba con pruebas de acceso al HTML/recursos/JSON,
presencia de los tres endpoints, envío del encabezado y aislamiento por entorno.

## Migraciones y reproducibilidad

La migración y su snapshot se generan mediante EF Core en el contenedor SDK.
El manifiesto `.config/dotnet-tools.json` fija `dotnet-ef` 10.0.13 para mantener
el esquema usando herramientas del mismo release. La API no instala ni necesita
esa herramienta para aplicar migraciones.

La inicialización automática se limita a los entornos de laboratorio/pruebas.
La POC opera como una sola instancia de API. El seeding usa IDs deterministas y
transacción; una base existente se conserva, incluyendo cancelaciones.
Las imágenes oficiales usan tags `10.0` para recibir parches; los paquetes NuGet
tienen versiones explícitas. Un entorno con reproducción binaria estricta
requeriría fijar también los digests de las imágenes.

## Trazabilidad y métricas

| Requisito | Implementación | Verificación automatizada |
| --- | --- | --- |
| RF-01 | GET de reservas propias ordenadas por ID | Ambos clientes, estados, colección vacía |
| RF-02 | GET por ID y propietario | Contrato completo, cuatro estados, 404 ajeno/inexistente |
| RF-03 | POST de cancelación, actualización atómica | Diez reservas, todos los estados, repetición idempotente |
| RNF-01 | Autenticación + autorización | Las tres operaciones rechazan anonimato/identidades inválidas; aislamiento de clientes y entorno |
| RNF-02 | Consultas indexadas, proyección y no tracking | 100 solicitudes secuenciales de listado y otras 100 de detalle, cada escenario con diez reservas |
| RNF-03 | SQLite confirma escritura antes del éxito | Cada cancelación exitosa se relee por detalle/listado y contexto independiente; reinicio del host y mismo archivo |

### Condiciones de rendimiento

Las pruebas se ejecutan secuencialmente (sin paralelismo de xUnit), en Release,
con el host real de ASP.NET Core iniciado mediante `WebApplicationFactory` y
SQLite de archivo en almacenamiento temporal del contenedor. Cada escenario
inicia desde el mismo seed, cuenta diez reservas, calienta dos solicitudes y mide
100 solicitudes secuenciales alternando los clientes; detalle recorre los diez IDs.

Se mide con `Stopwatch` desde el envío HTTP hasta recibir el cuerpo completo,
incluyendo autenticación, pipeline, consultas y serialización. Se verifican HTTP
exitoso y datos correctos. El arranque/migraciones y el calentamiento quedan fuera
de la ventana. Se reportan media, máximo y p95 por rango más cercano (posición 95
de 100). La aserción exige al menos 95 respuestas estrictamente menores a 500 ms.

`TestServer` utiliza transporte en proceso; esta métrica local de la POC no mide
latencia de red ni carga concurrente. La API publicada se comprueba por separado
mediante solicitudes reales al puerto 8080. Los resultados son específicos del
entorno de ejecución y se registran en `docs/verificacion.md`.

## Inventario de cambios

| Archivos | Cambio |
| --- | --- |
| `RentCar.Api/Program.cs`, `appsettings.json` | Registro de EF, autenticación, autorización, errores, contrato JSON e inicialización |
| `RentCar.Api/RentCar.Api.csproj`, `RentCar.slnx`, `RentCar.Api/global.json` | Paquetes EF 10, referencia al proyecto de pruebas y selección de SDK |
| `RentCar.Api/Models/*`, `Data/*`, `Migrations/*` | Entidades, SQLite, seed, migración y snapshot |
| `RentCar.Api/Authentication/*`, `Controllers/ReservasController.cs` | Identidad de laboratorio y operaciones de reservas |
| `RentCar.Api/WeatherForecast.cs`, `Controllers/WeatherForecastController.cs` | Eliminados componentes de ejemplo |
| `RentCar.Tests/*` | Proyecto xUnit, factory SQLite aislada y pruebas funcionales/no funcionales |
| `Dockerfile`, `compose.yaml`, `.dockerignore`, `.gitignore` | Construcción, ejecución, persistencia y exclusión de artefactos |
| `.config/dotnet-tools.json` | Herramienta EF fijada para generación de migraciones en contenedor |
| `RentCar.Api/RentCar.Api.http` | Ejemplos de solicitudes de las capacidades implementadas |
| `README.md`, `docs/implementacion.md`, `docs/verificacion.md` | Operación, decisiones y resultados |
