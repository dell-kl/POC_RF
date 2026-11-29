# Requerimientos No Funcionales

| **RNF** | **CAP** | **CATEGORÍA** | **MÉTRICA** |
| ------- | ------- | ------------- | ----------- |
| RNF-01 | CAP-01 | Seguridad | El 100 % de las operaciones de gestión de reservas debe requerir una identidad de cliente autenticada. |
| RNF-02 | CAP-01 | Eficiencia de desempeño | El 95 % de las operaciones de consulta debe responder en menos de 500 ms durante una prueba local de 100 solicitudes secuenciales con 10 reservas registradas. |
| RNF-03 | CAP-01 | Fiabilidad | El 100 % de las cancelaciones confirmadas como exitosas debe conservar el estado resultante al consultar nuevamente la reserva. |

