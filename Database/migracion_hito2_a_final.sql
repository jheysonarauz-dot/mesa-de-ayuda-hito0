-- =============================================================================
-- Mesa de Ayuda - Migracion de la base del Hito 2 a la de la entrega final
--
-- Convierte la base "mesa_ayuda" del Hito 2 SIN perder sus datos:
--   * renombra proyectos -> categorias y tickets.proyecto_id -> categoria_id
--   * agrega el estado "En proceso", tickets.fecha_cierre y tickets.tecnico_id
--   * crea las tablas tecnicos, cambios_estado y comentarios
--   * registra en cambios_estado el cierre de cada ticket que ya estaba cerrado
--
-- ANTES DE EJECUTAR
--   1. Haga un respaldo:  mysqldump -u USUARIO -p mesa_ayuda > respaldo_hito2.sql
--   2. Ejecutelo UNA SOLA VEZ y completo. Si se ejecuta dos veces fallara en la primera
--      sentencia (la tabla "proyectos" ya no existe) y no cambiara nada.
--   3. Requiere MySQL 8.0.19 o superior, o MariaDB 10.5 o superior.
--
-- Supuesto sobre los datos antiguos: el Hito 2 no guardaba la fecha de cierre, asi que
-- para los tickets que ya estaban cerrados se usa su fecha de creacion como fecha de
-- cierre (es la unica fecha valida conocida; nunca queda anterior a la creacion).
-- =============================================================================

USE mesa_ayuda;
SET NAMES utf8mb4;

-- 1. proyectos -> categorias (las claves foraneas siguen a la tabla renombrada).
RENAME TABLE proyectos TO categorias;
ALTER TABLE categorias
    RENAME INDEX uq_proyectos_nombre TO uq_categorias_nombre,
    ADD CONSTRAINT ck_categorias_nombre CHECK (CHAR_LENGTH(TRIM(nombre)) > 0);

-- 2. Retirar las restricciones del Hito 2 que cambian de forma.
ALTER TABLE tickets
    DROP FOREIGN KEY fk_tickets_proyecto,
    DROP CONSTRAINT ck_tickets_estado,
    DROP CONSTRAINT ck_tickets_nota;

-- 3. tickets.proyecto_id -> categoria_id y columnas nuevas.
ALTER TABLE tickets
    RENAME COLUMN proyecto_id TO categoria_id,
    RENAME INDEX ix_tickets_proyecto TO ix_tickets_categoria,
    ADD COLUMN tecnico_id INT NULL AFTER categoria_id,
    ADD COLUMN fecha_cierre DATETIME NULL AFTER fecha_creacion;

-- Las fechas las asigna la aplicacion: se quita el valor por defecto de fecha_creacion.
ALTER TABLE tickets MODIFY COLUMN fecha_creacion DATETIME NOT NULL;

-- 4. Tablas nuevas.
CREATE TABLE IF NOT EXISTS tecnicos (
    id           INT          NOT NULL AUTO_INCREMENT,
    nombre       VARCHAR(100) NOT NULL,
    especialidad VARCHAR(80)  NOT NULL,
    activo       TINYINT(1)   NOT NULL DEFAULT 1,
    CONSTRAINT pk_tecnicos PRIMARY KEY (id),
    CONSTRAINT ck_tecnicos_nombre CHECK (CHAR_LENGTH(TRIM(nombre)) > 0),
    CONSTRAINT ck_tecnicos_especialidad CHECK (CHAR_LENGTH(TRIM(especialidad)) > 0),
    CONSTRAINT ck_tecnicos_activo CHECK (activo IN (0, 1)),
    INDEX ix_tecnicos_nombre (nombre)
) ENGINE = InnoDB;

-- 5. Datos de los tickets que ya estaban cerrados (antes de crear las restricciones nuevas).
UPDATE tickets SET fecha_cierre = fecha_creacion
WHERE estado = 'Cerrado' AND fecha_cierre IS NULL;

-- 6. Restricciones nuevas de tickets.
ALTER TABLE tickets
    ADD INDEX ix_tickets_tecnico (tecnico_id),
    ADD CONSTRAINT fk_tickets_categoria FOREIGN KEY (categoria_id) REFERENCES categorias (id)
        ON UPDATE RESTRICT ON DELETE RESTRICT,
    ADD CONSTRAINT fk_tickets_tecnico FOREIGN KEY (tecnico_id) REFERENCES tecnicos (id)
        ON UPDATE RESTRICT ON DELETE RESTRICT,
    ADD CONSTRAINT ck_tickets_titulo CHECK (CHAR_LENGTH(TRIM(titulo)) > 0),
    ADD CONSTRAINT ck_tickets_descripcion CHECK (CHAR_LENGTH(TRIM(descripcion)) > 0),
    ADD CONSTRAINT ck_tickets_estado CHECK (estado IN ('Abierto', 'En proceso', 'Cerrado')),
    ADD CONSTRAINT ck_tickets_cierre CHECK (
        (estado = 'Cerrado' AND fecha_cierre IS NOT NULL AND nota_resolucion IS NOT NULL)
        OR (estado <> 'Cerrado' AND fecha_cierre IS NULL AND nota_resolucion IS NULL)),
    ADD CONSTRAINT ck_tickets_fechas CHECK (fecha_cierre IS NULL OR fecha_cierre >= fecha_creacion);

-- 7. Historial y comentarios.
CREATE TABLE IF NOT EXISTS cambios_estado (
    id              INT          NOT NULL AUTO_INCREMENT,
    ticket_id       INT          NOT NULL,
    estado_anterior VARCHAR(10)  NOT NULL,
    estado_nuevo    VARCHAR(10)  NOT NULL,
    fecha_cambio    DATETIME     NOT NULL,
    motivo          VARCHAR(500) NOT NULL,
    CONSTRAINT pk_cambios_estado PRIMARY KEY (id),
    CONSTRAINT fk_cambios_ticket FOREIGN KEY (ticket_id) REFERENCES tickets (id)
        ON UPDATE RESTRICT ON DELETE RESTRICT,
    CONSTRAINT ck_cambios_anterior CHECK (estado_anterior IN ('Abierto', 'En proceso', 'Cerrado')),
    CONSTRAINT ck_cambios_nuevo CHECK (estado_nuevo IN ('Abierto', 'En proceso', 'Cerrado')),
    CONSTRAINT ck_cambios_distintos CHECK (estado_anterior <> estado_nuevo),
    CONSTRAINT ck_cambios_motivo CHECK (CHAR_LENGTH(TRIM(motivo)) > 0),
    INDEX ix_cambios_ticket (ticket_id, fecha_cambio, id)
) ENGINE = InnoDB;

CREATE TABLE IF NOT EXISTS comentarios (
    id               INT           NOT NULL AUTO_INCREMENT,
    ticket_id        INT           NOT NULL,
    texto            VARCHAR(1000) NOT NULL,
    fecha_comentario DATETIME      NOT NULL,
    CONSTRAINT pk_comentarios PRIMARY KEY (id),
    CONSTRAINT fk_comentarios_ticket FOREIGN KEY (ticket_id) REFERENCES tickets (id)
        ON UPDATE RESTRICT ON DELETE RESTRICT,
    CONSTRAINT ck_comentarios_texto CHECK (CHAR_LENGTH(TRIM(texto)) > 0),
    INDEX ix_comentarios_ticket (ticket_id, fecha_comentario, id)
) ENGINE = InnoDB;

-- 8. Cada ticket que ya estaba cerrado queda con su cambio Abierto -> Cerrado en el
--    historial; el motivo es la nota de resolucion que ya tenia.
INSERT INTO cambios_estado (ticket_id, estado_anterior, estado_nuevo, fecha_cambio, motivo)
SELECT t.id, 'Abierto', 'Cerrado', t.fecha_cierre, t.nota_resolucion
FROM tickets t
WHERE t.estado = 'Cerrado'
  AND NOT EXISTS (SELECT 1 FROM cambios_estado c WHERE c.ticket_id = t.id);

-- Verificacion rapida (resultados esperados para la base de muestra del Hito 2:
-- categorias 4, tickets 6, cambios_estado 2, tecnicos 0, comentarios 0).
SELECT 'categorias' AS tabla, COUNT(*) AS filas FROM categorias
UNION ALL SELECT 'tickets', COUNT(*) FROM tickets
UNION ALL SELECT 'cambios_estado', COUNT(*) FROM cambios_estado
UNION ALL SELECT 'tecnicos', COUNT(*) FROM tecnicos
UNION ALL SELECT 'comentarios', COUNT(*) FROM comentarios;
