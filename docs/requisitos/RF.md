# Requerimientos Funcionales

## Contexto del dominio

RentCar es una empresa de alquiler de vehículos que requiere un sistema para que sus clientes consulten y cancelen reservas existentes.

Para esta iniciativa se consideran reservas previamente registradas e identidades de clientes disponibles para utilizar el sistema.

- **Cliente:** persona que utiliza el servicio de alquiler de vehículos.
- **Reserva:** registro que contiene el identificador, el cliente asociado, el vehículo, las fechas de inicio y fin y el estado.
- **Estados de reserva:** Confirmada, En curso, Completada y Cancelada.

## Capacidades generales de RentCar

- **CAP-01 — Gestión de reservas:** consulta de reservas, consulta de detalle y cancelación.

| **RF** | **CAP** | **DESCRIPCIÓN** | **ACTOR** | **OBSERVACIÓN** |
| ------ | ------- | --------------- | --------- | --------------- |
| RF-01 | CAP-01 | El sistema debe permitir al cliente consultar sus reservas. | Cliente | |
| RF-02 | CAP-01 | El sistema debe permitir al cliente consultar el detalle de una reserva mediante su identificador. | Cliente | |
| RF-03 | CAP-01 | El sistema debe permitir al cliente cancelar una reserva mediante su identificador, actualizando su estado a Cancelada. | Cliente | |

## Restricciones de alcance

- Los clientes y las reservas se encuentran registrados previamente.
- No se contempla el registro de clientes ni la creación de reservas.
- No se contempla la gestión de vehículos, pagos, reembolsos ni notificaciones.
- La gestión de credenciales y el ciclo de vida de las sesiones quedan fuera del alcance.
