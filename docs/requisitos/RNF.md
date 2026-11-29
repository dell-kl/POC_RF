# Requerimientos No Funcionales

| **RNF** | **CAP** | **CATEGORÍA** | **MÉTRICA** |
| ------- | ------- | ------------- | ----------- |
| RNF-01 | CAP-01 | Seguridad | El 100 % de las operaciones de gestión de reservas debe requerir una identidad de cliente autenticada. |
| RNF-02 | CAP-01 | Eficiencia de desempeño | El 95 % de las operaciones de consulta debe responder en menos de 500 ms durante una prueba local de 100 solicitudes secuenciales con 10 reservas registradas. |
| RNF-03 | CAP-01 | Fiabilidad | El 100 % de las cancelaciones confirmadas como exitosas debe conservar el estado resultante al consultar nuevamente la reserva. |

## Consideraciones para la revisión

- RNF-01: para esta iniciativa se utilizarán identidades de prueba; no se requiere implementar registro, inicio de sesión ni renovación de sesiones.
- RNF-02: el objetivo de rendimiento es una propuesta para el entorno local de la POC, no un compromiso de capacidad de producción.
- Las métricas se verificarán bajo las mismas condiciones de ejecución y con datos de prueba equivalentes.
