# RentCar: resultados E2E para exposicion

Commit base: `d18ed485514dfe62c80faeac91b962a98ca14c8c`.

Rama local: `POC_RF_E2E`. API y RF/RNF originales conservados.

Inicio UTC: 2026-11-30T03:36:43.625390+00:00. Fin UTC: 2026-11-30T03:36:55.474569+00:00.

Proyecto aislado: `poc-rf-e2e-20261129223614`. HTTP real: `http://127.0.0.1:8080`.

Comprobaciones registradas: 15/15. PASS: 7. FAIL: 8.

Un FAIL de regla propuesta documenta un incumplimiento de la expectativa de negocio utilizada en la demostracion. No implica que esa regla ya estuviera escrita en los RF originales. Si hay menos de 15 comprobaciones, la ejecucion esta incompleta; revisar el log.

| ID | Escenario | Esperado | Observado | Veredicto |
| --- | --- | --- | --- | --- |
| CTRL-01 | Consulta anonima | 401 | 401 | PASS |
| CTRL-02 | Leer reserva ajena | 404 | 404 | PASS |
| CTRL-03 | Cancelar reserva ajena | 404 y estado Confirmada | 404; Confirmada | PASS |
| CTRL-04 | Vehiculo inexistente | 400 | 400 | PASS |
| CTRL-05 | Fechas invertidas | 400 | 400 | PASS |
| BUG-01 | Dos clientes, mismo vehiculo y fechas | Primera 201; segunda 409 (regla propuesta) | 201, 201; reservas 11, 12 | FAIL |
| BUG-02 | Repeticion del mismo cliente | 409 o reutilizar reserva (regla propuesta) | 201; reserva 13 | FAIL |
| BUG-03 | Solapamiento parcial | 409 (regla propuesta) | 201 | FAIL |
| BUG-04 | Solicitudes concurrentes para mismo vehiculo | Una 201 y una 409 (regla propuesta) | [201, 201] | FAIL |
| BUG-05 | Cancelar reserva completada | 409; conservar Completada (regla propuesta) | Completada -> Cancelada; HTTP 200 | FAIL |
| BUG-06 | Cancelar alquiler en curso por flujo normal | 409; proceso de devolucion separado (regla propuesta) | En curso -> Cancelada; HTTP 200 | FAIL |
| BUG-07 | Reserva nueva en el pasado | 400 (regla propuesta) | 201 | FAIL |
| CTRL-06 | Cancelacion idempotente | 200, 200 y mismo detalle | 200, 200 | PASS |
| CTRL-07 | Persistencia despues del reinicio | Duplicado y cancelacion conservados | Confirmada; reserva 3 Cancelada | PASS |
| DB-01 | Solapamientos activos persistidos en SQLite | Ninguno (regla propuesta) | 4 pares solapados | FAIL |

## Persistencia y SQLite

Reservas almacenadas: 17. Pares activos solapados: 4.

Consulta usada (limites estrictos para evitar asumir reglas sobre cambio de dia):

```sql
SELECT a.Id AS reservaA,b.Id AS reservaB,a.ClienteId AS clienteA,b.ClienteId AS clienteB,a.VehiculoId,a.FechaInicio,a.FechaFin,b.FechaInicio AS inicioB,b.FechaFin AS finB FROM Reservas a JOIN Reservas b ON a.Id<b.Id AND a.VehiculoId=b.VehiculoId AND a.FechaInicio<b.FechaFin AND b.FechaInicio<a.FechaFin WHERE a.Estado IN ('Confirmada','EnCurso') AND b.Estado IN ('Confirmada','EnCurso')
```

```json
[
  {
    "reservaA": 12,
    "reservaB": 13,
    "clienteA": 2,
    "clienteB": 1,
    "VehiculoId": 1,
    "FechaInicio": "2027-06-10",
    "FechaFin": "2027-06-15",
    "inicioB": "2027-06-10",
    "finB": "2027-06-15"
  },
  {
    "reservaA": 12,
    "reservaB": 14,
    "clienteA": 2,
    "clienteB": 2,
    "VehiculoId": 1,
    "FechaInicio": "2027-06-10",
    "FechaFin": "2027-06-15",
    "inicioB": "2027-06-14",
    "finB": "2027-06-18"
  },
  {
    "reservaA": 13,
    "reservaB": 14,
    "clienteA": 1,
    "clienteB": 2,
    "VehiculoId": 1,
    "FechaInicio": "2027-06-10",
    "FechaFin": "2027-06-15",
    "inicioB": "2027-06-14",
    "finB": "2027-06-18"
  },
  {
    "reservaA": 15,
    "reservaB": 16,
    "clienteA": 2,
    "clienteB": 1,
    "VehiculoId": 2,
    "FechaInicio": "2027-06-10",
    "FechaFin": "2027-06-15",
    "inicioB": "2027-06-10",
    "finB": "2027-06-15"
  }
]
```

## Mensaje para exponer

Las pruebas basadas en los requisitos actuales verifican el comportamiento especificado. Los E2E adicionales muestran lo que ocurre con reglas de negocio omitidas. HTTP confirma lo que responde el sistema; SQLite y el reinicio permiten distinguir una respuesta superficial de un cambio persistente. Un sistema puede guardar correctamente una operacion incorrecta para el negocio.

## Evidencias y reproduccion

Consultar [metodologia y matriz](README.md), `evidence/` y los ejecutores en `scripts/`.

## Propuestas de requisitos

RF-04: impedir reservas activas superpuestas para el mismo vehiculo, con comprobacion y escritura atomicas. Definir limites de intervalos, estados bloqueantes, politica de duplicados y fecha minima.

RF-03: definir transiciones permitidas; conservar estados finales y separar devolucion anticipada de cancelacion. Acordar estas reglas con el negocio antes de implementarlas.
