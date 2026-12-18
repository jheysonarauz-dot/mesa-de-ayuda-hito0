-- =============================================================================
-- Mesa de Ayuda - Pruebas de integridad de la base de datos
--
-- Ejecutar DESPUES de mesa_ayuda_final.sql (usa sus datos de muestra) y con la opcion
-- que continua tras un error, para ver todos los resultados:
--     mysql -u USUARIO -p --force < Database/pruebas_integridad.sql
-- En HeidiSQL o Workbench, ejecute el script completo y revise los errores.
--
-- PARTE 1: cada una de las 19 sentencias debe FALLAR (la base rechaza el dato).
-- PARTE 2: las comprobaciones finales deben FUNCIONAR y no dejan cambios.
-- Ninguna sentencia de la parte 1 modifica datos: si alguna no falla, esa regla no esta
-- protegida por la base y hay que revisarla.
-- =============================================================================

USE mesa_ayuda;

-- ------------------------------- PARTE 1: deben fallar -------------------------------

-- 1. Ticket cerrado sin fecha de cierre.
INSERT INTO tickets (titulo, descripcion, categoria_id, prioridad, estado, fecha_creacion, nota_resolucion)
VALUES ('Prueba 1', 'Cerrado sin fecha de cierre', 1, 'Baja', 'Cerrado', '2026-12-01 09:00:00', 'Resuelto');

-- 2. Ticket abierto con fecha de cierre.
INSERT INTO tickets (titulo, descripcion, categoria_id, prioridad, estado, fecha_creacion, fecha_cierre)
VALUES ('Prueba 2', 'Abierto con fecha de cierre', 1, 'Baja', 'Abierto', '2026-12-01 09:00:00', '2026-12-02 09:00:00');

-- 3. Fecha de cierre anterior a la creacion.
INSERT INTO tickets (titulo, descripcion, categoria_id, prioridad, estado, fecha_creacion, fecha_cierre, nota_resolucion)
VALUES ('Prueba 3', 'Cierre anterior a la creacion', 1, 'Baja', 'Cerrado', '2026-12-05 09:00:00', '2026-12-01 09:00:00', 'Resuelto');

-- 4. Titulo formado solo por espacios.
INSERT INTO tickets (titulo, descripcion, categoria_id, prioridad, fecha_creacion)
VALUES ('    ', 'Titulo vacio', 1, 'Baja', '2026-12-01 09:00:00');

-- 5. Prioridad no permitida.
INSERT INTO tickets (titulo, descripcion, categoria_id, prioridad, fecha_creacion)
VALUES ('Prueba 5', 'Prioridad invalida', 1, 'Urgente', '2026-12-01 09:00:00');

-- 6. Estado no permitido.
INSERT INTO tickets (titulo, descripcion, categoria_id, prioridad, estado, fecha_creacion)
VALUES ('Prueba 6', 'Estado invalido', 1, 'Baja', 'Resuelto', '2026-12-01 09:00:00');

-- 7. Categoria inexistente.
INSERT INTO tickets (titulo, descripcion, categoria_id, prioridad, fecha_creacion)
VALUES ('Prueba 7', 'Categoria que no existe', 999, 'Baja', '2026-12-01 09:00:00');

-- 8. Tecnico inexistente.
INSERT INTO tickets (titulo, descripcion, categoria_id, tecnico_id, prioridad, fecha_creacion)
VALUES ('Prueba 8', 'Tecnico que no existe', 1, 999, 'Baja', '2026-12-01 09:00:00');

-- 9. Cambio de estado al mismo estado.
INSERT INTO cambios_estado (ticket_id, estado_anterior, estado_nuevo, fecha_cambio, motivo)
VALUES (1, 'En proceso', 'En proceso', '2026-12-10 10:00:00', 'Sin cambio real');

-- 10. Cambio de estado con motivo vacio.
INSERT INTO cambios_estado (ticket_id, estado_anterior, estado_nuevo, fecha_cambio, motivo)
VALUES (1, 'En proceso', 'Cerrado', '2026-12-10 10:00:00', '   ');

-- 11. Cambio de estado de un ticket inexistente (registro huerfano).
INSERT INTO cambios_estado (ticket_id, estado_anterior, estado_nuevo, fecha_cambio, motivo)
VALUES (999, 'Abierto', 'En proceso', '2026-12-10 10:00:00', 'Ticket inexistente');

-- 12. Comentario vacio.
INSERT INTO comentarios (ticket_id, texto, fecha_comentario)
VALUES (1, '   ', '2026-12-10 10:00:00');

-- 13. Comentario de un ticket inexistente (registro huerfano).
INSERT INTO comentarios (ticket_id, texto, fecha_comentario)
VALUES (999, 'Ticket inexistente', '2026-12-10 10:00:00');

-- 14. Borrar un ticket que tiene historial de cambios (ticket 10).
DELETE FROM tickets WHERE id = 10;

-- 15. Borrar un ticket que solo tiene comentarios (ticket 9).
DELETE FROM tickets WHERE id = 9;

-- 16. Borrar una categoria que tiene tickets.
DELETE FROM categorias WHERE id = 1;

-- 17. Borrar un tecnico que tiene tickets.
DELETE FROM tecnicos WHERE id = 1;

-- 18. Categoria con nombre repetido.
INSERT INTO categorias (nombre) VALUES ('Portal Académico');

-- 19. Valor de "activo" fuera de 0 y 1.
INSERT INTO tecnicos (nombre, especialidad, activo) VALUES ('Prueba', 'Redes', 2);

-- ------------------------- PARTE 2: deben funcionar (sin dejar cambios) -------------------------

START TRANSACTION;

-- Dos tecnicos con el mismo nombre estan permitidos (se distinguen por su identificador).
INSERT INTO tecnicos (nombre, especialidad) VALUES ('Luis Gómez', 'Redes');
SELECT id, nombre, especialidad FROM tecnicos WHERE nombre = 'Luis Gómez' ORDER BY id;

-- Un ticket sin historial ni comentarios (ticket 3) si se puede eliminar.
DELETE FROM tickets WHERE id = 3;
SELECT COUNT(*) AS ticket_3_existe FROM tickets WHERE id = 3;   -- 0

-- Renombrar una categoria se refleja en todos sus tickets, sin editarlos.
UPDATE categorias SET nombre = 'Portal Estudiantil' WHERE id = 1;
SELECT c.nombre AS categoria, COUNT(*) AS tickets
FROM tickets t JOIN categorias c ON c.id = t.categoria_id
WHERE c.id = 1 GROUP BY c.nombre;

ROLLBACK;   -- todo lo anterior se deshace

-- ------------------- PARTE 3: coherencia de los datos de muestra (solo lectura) -------------------
-- Cada consulta debe devolver 0 filas. La base no valida las transiciones de estado (eso lo hace la
-- aplicacion), por eso se comprueban aqui sobre el historial guardado.

-- A. Transiciones fuera de las permitidas (Abierto->En proceso, Abierto->Cerrado, En proceso->Cerrado, Cerrado->Abierto).
SELECT ticket_id, estado_anterior, estado_nuevo, fecha_cambio
FROM cambios_estado
WHERE (estado_anterior, estado_nuevo) NOT IN
      (('Abierto', 'En proceso'), ('Abierto', 'Cerrado'), ('En proceso', 'Cerrado'), ('Cerrado', 'Abierto'));

-- B. Historial encadenado: cada cambio parte del estado en que dejo el cambio anterior (el primero, de Abierto).
SELECT ticket_id, estado_anterior, fecha_cambio
FROM (SELECT ticket_id, estado_anterior, fecha_cambio,
             COALESCE(LAG(estado_nuevo) OVER (PARTITION BY ticket_id ORDER BY fecha_cambio, id), 'Abierto') AS previo
      FROM cambios_estado) h
WHERE estado_anterior <> previo;

-- C. Ticket cuyo estado actual no coincide con su ultimo cambio, o que no esta Abierto y no tiene historial.
SELECT t.id, t.estado
FROM tickets t
LEFT JOIN cambios_estado c ON c.ticket_id = t.id
     AND c.id = (SELECT x.id FROM cambios_estado x WHERE x.ticket_id = t.id ORDER BY x.fecha_cambio DESC, x.id DESC LIMIT 1)
WHERE t.estado <> COALESCE(c.estado_nuevo, 'Abierto');

-- D. Ticket cerrado sin tecnico asignado.
SELECT id FROM tickets WHERE estado = 'Cerrado' AND tecnico_id IS NULL;

-- E. Cambios o comentarios anteriores a la creacion del ticket.
SELECT 'cambio' AS tipo, c.ticket_id FROM cambios_estado c JOIN tickets t ON t.id = c.ticket_id WHERE c.fecha_cambio < t.fecha_creacion
UNION ALL
SELECT 'comentario', c.ticket_id FROM comentarios c JOIN tickets t ON t.id = c.ticket_id WHERE c.fecha_comentario < t.fecha_creacion;
