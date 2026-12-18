# Justificación del diseño de la base de datos

## Entidades y por qué existen

| Tabla | Para qué sirve | Decisión de diseño |
|---|---|---|
| `categorias` | Clasificar los tickets | Tabla aparte (no un texto en el ticket) para que el nombre exista en un solo lugar. Al renombrar una categoría, todos sus tickets muestran el nombre nuevo porque las consultas lo obtienen con `JOIN`. |
| `tecnicos` | Personal que atiende | El nombre **no** es único: dos personas pueden llamarse igual y se distinguen por `id` (y por especialidad en pantalla). `activo` permite desactivar sin borrar, así que un técnico inactivo conserva sus tickets. |
| `tickets` | Solicitudes de soporte | `tecnico_id` admite `NULL` (sin asignar) y es una sola columna, lo que garantiza **un único responsable actual**. Asignar, retirar o cambiar es un `UPDATE` de esa columna: no se recrea el ticket ni se pierde información. |
| `cambios_estado` | Historial de estados | Tabla de solo agregado: nunca se edita ni se borra, por eso los cierres y reaperturas anteriores jamás se sobrescriben. |
| `comentarios` | Seguimiento de la atención | Separada del historial porque son cosas distintas: un comentario no cambia el estado y un cambio de estado exige un motivo. |

## Estado actual guardado en `tickets` y también en el historial

El estado vigente está en `tickets.estado` y cada cambio queda en `cambios_estado`. Es una duplicación controlada: guardar solo el historial obligaría a recorrerlo para cada listado, filtro y contador. Para que nunca se desincronicen, el cambio de estado se hace en **una sola transacción** (`UPDATE` del ticket + `INSERT` del cambio): si algo falla, no queda ninguno de los dos.

## Cierre y reapertura

- Un ticket cerrado tiene `fecha_cierre` y `nota_resolucion`; uno no cerrado tiene ambos en `NULL` (restricción `ck_tickets_cierre`).
- La fecha de cierre no puede ser anterior a la de creación (`ck_tickets_fechas`).
- Al reabrir se ponen en `NULL` ambos campos (se quita el cierre vigente) y el cierre anterior **permanece en `cambios_estado`**, con su fecha y su motivo.

## Reglas de conservación e integridad

- Todas las claves foráneas son `RESTRICT`. Por eso la base **rechaza**: borrar un ticket con historial o comentarios, borrar una categoría o un técnico en uso, y crear cambios o comentarios de tickets que no existen (no pueden quedar registros huérfanos).
- Un ticket sin historial ni comentarios sí se puede borrar.
- No se usa `ON DELETE CASCADE` a propósito: borrar un ticket no debe arrastrar su seguimiento en silencio.

## Qué valida la base y qué valida la aplicación

| Regla | Base de datos | Aplicación (C#) |
|---|---|---|
| Título, descripción, motivo y comentario no vacíos | `CHECK` con `TRIM` | Modelo y formularios, con mensajes comprensibles |
| Prioridad y estados permitidos | `CHECK ... IN (...)` | Enum / lista de valores permitidos |
| Estado anterior distinto del nuevo | `CHECK` | Explica por qué no se ejecutó el cambio |
| Cierre coherente (fecha y nota) | `CHECK` | Calcula la fecha en el servidor |
| Cambio de estado + historial atómicos | — | Transacción en el repositorio |
| Técnico inactivo no recibe asignaciones | — | Servicio (depende del estado actual del técnico) |
| Cerrar exige responsable activo | — | Servicio |
| Fechas asignadas automáticamente | Sin valor por defecto (si la app no la envía, falla) | `DateTime.Now` en el servidor; ningún formulario las pide |

Las reglas que dependen de **otra fila** (técnico activo, responsable al cerrar) no se pueden expresar con `CHECK`; se dejaron en el servicio en lugar de usar disparadores (*triggers*) para mantener toda la lógica de negocio en una sola capa, la misma que ya se defendió en el Hito 2.

## Tipos y tamaños

Las longitudes coinciden con las constantes del modelo C# (título 120, descripción 1000, nota y motivo 500). `utf8mb4` permite tildes, eñes y emojis. `activo` es `TINYINT(1)` porque MySQL no tiene un tipo booleano propio.

## Índices

`tickets(estado)`, `tickets(categoria_id)` y `tickets(tecnico_id)` aceleran los tres filtros del listado. `cambios_estado(ticket_id, fecha_cambio, id)` y `comentarios(ticket_id, fecha_comentario, id)` devuelven el historial y los comentarios de un ticket **ya en orden cronológico**.

## Normalización

Las tablas están en tercera forma normal: cada dato no clave depende solo de la clave de su tabla. La única duplicación deliberada es el estado vigente, explicada arriba.

## Datos de muestra (`mesa_ayuda_final.sql`)

Todos ficticios. Incluyen 48 tickets (suficientes para que los reportes ocupen varias páginas al imprimir) en los tres estados; 7 técnicos (dos con el mismo nombre, uno inactivo con tickets vivos y uno sin tickets); una categoría sin tickets; tickets sin responsable; tickets con comentarios pero sin cambios; y tres tickets cerrados, reabiertos y cerrados otra vez. Uno de los reabiertos quedó sin responsable porque su técnico estaba inactivo.

## Pruebas de integridad

[`Database/pruebas_integridad.sql`](../Database/pruebas_integridad.sql) intenta 19 operaciones que la base debe rechazar y 3 comprobaciones que deben funcionar sin dejar cambios. Además tiene una parte de solo lectura con 5 consultas de coherencia de los datos de muestra (transiciones de estado permitidas, historial encadenado, estado actual igual al último cambio, tickets cerrados con técnico y fechas posteriores a la creación) que deben devolver 0 filas. La base no valida las transiciones de estado: las comprueba la aplicación, y esta parte detecta datos que no las cumplan.

## Consultas de los reportes

[`Database/pruebas_reportes.sql`](../Database/pruebas_reportes.sql) contiene las tres consultas que ejecuta `Data/ReporteRepositorioMySql.cs` y comprobaciones de que sus resultados son coherentes entre sí.

| Consulta | Qué devuelve |
|---|---|
| Listado de tickets | Un ticket por fila con categoría, técnico y especialidad (si tiene), prioridad, estado y fechas |
| Resumen por técnico | Todos los técnicos (activos, inactivos y sin tickets) con total y cantidad por estado |
| Resumen por categoría | Todas las categorías con total, cantidad por estado y tickets sin asignar |

- El filtro combina con AND: fechas de creación (ambas inclusivas), estado, categoría, técnico, solo sin asignar y prioridad.
- El filtro cambia **qué tickets se cuentan**, no qué técnicos o categorías aparecen. Si se filtra por un técnico o una categoría, solo se devuelve ese.
- Los tickets sin asignar aparecen en el listado y en la columna `sin_asignar` del resumen por categoría, no como fila del resumen por técnico.
- Con «solo sin asignar», todos los técnicos aparecen con conteos en cero.
- Los técnicos inactivos conservan sus tickets en los reportes.
