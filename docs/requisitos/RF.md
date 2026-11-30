# Requerimientos Funcionales

## Contexto del dominio

RentCar es una empresa de alquiler de vehículos que requiere un sistema para que sus clientes consulten y cancelen reservas existentes.

Para esta iniciativa se consideran reservas previamente registradas e identidades de clientes disponibles para utilizar el sistema.

- **Cliente:** persona que utiliza el servicio de alquiler de vehículos.
- **Reserva:** registro que contiene el identificador, el cliente asociado, el vehículo, las fechas de inicio y fin y el estado.
- **Estados de reserva:** Confirmada, En curso, Completada y Cancelada.

## Capacidades generales de RentCar

- **CAP-01 — Gestión de reservas:** consulta de reservas, consulta de detalle y cancelación. Reservacion de vehiculos.

| **RF** | **CAP** | **DESCRIPCIÓN** | **ACTOR** | **OBSERVACIÓN** |
| ------ | ------- | --------------- | --------- | --------------- |
| RF-01 | CAP-01 | El sistema debe permitir al cliente consultar sus reservas. | Cliente | |
| RF-02 | CAP-01 | El sistema debe permitir al cliente consultar el detalle de una reserva. | Cliente | |
| RF-03 | CAP-01 | El sistema debe permitir al cliente cancelar su reserva, actualizando su estado a Cancelada. | Cliente | |
 | RF-04| CAP-01 | El sistema debe permitir al cliente reservar su vehiculo | Cliente | 


- **CAP-02 - Registro Vehiculo:** : Registro de los vehiculos que seran usados para las reservas

| **RF** | **CAP** | **DESCRIPCIÓN** | **ACTOR** | **OBSERVACIÓN** |
| ------ | ------- | --------------- | --------- | --------------- |
| RF-05 | CAP-02 | El sistema debe permitir registrar el vehiculo con sus datos de arriendo. | Cliente | Los datos de arriendo/reserva pueden ser precio, marca, color, etc. Ingresar unos mas de ejemplo.|


## Restricciones de alcance

- Los clientes y las reservas se encuentran registrados previamente.
- No se contempla el registro de clientes.
- Los vehiculos se encuentran registrados previamente para las reservas.
- No se contempla la gestión de pagos, reembolsos ni notificaciones.
