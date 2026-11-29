# RentCar — Instrucciones para el agente

## 1. Contexto y objetivo

RentCar es una prueba de concepto de un sistema de alquiler de vehículos centrada en la consulta y cancelación de reservas existentes.

Implementa una solución funcional, sencilla, reproducible y limitada al alcance de los requerimientos. Evita introducir infraestructura, funcionalidades o patrones arquitectónicos innecesarios.

## 2. Fuentes de verdad

Antes de implementar, lee completamente los siguientes documentos:

- `docs/requisitos/RF.md`: requerimientos funcionales y alcance del dominio.
- `docs/requisitos/RNF.md`: requerimientos no funcionales y métricas.
- `AGENT.md`: restricciones técnicas y de trabajo.

Los RF y RNF determinan el comportamiento esperado. No modifiques estos documentos ni amplíes el alcance por iniciativa propia. Aplica las buenas prácticas habituales de desarrollo y seguridad. Registra en el resumen de entrega los supuestos técnicos o funcionales y las dudas pendientes; solicita aclaración si una decisión impide avanzar.

## 3. Stack tecnológico obligatorio

| Componente | Tecnología |
| ---------- | ---------- |
| Lenguaje | C# |
| Backend | ASP.NET Core Web API, .NET 10 |
| Persistencia | SQLite |
| Acceso a datos | Entity Framework Core 10, proveedor Microsoft.EntityFrameworkCore.Sqlite |
| Pruebas | xUnit y Microsoft.AspNetCore.Mvc.Testing |
| Contenedores | Docker y Docker Compose v2 |

- Reutiliza el proyecto `RentCar.Api` y la solución existente. Respeta el framework del proyecto y utiliza paquetes compatibles.
- Utiliza controladores HTTP y una organización sencilla de responsabilidades. No impongas Clean Architecture, CQRS, microservicios ni otros patrones que no sean necesarios.
- Elimina los componentes de ejemplo de la plantilla (WeatherForecast) cuando implementes la API.
- No agregues SQL Server, PostgreSQL, Redis ni servicios externos.

## 4. Persistencia e identidades

- Utiliza SQLite como base de datos embebida en la aplicación. No crees un servicio de base de datos separado en Docker Compose.
- Configura la cadena de conexión mediante configuración de la aplicación y variables de entorno. La base de datos de la API debe almacenarse en `/app/data/rentcar.db` dentro del contenedor.
- Gestiona el esquema mediante migraciones de EF Core e inicializa la base de datos automáticamente al iniciar la aplicación en el entorno de laboratorio.
- Crea datos iniciales de manera idempotente: al menos dos clientes y diez reservas, incluyendo los estados definidos en RF.md.
- Proporciona identidades de prueba compatibles con la autenticación de ASP.NET Core, sin implementar registro de usuarios ni gestión de sesiones. Limita este mecanismo al entorno de laboratorio y no utilices credenciales reales.
- Las pruebas deben emplear una base SQLite independiente y aislada; no deben alterar la base de datos de la API.

## 5. Ejecución mediante Docker

Toda la restauración de dependencias, compilación, ejecución de la API y ejecución de pruebas debe poder realizarse dentro de contenedores. El host solo necesita Docker Engine y Docker Compose v2; no debe requerir la instalación local del SDK de .NET, SQLite CLI ni otras dependencias del proyecto.

Crea en la raíz del workspace:

- `Dockerfile`: multietapa, con imágenes oficiales de .NET 10. Utiliza el SDK para restaurar, compilar, publicar y ejecutar pruebas; utiliza la imagen ASP.NET Runtime para la API. Incluye un target de ejecución de pruebas y otro de ejecución de la API. El target final predeterminado debe ser la API.
- `compose.yaml`: define los servicios `api` y `tests`. El servicio de pruebas debe estar bajo el perfil `test`, de manera que no se inicie al levantar la API.
- `.dockerignore`: excluye artefactos locales de compilación (bin, obj), configuración del IDE, metadatos de Git y Obsidian, bases de datos locales y otros archivos innecesarios para el build.

### Servicio api

- Construye el target de ejecución de la API.
- Expone HTTP en el puerto 8080 del contenedor y publica el puerto 8080 en la interfaz local del host (127.0.0.1).
- Configura ASP.NET Core para escuchar en todas las interfaces dentro del contenedor.
- Utiliza un volumen nombrado montado en `/app/data` para persistir el archivo SQLite; garantiza permisos de escritura para el proceso de la aplicación.
- Inicializa los datos sin duplicarlos al reiniciar el servicio.

### Servicio tests

- Construye el target de pruebas del Dockerfile y ejecuta `dotnet test` dentro del contenedor.
- Usa un entorno y almacenamiento de pruebas aislados, sin reutilizar el volumen de la API.
- Las pruebas de integración deben iniciar su propio host mediante WebApplicationFactory, por lo que el servicio tests no requiere que api esté en ejecución.
- El proceso debe finalizar automáticamente y devolver un código de salida distinto de cero cuando fallen las pruebas.

## 6. Pruebas y verificación

- Crea `RentCar.Tests` en la raíz del workspace y vincúlalo con la API y la solución existente.
- Implementa pruebas automatizadas de acuerdo con los RF y RNF suministrados, incluyendo la verificación de las métricas aplicables.
- Utiliza datos de prueba reproducibles y evita dependencias entre casos de prueba.
- No reemplaces SQLite por el proveedor EF Core InMemory en las pruebas de persistencia.
- Mantén las pruebas y la implementación separadas. No modifiques pruebas para ocultar fallos.
- Incluye ejemplos de solicitudes HTTP para verificar las funcionalidades implementadas.
- Comprueba el build y ejecuta las pruebas realmente mediante Docker Compose. No declares una verificación exitosa sin evidencia de ejecución.

## 7. Comandos de operación

Desde la raíz de RentCar, la configuración debe soportar estos comandos:

| Acción | Comando |
| ------ | ------- |
| Validar Compose | `docker compose --profile test config --quiet` |
| Construir e iniciar API | `docker compose up --build -d api` |
| Consultar logs | `docker compose logs -f api` |
| Construir y ejecutar pruebas | `docker compose --profile test run --build --rm tests` |
| Detener servicios | `docker compose down` |

Conserva el volumen de SQLite al detener los servicios. No elimines datos persistentes ni volúmenes sin autorización expresa.

## 8. Criterios de entrega

- Implementación limitada al alcance definido en RF.md y RNF.md.
- API y pruebas ejecutables mediante Docker Compose sin instalar dependencias adicionales en el host.
- SQLite inicializado con datos reproducibles.
- Dockerfile, compose.yaml y .dockerignore configurados.
- Resumen de archivos creados o modificados, decisiones adoptadas, supuestos, resultados reales de pruebas y cualquier limitación pendiente.

No modifiques archivos ajenos al laboratorio, no instales dependencias en el host y no realices commits ni pushes sin autorización.
