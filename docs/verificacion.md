# Resultados de verificación

## Actualización: Swagger UI — 29 de noviembre de 2026

Se agregó Swagger UI en `http://127.0.0.1:8080/swagger` utilizando el contrato
OpenAPI existente y autenticación de laboratorio desde **Authorize**.

Verificación real de esta actualización, mediante Docker Compose:

- `docker compose --profile test config --quiet`: código 0.
- Compilación Release: 0 errores y 0 advertencias.
- `docker compose --profile test run --build --rm tests`: código 0;
  **47 pruebas aprobadas**, duración 14,9755 s.
- Los cuatro casos nuevos comprueban HTML, JavaScript, CSS, configuración del
  documento, tres endpoints y esquema API key en `Laboratory`/`Testing`, además
  de impedir el acceso a la documentación en `Production`/`Development`.
- Las tres operaciones rechazan solicitudes anónimas y aceptan el encabezado
  `X-Lab-Client-Id` definido en el contrato para la identidad de prueba.
- RNF-02: 100/100 respuestas por debajo de 500 ms en cada escenario;
  p95 de 5,09 ms para listado y 6,53 ms para detalle.
- `docker compose up --build -d api`: código 0; API actualizada en ejecución.
- HTTP real: `/swagger` devuelve la página HTML con código 200;
  `/openapi/v1.json` incluye los tres endpoints y el esquema de seguridad;
  `/api/reservas` devuelve 401 sin identidad y 200 con `X-Lab-Client-Id: 1`.
- `git diff --check`: correcto. `AGENT.md`, RF y RNF permanecen sin cambios.

La primera invocación alcanzó el límite de tiempo durante la exportación de
la imagen, después de compilar correctamente. Se repitió con un tiempo de
espera mayor y finalizó satisfactoriamente. Todas las dependencias se
restauraron dentro de Docker.

Los resultados siguientes corresponden a la entrega inicial, anterior a Swagger UI.

---

Ejecución real: **28 de noviembre de 2026**, hora local UTC−05:00
(29 de noviembre en UTC). Toda restauración, generación de migraciones,
compilación, publicación y ejecución de pruebas se realizó en contenedores.
No se instalaron dependencias en el host.

## Entorno

- Host: Debian GNU/Linux 13, x86_64, 8 CPU lógicas, aproximadamente 15,37 GiB RAM.
- Docker Engine: 29.10.1.
- Compose instalado: v5.6.1, interfaz `docker compose`. La configuración usa
  características compatibles con Compose v2; esta ejecución no se realizó
  con un binario v2, que no era el disponible en el host.
- Contenedor SDK: Ubuntu 24.04, .NET SDK 10.0.403, runtime 10.0.14.
- ASP.NET Core/EF Core NuGet: 10.0.13; xUnit 2.9.3; adaptador VSTest 3.1.5.
- Build y pruebas: Release, sin paralelismo de casos.

Imágenes oficiales resueltas durante la ejecución:

```text
sdk:10.0
sha256:de4fe90a98845d75910b9769662465c84de1a934665c431279d1382b2bddc02b
aspnet:10.0
sha256:de0ee358cdd672f7017a003bed21e9ac9ed48a27c922a59b18175b6e82fa7fee
```

## Comandos y resultados

| Comando | Resultado |
| --- | --- |
| `docker compose --profile test config --quiet` | Código 0, configuración válida |
| `docker compose config --services` | Solo `api` sin activar el perfil test |
| `docker compose --profile test run --build --rm tests` | Código 0, 43 pruebas aprobadas |
| `docker compose up --build -d api` | Código 0, publicación y arranque correctos |
| `docker compose exec -T api id` | Usuario no root: `uid=1654(app) gid=1654(app)` |
| `docker compose ps` | `api` activo, `127.0.0.1:8080->8080/tcp` |

Extracto de la **última** ejecución de pruebas:

```text
Build succeeded.
    0 Warning(s)
    0 Error(s)

RNF-02 listado: n=100; reservas=10; <500ms=100/100;
  p95=4.88ms; max=28.08ms; media=4.31ms.
RNF-02 detalle: n=100; reservas=10; <500ms=100/100;
  p95=4.91ms; max=13.51ms; media=4.10ms.

Test Run Successful.
Total tests: 43
     Passed: 43
 Total time: 10.4659 Seconds
```

### Requerimientos no funcionales

| Métrica | Resultado observado |
| --- | --- |
| RNF-01 | 3/3 operaciones rechazan solicitudes anónimas; las tres también rechazan identidades inválidas y el mecanismo deshabilitado |
| RNF-02 listado | 100/100 solicitudes menores a 500 ms; p95 4,88 ms |
| RNF-02 detalle | 100/100 solicitudes menores a 500 ms; p95 4,91 ms |
| RNF-03 | 20/20 cancelaciones exitosas del escenario parametrizado (10 reservas × 2 intentos) conservan el estado en nuevas lecturas y contextos |

También pasaron el reinicio del host sobre el mismo archivo, la idempotencia
de migración/seed, la igualdad entre snapshot y modelo, la independencia entre
bases de pruebas y la preservación de reservas ajenas.

El primer pase funcional aprobó 42 pruebas. La revisión HTTP detectó que
OpenAPI no describía correctamente los estados como texto; se añadió una prueba
de contrato. Dos pases intermedios terminaron con código 1 por ese caso
(42 aprobadas, 1 fallida). Se alinearon las opciones JSON de MVC/OpenAPI y se
declaró explícitamente el tipo string del esquema. La prueba se conservó y
el pase final aprobó los 43 casos.

## Verificación sobre la API publicada

Se realizaron solicitudes HTTP reales a `http://127.0.0.1:8080`, usando curl
ya disponible en el host:

| Operación | Resultado |
| --- | --- |
| Listar como Ana (`X-Lab-Client-Id: 1`) | HTTP 200, cinco reservas, IDs 1–5 |
| Listar como Luis (`X-Lab-Client-Id: 2`) | HTTP 200, cinco reservas, IDs 6–10 |
| Listar sin identidad | HTTP 401, Problem Details |
| Consultar reserva 6 como Ana | HTTP 404, Problem Details |
| Cancelar reserva 1 como Ana | HTTP 200, estado `Cancelada` |
| Recrear el contenedor y consultar reserva 1 | HTTP 200, conserva `Cancelada` |
| Listar ambos clientes tras recrear | Cinco reservas por cliente, diez en total, sin duplicados |
| Consultar `/openapi/v1.json` autenticado | HTTP 200, enum string con los cuatro estados correctos |

Los logs confirmaron aplicación automática de
`20261129003429_InitialCreate` sobre `/app/data/rentcar.db` y escucha en
`http://0.0.0.0:8080`.

**Estado de entrega:** la API queda en ejecución. El volumen nombrado
`rentcar_rentcar-data` se conserva; la reserva 1 permanece cancelada como
resultado de la comprobación real. No se restableció ni eliminó la base.
Las pruebas automatizadas siempre usan sus propios datos iniciales.

## Consideraciones

- Las métricas proceden de TestServer/WebApplicationFactory y SQLite de archivo
  en tmpfs: comprueban el pipeline local, no rendimiento de red ni capacidad
  productiva. La metodología completa figura en `docs/implementacion.md`.
- Los logs de ejecución incluyen avisos del framework sobre claves DataProtection
  no persistidas/cifradas. El esquema de laboratorio no utiliza cookies, sesiones
  ni datos protegidos por esas claves; la persistencia de reservas usa SQLite.
  También aparece el aviso informativo de precedencia de `ASPNETCORE_URLS`
  sobre `HTTP_PORTS`; ambos señalan el puerto 8080.
- No hay fallos de pruebas pendientes ni bloqueos para ejecutar la POC.

## Integridad de las instrucciones y requisitos

Los hashes SHA-256 registrados antes y después coinciden:

```text
dc6d65858a06236b6e30863ef1313f99d1c1595413cb2846f80770b60d5cb151  AGENT.md
fa6416cd5104a0a52842c87be1abd6f2036127a2f623a3232b08c8ed500734f6  docs/requisitos/RF.md
76969687de8952ff76dd4862fc6801424048c60fa81ed41a03a59a089013b1cc  docs/requisitos/RNF.md
```
