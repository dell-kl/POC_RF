# Laboratorio E2E: requisitos incompletos

## Objetivo

Demostrar con evidencia que satisfacer requisitos funcionales incompletos no garantiza satisfacer las necesidades del negocio. Se conserva la API original, sus pruebas y los RF/RNF; las reglas adicionales son propuestas de negocio para la exposición, no requisitos ya aprobados.

## Versión y aislamiento

- Commit base: `d18ed485514dfe62c80faeac91b962a98ca14c8c`.
- Rama local de trabajo: `POC_RF_E2E`.
- Copia Git superficial recuperada mediante la conexión de GitHub, con contenido y objeto del commit verificados. No contiene todo el historial.
- Proyecto Compose separado: `poc-rf-e2e`. Crea su propio volumen; no se elimina ningún volumen existente.
- E2E de API por HTTP real: cliente → servidor ASP.NET Core en contenedor → EF Core → SQLite. No hay frontend en este repositorio.
- Python usa únicamente su biblioteca estándar para las solicitudes, recopilación y lectura de la copia SQLite. Restauración, compilación y pruebas xUnit se realizan dentro de Docker.

## Ejecutar

Desde la raíz del repositorio, con Docker Desktop iniciado:

```powershell
docker compose -p poc-rf-e2e --profile test config --quiet
docker compose -p poc-rf-e2e --profile test run --build --rm tests
docker compose -p poc-rf-e2e up --build -d api
python scripts/e2e_evidence.py --project poc-rf-e2e
docker compose -p poc-rf-e2e logs --no-color api
```

El ejecutor E2E devuelve código 1 cuando detecta un incumplimiento de las reglas propuestas. Esto significa que la demostración encontró un fallo de negocio, no que las pruebas se ocultaron o se corrigió la API. Una excepción de infraestructura o una base no limpia no constituye evidencia de esos fallos.

Se necesitan diez reservas originales para reproducir los estados. Para otra ejecución usa un nombre de proyecto Compose NUEVO tanto al levantar la API como en `--project`, conservando los volúmenes anteriores. Libera el puerto 8080 deteniendo el laboratorio anterior sin eliminar su volumen. No ejecutar contra producción ni reutilizar un proyecto con información que deba conservarse sin cambios.

## Matriz de pruebas

| ID | Escenario | Regla que se evalúa |
| --- | --- | --- |
| CTRL-01 | Consulta anónima | RNF-01: requiere identidad; HTTP 401 |
| CTRL-02 | Leer reserva ajena | Aislamiento de propietario; HTTP 404 |
| CTRL-03 | Cancelar reserva ajena | HTTP 404 y reserva del otro cliente intacta |
| CTRL-04 | Vehículo inexistente | Validación actual; HTTP 400 |
| CTRL-05 | Fechas invertidas | Validación actual; HTTP 400 |
| BUG-01 | Dos clientes reservan el mismo auto y período | Propuesta: impedir dos reservas activas coincidentes; HTTP 409 |
| BUG-02 | Mismo cliente repite su reserva | Propuesta: rechazar duplicado o devolver la misma reserva |
| BUG-03 | Fechas parcialmente superpuestas | Propuesta: comprobar intersección de intervalos |
| BUG-04 | Dos solicitudes liberadas simultáneamente | Propuesta: exclusión atómica de reservas incompatibles |
| BUG-05 | Cancelación de reserva completada | Propuesta: conservar el estado final Completada |
| BUG-06 | Cancelación de alquiler en curso | Propuesta: devolución anticipada con un flujo diferente |
| BUG-07 | Reserva nueva con fechas pasadas | Propuesta: no permitir nuevas reservas retroactivas |
| CTRL-06 | Repetir cancelación | Comportamiento actual: operación idempotente |
| CTRL-07 | Reiniciar API | Conservar reserva duplicada y cancelación observadas |
| DB-01 | Consultar SQLite | Corroborar pares de reservas activas solapadas |

El escenario concurrente usa dos hilos con una barrera de inicio; la planificación de red y del servidor no garantiza simultaneidad exacta. Una reproducción confirma el comportamiento de esta ejecución, no sustituye pruebas de carga o estrés.

## Evidencias generadas

| Archivo | Contenido |
| --- | --- |
| `evidence/baseline-tests.log` | Salida real del intento de ejecutar la suite original |
| `evidence/http-trace.json` | Solicitudes, identidad ficticia, cuerpos, respuestas, códigos y tiempos |
| `evidence/results.json` | Veredicto de cada escenario, expectativas y observaciones |
| `evidence/docker-operations.log` | Reinicio, parada, copia consistente y arranque |
| `evidence/database/` | Copia de SQLite tomada con la API detenida |
| `evidence/sqlite-evidence.json` | SQL, filas, esquema, integridad y claves foráneas |

Los archivos HTTP/SQLite solo existen tras una ejecución que alcance esos pasos. No interpretar su ausencia como un resultado satisfactorio.

## Trazabilidad del problema

RF-04 dice que el cliente puede reservar su vehículo, pero no define disponibilidad, solapamientos ni concurrencia. El controlador crea la reserva después de verificar que el vehículo existe; no consulta reservas incompatibles. SQLite valida las fechas y claves foráneas, pero no contiene una restricción que excluya solapamientos.

RF-03 exige cambiar el estado a Cancelada, pero no define transiciones permitidas, estados finales ni devolución anticipada. El controlador actualiza cualquier estado y la suite original exige precisamente ese comportamiento. Por eso un resultado verde de esa suite no demuestra que la política de cancelación sea apropiada.

RNF-03 exige persistir la cancelación. Si una transición de negocio incorrecta se conserva tras reiniciar, la persistencia funciona mientras el negocio sigue fallando. La integridad técnica de SQLite tampoco implica integridad de las reglas del alquiler.

## Requisitos propuestos para discutir

1. Al crear una reserva, el sistema debe comprobar que no exista otra activa para el mismo vehículo cuyo intervalo se superponga; si existe, rechazar sin insertar y responder un conflicto identificable.
2. La validación y creación deben ser atómicas también ante solicitudes concurrentes: como máximo una debe confirmar el mismo intervalo incompatible.
3. Definir explícitamente qué estados bloquean disponibilidad y si los intervalos son cerrados o semiabiertos, incluyendo fecha/hora de entrega. Los ejemplos evitan depender de ese límite.
4. Permitir la cancelación normal únicamente en los estados acordados. Una reserva Completada debe conservarse; un alquiler En curso requiere definir devolución anticipada. Mantener idempotencia sobre Cancelada.
5. Definir fecha mínima, zona horaria y excepciones autorizadas para registros retroactivos. No asumir que esta regla está en los RF actuales.

Estas propuestas requieren validación del negocio. No se implementaron ni se modificaron los documentos originales.

## Guion breve para exponer

«Primero ejecutamos las pruebas que representan los requisitos actuales. Después evaluamos escenarios que esos requisitos no especifican: dos clientes piden el mismo vehículo y se intenta cancelar un alquiler ya completado. Contrastamos las respuestas HTTP con SQLite y reiniciamos el servicio para verificar la persistencia. Los veredictos deben tomarse de los archivos de esta ejecución. La lección es que las pruebas validan lo que les pedimos: si faltan reglas, pueden aprobar un sistema que permite operaciones incorrectas para el negocio».
