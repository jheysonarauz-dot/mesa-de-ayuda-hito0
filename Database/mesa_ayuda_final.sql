-- =============================================================================
-- Mesa de Ayuda (Entrega final) - Script de base de datos para MySQL / MariaDB
--
-- Crea la base de datos, las cinco tablas y los datos de muestra (ficticios).
-- Se puede ejecutar mas de una vez: no borra ni duplica datos existentes.
--
-- Tablas:
--   categorias      tipos de solicitud (antes "proyectos")
--   tecnicos        personal tecnico (activo / inactivo)
--   tickets         solicitudes de soporte; responsable actual opcional
--   cambios_estado  historial de cambios de estado (solo se agrega, no se edita)
--   comentarios     comentarios de atencion de cada ticket
--
-- Si ya tiene la base del Hito 2 y quiere conservar sus datos, NO use este
-- script: use Database/migracion_hito2_a_final.sql.
-- Requiere MySQL 8.0.16 o superior, o MariaDB 10.5 o superior (restricciones CHECK).
-- =============================================================================

CREATE DATABASE IF NOT EXISTS mesa_ayuda
    CHARACTER SET utf8mb4
    COLLATE utf8mb4_unicode_ci;

USE mesa_ayuda;
SET NAMES utf8mb4;

-- Categorias de los tickets. El nombre es unico y se muestra en todas las consultas
-- mediante JOIN, por eso renombrar una categoria se refleja en todos sus tickets.
CREATE TABLE IF NOT EXISTS categorias (
    id     INT         NOT NULL AUTO_INCREMENT,
    nombre VARCHAR(80) NOT NULL,
    CONSTRAINT pk_categorias PRIMARY KEY (id),
    CONSTRAINT uq_categorias_nombre UNIQUE (nombre),
    CONSTRAINT ck_categorias_nombre CHECK (CHAR_LENGTH(TRIM(nombre)) > 0)
) ENGINE = InnoDB;

-- Personal tecnico. El nombre NO es unico: dos personas pueden llamarse igual y se
-- distinguen por su identificador (y por su especialidad en las pantallas).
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

-- Tickets de soporte.
--   tecnico_id   NULL = sin asignar; un ticket tiene como maximo un responsable actual.
--   fecha_cierre solo existe mientras el ticket esta Cerrado (al reabrir se pone en NULL;
--                el cierre anterior queda registrado en cambios_estado).
--   Las fechas las asigna la aplicacion: no hay valor por defecto.
--   Las claves foraneas son RESTRICT: no se puede borrar una categoria o un tecnico en uso.
CREATE TABLE IF NOT EXISTS tickets (
    id              INT           NOT NULL AUTO_INCREMENT,
    titulo          VARCHAR(120)  NOT NULL,
    descripcion     VARCHAR(1000) NOT NULL,
    categoria_id    INT           NOT NULL,
    tecnico_id      INT           NULL,
    prioridad       VARCHAR(10)   NOT NULL,
    estado          VARCHAR(10)   NOT NULL DEFAULT 'Abierto',
    fecha_creacion  DATETIME      NOT NULL,
    fecha_cierre    DATETIME      NULL,
    nota_resolucion VARCHAR(500)  NULL,
    CONSTRAINT pk_tickets PRIMARY KEY (id),
    CONSTRAINT fk_tickets_categoria FOREIGN KEY (categoria_id) REFERENCES categorias (id)
        ON UPDATE RESTRICT ON DELETE RESTRICT,
    CONSTRAINT fk_tickets_tecnico FOREIGN KEY (tecnico_id) REFERENCES tecnicos (id)
        ON UPDATE RESTRICT ON DELETE RESTRICT,
    CONSTRAINT ck_tickets_titulo CHECK (CHAR_LENGTH(TRIM(titulo)) > 0),
    CONSTRAINT ck_tickets_descripcion CHECK (CHAR_LENGTH(TRIM(descripcion)) > 0),
    CONSTRAINT ck_tickets_prioridad CHECK (prioridad IN ('Baja', 'Media', 'Alta')),
    CONSTRAINT ck_tickets_estado CHECK (estado IN ('Abierto', 'En proceso', 'Cerrado')),
    CONSTRAINT ck_tickets_cierre CHECK (
        (estado = 'Cerrado' AND fecha_cierre IS NOT NULL AND nota_resolucion IS NOT NULL)
        OR (estado <> 'Cerrado' AND fecha_cierre IS NULL AND nota_resolucion IS NULL)),
    CONSTRAINT ck_tickets_fechas CHECK (fecha_cierre IS NULL OR fecha_cierre >= fecha_creacion),
    INDEX ix_tickets_estado (estado),
    INDEX ix_tickets_categoria (categoria_id),
    INDEX ix_tickets_tecnico (tecnico_id)
) ENGINE = InnoDB;

-- Historial de cambios de estado. Cada cambio posterior al estado inicial agrega una
-- fila con estado anterior, estado nuevo, fecha y motivo obligatorio. Nunca se edita ni
-- se borra. RESTRICT impide borrar un ticket que ya tiene historial.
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

-- Comentarios de atencion. No cambian el estado del ticket. RESTRICT impide borrar un
-- ticket que ya tiene comentarios.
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

-- =============================================================================
-- DATOS DE MUESTRA (ficticios; no identifican personas)
-- Cada bloque se inserta solo si su tabla está vacía, así que el script se puede
-- ejecutar más de una vez sin duplicar nada. Los identificadores van explícitos
-- para que las relaciones queden coherentes.
-- =============================================================================

-- Categorías (la 6 queda sin tickets a propósito: caso "sin coincidencias").
INSERT INTO categorias (id, nombre)
SELECT d.id, d.nombre
FROM (
    SELECT 1 AS id, 'Portal Académico' AS nombre
    UNION ALL
    SELECT 2, 'Sistema de Matrícula'
    UNION ALL
    SELECT 3, 'Biblioteca Digital'
    UNION ALL
    SELECT 4, 'Red del Laboratorio'
    UNION ALL
    SELECT 5, 'Correo Institucional'
    UNION ALL
    SELECT 6, 'Impresoras y Equipos'
) AS d
WHERE NOT EXISTS (SELECT 1 FROM categorias);

-- Técnicos: dos con el mismo nombre (3 y 4), uno inactivo (6) que conserva tickets,
-- y uno sin tickets (7).
INSERT INTO tecnicos (id, nombre, especialidad, activo)
SELECT d.id, d.nombre, d.especialidad, d.activo
FROM (
    SELECT 1 AS id, 'Carlos Mendoza' AS nombre, 'Redes' AS especialidad, 1 AS activo
    UNION ALL
    SELECT 2, 'Ana Rodríguez', 'Desarrollo web', 1
    UNION ALL
    SELECT 3, 'Luis Gómez', 'Bases de datos', 1
    UNION ALL
    SELECT 4, 'Luis Gómez', 'Soporte de equipos', 1
    UNION ALL
    SELECT 5, 'María Castillo', 'Redes', 1
    UNION ALL
    SELECT 6, 'Pedro Villarreal', 'Desarrollo web', 0
    UNION ALL
    SELECT 7, 'Sofía Herrera', 'Soporte de equipos', 1
) AS d
WHERE NOT EXISTS (SELECT 1 FROM tecnicos);

-- Tickets: 48 en total, en los tres estados, con y sin responsable.
INSERT INTO tickets (id, titulo, descripcion, categoria_id, tecnico_id, prioridad, estado, fecha_creacion, fecha_cierre, nota_resolucion)
SELECT d.id, d.titulo, d.descripcion, d.categoria_id, d.tecnico_id, d.prioridad, d.estado, d.fecha_creacion, d.fecha_cierre, d.nota_resolucion
FROM (
    SELECT 1 AS id, 'No carga la página de calificaciones' AS titulo, 'Al abrir la sección de calificaciones aparece una pantalla en blanco.' AS descripcion, 1 AS categoria_id, 6 AS tecnico_id, 'Media' AS prioridad, 'En proceso' AS estado, '2026-10-05 11:00:00' AS fecha_creacion, NULL AS fecha_cierre, NULL AS nota_resolucion
    UNION ALL
    SELECT 2, 'Error al iniciar sesión con usuario correcto', 'El portal indica credenciales inválidas aunque la clave fue restablecida hoy.', 1, 6, 'Alta', 'En proceso', '2026-10-07 04:00:00', NULL, NULL
    UNION ALL
    SELECT 3, 'Corregir el texto del menú principal', 'El menú muestra una palabra con error de ortografía.', 1, NULL, 'Alta', 'Abierto', '2026-10-08 04:00:00', NULL, NULL
    UNION ALL
    SELECT 4, 'El horario de clases no se descarga en PDF', 'El botón de descarga queda cargando y no genera el archivo.', 1, NULL, 'Baja', 'En proceso', '2026-10-09 14:00:00', NULL, NULL
    UNION ALL
    SELECT 5, 'Notificaciones duplicadas en el portal', 'Cada aviso de tareas aparece dos veces en la campana de notificaciones.', 1, 2, 'Baja', 'Abierto', '2026-10-10 16:00:00', NULL, NULL
    UNION ALL
    SELECT 6, 'Foto de perfil no se actualiza', 'Tras subir una imagen nueva el portal sigue mostrando la anterior.', 1, 6, 'Media', 'Abierto', '2026-10-12 04:00:00', NULL, NULL
    UNION ALL
    SELECT 7, 'Lentitud al abrir el calendario académico', 'El calendario tarda más de un minuto en mostrarse en horas pico.', 1, 6, 'Baja', 'Cerrado', '2026-10-13 07:00:00', '2026-11-26 15:02:00', 'Se corrigió la configuración y se verificó con la persona usuaria.'
    UNION ALL
    SELECT 8, 'Enlace roto en la sección de reglamentos', 'El enlace al reglamento estudiantil devuelve un error 404.', 1, NULL, 'Media', 'Abierto', '2026-10-14 09:00:00', NULL, NULL
    UNION ALL
    SELECT 9, 'Vista móvil con botones superpuestos', 'En celulares pequeños los botones de la barra inferior se encimaban.', 1, NULL, 'Baja', 'Abierto', '2026-10-15 17:00:00', NULL, NULL
    UNION ALL
    SELECT 10, 'No llega el correo de recuperación de clave', 'La persona usuaria solicita el restablecimiento y no recibe el mensaje.', 1, 2, 'Baja', 'Cerrado', '2026-10-17 01:00:00', '2026-12-09 06:32:00', 'Se ajustó el procedimiento y se dejó documentado para casos similares.'
    UNION ALL
    SELECT 11, 'Agregar el nuevo periodo al selector', 'El selector de periodos no muestra el periodo del próximo semestre.', 1, NULL, 'Media', 'Abierto', '2026-10-18 10:00:00', NULL, NULL
    UNION ALL
    SELECT 12, 'Error al confirmar la matrícula', 'El botón de confirmar no responde después de elegir las materias.', 2, 2, 'Media', 'En proceso', '2026-10-19 00:00:00', NULL, NULL
    UNION ALL
    SELECT 13, 'Imprimir comprobante de matrícula', 'No aparece la opción para descargar el comprobante en PDF.', 2, NULL, 'Media', 'Abierto', '2026-10-20 11:00:00', NULL, NULL
    UNION ALL
    SELECT 14, 'Materia con cupo lleno aparece disponible', 'Una materia sin cupos se puede seleccionar y luego rechaza la matrícula.', 2, 2, 'Media', 'Abierto', '2026-10-22 03:00:00', NULL, NULL
    UNION ALL
    SELECT 15, 'Conflicto de horario no se detecta', 'El sistema permite matricular dos materias con el mismo horario.', 2, 2, 'Alta', 'En proceso', '2026-10-23 05:00:00', NULL, NULL
    UNION ALL
    SELECT 16, 'Monto de la matrícula con diferencia', 'El total mostrado no coincide con el recibo emitido por tesorería.', 2, 3, 'Media', 'Cerrado', '2026-10-24 03:00:00', '2026-12-09 13:56:00', 'Se restableció el servicio y se realizaron pruebas satisfactorias.'
    UNION ALL
    SELECT 17, 'No se puede retirar una materia', 'La opción de retiro muestra un error al intentar guardar el cambio.', 2, 2, 'Alta', 'En proceso', '2026-10-25 13:00:00', NULL, NULL
    UNION ALL
    SELECT 18, 'Prerrequisitos mal validados', 'Se bloquea una materia cuyos prerrequisitos ya fueron aprobados.', 2, 2, 'Baja', 'Cerrado', '2026-10-26 07:00:00', '2026-12-10 13:06:00', 'Se corrigió la configuración y se verificó con la persona usuaria.'
    UNION ALL
    SELECT 19, 'Sesión se cierra durante el pago', 'La sesión expira a los pocos minutos y se pierde la selección de materias.', 2, 3, 'Baja', 'En proceso', '2026-10-28 04:00:00', NULL, NULL
    UNION ALL
    SELECT 20, 'Nombres de materias con acentos dañados', 'Los nombres con tilde aparecen con caracteres extraños.', 2, 3, 'Media', 'Abierto', '2026-10-29 05:00:00', NULL, NULL
    UNION ALL
    SELECT 21, 'Fecha límite de matrícula incorrecta', 'La pantalla informa una fecha límite distinta a la del calendario oficial.', 2, NULL, 'Alta', 'Abierto', '2026-10-30 14:00:00', NULL, NULL
    UNION ALL
    SELECT 22, 'Actualizar el catálogo de libros', 'Faltan los libros nuevos del segundo semestre en el buscador.', 3, 3, 'Baja', 'Abierto', '2026-10-31 15:00:00', NULL, NULL
    UNION ALL
    SELECT 23, 'El buscador no encuentra títulos con tilde', 'Al buscar con tildes no aparecen resultados que sí existen.', 3, 2, 'Alta', 'En proceso', '2026-11-01 21:00:00', NULL, NULL
    UNION ALL
    SELECT 24, 'Préstamo digital no se renueva', 'La opción de renovar el préstamo queda deshabilitada antes del vencimiento.', 3, 3, 'Media', 'Cerrado', '2026-11-03 00:00:00', '2026-12-10 14:51:00', 'Se restableció el servicio y se realizaron pruebas satisfactorias.'
    UNION ALL
    SELECT 25, 'Visor de PDF muestra páginas en blanco', 'Algunos libros se abren con páginas vacías en el visor integrado.', 3, 2, 'Media', 'En proceso', '2026-11-04 00:00:00', NULL, NULL
    UNION ALL
    SELECT 26, 'Acceso externo a bases de datos falla', 'El enlace a la base de revistas científicas pide credenciales que no existen.', 3, 3, 'Media', 'Cerrado', '2026-11-05 07:00:00', '2026-12-01 00:16:00', 'Se restableció el servicio y se realizaron pruebas satisfactorias.'
    UNION ALL
    SELECT 27, 'Duplicados en el catálogo', 'Varios libros aparecen repetidos con distinto código.', 3, NULL, 'Media', 'Abierto', '2026-11-06 22:00:00', NULL, NULL
    UNION ALL
    SELECT 28, 'Reserva de sala de estudio sin confirmación', 'Al reservar una sala no llega el correo de confirmación.', 3, NULL, 'Baja', 'Abierto', '2026-11-07 12:00:00', NULL, NULL
    UNION ALL
    SELECT 29, 'Imágenes de portada no cargan', 'Las portadas de los libros nuevos aparecen como un cuadro gris.', 3, 3, 'Baja', 'Abierto', '2026-11-08 22:00:00', NULL, NULL
    UNION ALL
    SELECT 30, 'Estadísticas de préstamos incompletas', 'El reporte mensual omite los préstamos del último fin de semana.', 3, 3, 'Media', 'Cerrado', '2026-11-10 11:00:00', '2026-12-10 00:27:00', 'Se aplicó la actualización y se comprobó el funcionamiento.'
    UNION ALL
    SELECT 31, 'Conexión lenta en el laboratorio 2', 'Los equipos tardan mucho en abrir las páginas durante las clases.', 4, 5, 'Baja', 'Cerrado', '2026-11-11 16:00:00', '2026-12-14 07:45:00', 'Se aplicó la actualización y se comprobó el funcionamiento.'
    UNION ALL
    SELECT 32, 'Sin internet en el laboratorio 1', 'Ningún equipo obtiene dirección IP al iniciar la clase.', 4, 1, 'Alta', 'En proceso', '2026-11-13 02:00:00', NULL, NULL
    UNION ALL
    SELECT 33, 'Cable de red dañado en el puesto 7', 'El equipo del puesto 7 pierde la conexión al mover el cable.', 4, 5, 'Media', 'Cerrado', '2026-11-14 12:00:00', '2026-12-09 16:20:00', 'Se corrigió la configuración y se verificó con la persona usuaria.'
    UNION ALL
    SELECT 34, 'Punto de acceso inalámbrico sin señal', 'El punto de acceso del pasillo no emite señal desde ayer.', 4, 4, 'Media', 'En proceso', '2026-11-15 00:00:00', NULL, NULL
    UNION ALL
    SELECT 35, 'Impresora de red no responde', 'La impresora del laboratorio no aparece disponible para los equipos.', 4, 5, 'Baja', 'Abierto', '2026-11-16 11:00:00', NULL, NULL
    UNION ALL
    SELECT 36, 'Conmutador se reinicia solo', 'El conmutador principal se reinicia varias veces al día.', 4, 4, 'Baja', 'Cerrado', '2026-11-17 13:00:00', '2026-12-09 11:01:00', 'Se aplicó la actualización y se comprobó el funcionamiento.'
    UNION ALL
    SELECT 37, 'Bloqueo indebido de un sitio educativo', 'El filtro de contenido bloquea una plataforma usada en clases.', 4, 1, 'Baja', 'Cerrado', '2026-11-18 19:00:00', '2026-11-30 01:29:00', 'Se restableció el servicio y se realizaron pruebas satisfactorias.'
    UNION ALL
    SELECT 38, 'Dirección IP duplicada en el laboratorio', 'Dos equipos reciben la misma dirección y se cortan entre sí.', 4, 1, 'Baja', 'Abierto', '2026-11-19 20:00:00', NULL, NULL
    UNION ALL
    SELECT 39, 'Instalar nuevo punto de red', 'Se necesita un punto de red adicional para el escritorio del docente.', 4, NULL, 'Media', 'Abierto', '2026-11-21 15:00:00', NULL, NULL
    UNION ALL
    SELECT 40, 'Velocidad inferior a la contratada', 'Una prueba de velocidad muestra menos de la mitad del servicio contratado.', 4, 5, 'Media', 'En proceso', '2026-11-23 02:00:00', NULL, NULL
    UNION ALL
    SELECT 41, 'No se pueden enviar correos con adjuntos', 'Los mensajes con archivos mayores a 5 MB rebotan sin explicación.', 5, 1, 'Media', 'En proceso', '2026-11-24 04:00:00', NULL, NULL
    UNION ALL
    SELECT 42, 'Buzón lleno sin motivo aparente', 'El correo indica buzón lleno pero casi no tiene mensajes.', 5, 1, 'Media', 'Cerrado', '2026-11-25 03:00:00', '2026-12-14 02:16:00', 'Se aplicó la actualización y se comprobó el funcionamiento.'
    UNION ALL
    SELECT 43, 'Correos legítimos llegan a la carpeta de spam', 'Mensajes de la coordinación llegan marcados como correo no deseado.', 5, NULL, 'Media', 'Abierto', '2026-11-26 09:00:00', NULL, NULL
    UNION ALL
    SELECT 44, 'Alta de cuenta para docente nuevo', 'Se solicita crear la cuenta institucional de un docente contratado.', 5, 5, 'Media', 'Cerrado', '2026-11-27 10:00:00', '2026-12-10 07:01:00', 'Se corrigió la configuración y se verificó con la persona usuaria.'
    UNION ALL
    SELECT 45, 'Lista de distribución desactualizada', 'La lista de correos del tercer año incluye personas que ya egresaron.', 5, 4, 'Media', 'Abierto', '2026-11-28 14:00:00', NULL, NULL
    UNION ALL
    SELECT 46, 'Calendario no sincroniza con el celular', 'Los eventos creados en el correo no aparecen en el teléfono.', 5, 5, 'Alta', 'En proceso', '2026-11-30 11:00:00', NULL, NULL
    UNION ALL
    SELECT 47, 'Firma institucional con logo roto', 'La imagen del logo no se ve en los mensajes enviados.', 5, NULL, 'Alta', 'Abierto', '2026-12-01 09:00:00', NULL, NULL
    UNION ALL
    SELECT 48, 'Recuperación de cuenta bloqueada', 'La cuenta fue bloqueada tras varios intentos fallidos de ingreso.', 5, 1, 'Baja', 'Cerrado', '2026-12-02 06:00:00', '2026-12-09 11:43:00', 'Se aplicó la actualización y se comprobó el funcionamiento.'
) AS d
WHERE NOT EXISTS (SELECT 1 FROM tickets);

-- Historial de cambios de estado: incluye cierres, reaperturas y cierres repetidos.
INSERT INTO cambios_estado (ticket_id, estado_anterior, estado_nuevo, fecha_cambio, motivo)
SELECT d.ticket_id, d.estado_anterior, d.estado_nuevo, d.fecha_cambio, d.motivo
FROM (
    SELECT 1 AS ticket_id, 'Abierto' AS estado_anterior, 'En proceso' AS estado_nuevo, '2026-12-09 16:03:00' AS fecha_cambio, 'Se inicia la atención del caso.' AS motivo
    UNION ALL
    SELECT 2, 'Abierto', 'En proceso', '2026-11-16 11:21:00', 'Se comienza el diagnóstico del problema.'
    UNION ALL
    SELECT 4, 'Abierto', 'En proceso', '2026-10-31 16:10:00', 'Se asigna prioridad de atención y se inicia la revisión.'
    UNION ALL
    SELECT 4, 'En proceso', 'Cerrado', '2026-11-11 13:06:00', 'Se aplicó la actualización y se comprobó el funcionamiento.'
    UNION ALL
    SELECT 4, 'Cerrado', 'Abierto', '2026-12-06 06:57:00', 'El problema persiste después del cierre; se requiere una nueva revisión.'
    UNION ALL
    SELECT 4, 'Abierto', 'En proceso', '2026-12-06 07:27:00', 'Se retoma la atención del caso reabierto.'
    UNION ALL
    SELECT 7, 'Abierto', 'En proceso', '2026-11-22 10:44:00', 'Se recibió la información necesaria y se empieza el trabajo.'
    UNION ALL
    SELECT 7, 'En proceso', 'Cerrado', '2026-11-26 15:02:00', 'Se corrigió la configuración y se verificó con la persona usuaria.'
    UNION ALL
    SELECT 10, 'Abierto', 'En proceso', '2026-11-11 11:33:00', 'Se inicia la atención del caso.'
    UNION ALL
    SELECT 10, 'En proceso', 'Cerrado', '2026-11-14 17:35:00', 'El problema quedó resuelto y la persona usuaria confirmó la solución.'
    UNION ALL
    SELECT 10, 'Cerrado', 'Abierto', '2026-11-16 20:41:00', 'La persona usuaria informa que la falla volvió a presentarse.'
    UNION ALL
    SELECT 10, 'Abierto', 'En proceso', '2026-11-16 21:11:00', 'Se retoma la atención del caso reabierto.'
    UNION ALL
    SELECT 10, 'En proceso', 'Cerrado', '2026-12-09 06:32:00', 'Se ajustó el procedimiento y se dejó documentado para casos similares.'
    UNION ALL
    SELECT 12, 'Abierto', 'En proceso', '2026-11-02 11:05:00', 'Se inicia la atención del caso.'
    UNION ALL
    SELECT 15, 'Abierto', 'En proceso', '2026-11-12 01:32:00', 'Se comienza el diagnóstico del problema.'
    UNION ALL
    SELECT 16, 'Abierto', 'En proceso', '2026-10-30 23:41:00', 'Se recibió la información necesaria y se empieza el trabajo.'
    UNION ALL
    SELECT 16, 'En proceso', 'Cerrado', '2026-12-09 13:56:00', 'Se restableció el servicio y se realizaron pruebas satisfactorias.'
    UNION ALL
    SELECT 17, 'Abierto', 'En proceso', '2026-11-19 03:26:00', 'Se inicia la atención del caso.'
    UNION ALL
    SELECT 18, 'Abierto', 'En proceso', '2026-11-01 03:52:00', 'Se comienza el diagnóstico del problema.'
    UNION ALL
    SELECT 18, 'En proceso', 'Cerrado', '2026-11-24 05:46:00', 'Se corrigió la configuración y se verificó con la persona usuaria.'
    UNION ALL
    SELECT 18, 'Cerrado', 'Abierto', '2026-12-04 03:01:00', 'Se detectó que la solución aplicada fue parcial.'
    UNION ALL
    SELECT 18, 'Abierto', 'En proceso', '2026-12-04 03:31:00', 'Se retoma la atención del caso reabierto.'
    UNION ALL
    SELECT 18, 'En proceso', 'Cerrado', '2026-12-10 13:06:00', 'Se corrigió la configuración y se verificó con la persona usuaria.'
    UNION ALL
    SELECT 19, 'Abierto', 'En proceso', '2026-11-25 08:44:00', 'Se recibió la información necesaria y se empieza el trabajo.'
    UNION ALL
    SELECT 19, 'En proceso', 'Cerrado', '2026-12-08 05:29:00', 'Se corrigió la configuración y se verificó con la persona usuaria.'
    UNION ALL
    SELECT 19, 'Cerrado', 'Abierto', '2026-12-11 21:40:00', 'El problema persiste después del cierre; se requiere una nueva revisión.'
    UNION ALL
    SELECT 19, 'Abierto', 'En proceso', '2026-12-11 22:10:00', 'Se retoma la atención del caso reabierto.'
    UNION ALL
    SELECT 23, 'Abierto', 'En proceso', '2026-11-05 16:48:00', 'Se recibió la información necesaria y se empieza el trabajo.'
    UNION ALL
    SELECT 24, 'Abierto', 'En proceso', '2026-11-22 09:28:00', 'Se asigna prioridad de atención y se inicia la revisión.'
    UNION ALL
    SELECT 24, 'En proceso', 'Cerrado', '2026-12-10 14:51:00', 'Se restableció el servicio y se realizaron pruebas satisfactorias.'
    UNION ALL
    SELECT 25, 'Abierto', 'En proceso', '2026-11-13 14:39:00', 'Se recibió la información necesaria y se empieza el trabajo.'
    UNION ALL
    SELECT 26, 'Abierto', 'En proceso', '2026-11-13 08:30:00', 'Se inicia la atención del caso.'
    UNION ALL
    SELECT 26, 'En proceso', 'Cerrado', '2026-12-01 00:16:00', 'Se restableció el servicio y se realizaron pruebas satisfactorias.'
    UNION ALL
    SELECT 30, 'Abierto', 'En proceso', '2026-11-29 03:41:00', 'Se asigna prioridad de atención y se inicia la revisión.'
    UNION ALL
    SELECT 30, 'En proceso', 'Cerrado', '2026-12-10 00:27:00', 'Se aplicó la actualización y se comprobó el funcionamiento.'
    UNION ALL
    SELECT 31, 'Abierto', 'En proceso', '2026-11-27 13:22:00', 'Se asigna prioridad de atención y se inicia la revisión.'
    UNION ALL
    SELECT 31, 'En proceso', 'Cerrado', '2026-12-14 07:45:00', 'Se aplicó la actualización y se comprobó el funcionamiento.'
    UNION ALL
    SELECT 32, 'Abierto', 'En proceso', '2026-12-08 21:14:00', 'Se comienza el diagnóstico del problema.'
    UNION ALL
    SELECT 33, 'Abierto', 'En proceso', '2026-12-01 09:33:00', 'Se comienza el diagnóstico del problema.'
    UNION ALL
    SELECT 33, 'En proceso', 'Cerrado', '2026-12-09 16:20:00', 'Se corrigió la configuración y se verificó con la persona usuaria.'
    UNION ALL
    SELECT 34, 'Abierto', 'En proceso', '2026-11-24 03:39:00', 'Se comienza el diagnóstico del problema.'
    UNION ALL
    SELECT 36, 'Abierto', 'En proceso', '2026-11-20 05:37:00', 'Se inicia la atención del caso.'
    UNION ALL
    SELECT 36, 'En proceso', 'Cerrado', '2026-11-27 21:36:00', 'El problema quedó resuelto y la persona usuaria confirmó la solución.'
    UNION ALL
    SELECT 36, 'Cerrado', 'Abierto', '2026-12-05 09:45:00', 'El problema persiste después del cierre; se requiere una nueva revisión.'
    UNION ALL
    SELECT 36, 'Abierto', 'En proceso', '2026-12-05 10:15:00', 'Se retoma la atención del caso reabierto.'
    UNION ALL
    SELECT 36, 'En proceso', 'Cerrado', '2026-12-09 11:01:00', 'Se aplicó la actualización y se comprobó el funcionamiento.'
    UNION ALL
    SELECT 37, 'Abierto', 'En proceso', '2026-11-21 10:12:00', 'Se recibió la información necesaria y se empieza el trabajo.'
    UNION ALL
    SELECT 37, 'En proceso', 'Cerrado', '2026-11-30 01:29:00', 'Se restableció el servicio y se realizaron pruebas satisfactorias.'
    UNION ALL
    SELECT 40, 'Abierto', 'En proceso', '2026-11-24 18:42:00', 'Se asigna prioridad de atención y se inicia la revisión.'
    UNION ALL
    SELECT 41, 'Abierto', 'En proceso', '2026-12-13 08:02:00', 'Se asigna prioridad de atención y se inicia la revisión.'
    UNION ALL
    SELECT 42, 'Abierto', 'En proceso', '2026-12-11 02:16:00', 'Se inicia la atención del caso.'
    UNION ALL
    SELECT 42, 'En proceso', 'Cerrado', '2026-12-14 02:16:00', 'Se aplicó la actualización y se comprobó el funcionamiento.'
    UNION ALL
    SELECT 44, 'Abierto', 'En proceso', '2026-11-30 01:02:00', 'Se inicia la atención del caso.'
    UNION ALL
    SELECT 44, 'En proceso', 'Cerrado', '2026-12-10 07:01:00', 'Se corrigió la configuración y se verificó con la persona usuaria.'
    UNION ALL
    SELECT 46, 'Abierto', 'En proceso', '2026-12-02 20:10:00', 'Se asigna prioridad de atención y se inicia la revisión.'
    UNION ALL
    SELECT 46, 'En proceso', 'Cerrado', '2026-12-05 07:24:00', 'Se restableció el servicio y se realizaron pruebas satisfactorias.'
    UNION ALL
    SELECT 46, 'Cerrado', 'Abierto', '2026-12-07 00:40:00', 'El problema persiste después del cierre; se requiere una nueva revisión.'
    UNION ALL
    SELECT 46, 'Abierto', 'En proceso', '2026-12-07 01:10:00', 'Se retoma la atención del caso reabierto.'
    UNION ALL
    SELECT 48, 'Abierto', 'En proceso', '2026-12-02 23:51:00', 'Se asigna prioridad de atención y se inicia la revisión.'
    UNION ALL
    SELECT 48, 'En proceso', 'Cerrado', '2026-12-09 11:43:00', 'Se aplicó la actualización y se comprobó el funcionamiento.'
) AS d
WHERE NOT EXISTS (SELECT 1 FROM cambios_estado);

-- Comentarios de atención (algunos tickets tienen comentarios y ningún cambio de estado).
INSERT INTO comentarios (ticket_id, texto, fecha_comentario)
SELECT d.ticket_id, d.texto, d.fecha_comentario
FROM (
    SELECT 1 AS ticket_id, 'Se coordinó una visita al laboratorio para revisar físicamente el equipo.' AS texto, '2026-11-17 20:57:00' AS fecha_comentario
    UNION ALL
    SELECT 1, 'Se verificó el funcionamiento luego del cambio y no se observaron nuevos errores.', '2026-12-05 09:36:00'
    UNION ALL
    SELECT 2, 'Se revisó el equipo y se tomaron capturas del error para el análisis.', '2026-11-18 02:02:00'
    UNION ALL
    SELECT 4, 'Se verificó el funcionamiento luego del cambio y no se observaron nuevos errores.', '2026-11-30 13:54:00'
    UNION ALL
    SELECT 4, 'Se revisó el equipo y se tomaron capturas del error para el análisis.', '2026-12-12 07:57:00'
    UNION ALL
    SELECT 9, 'Se escaló la revisión al proveedor del servicio.', '2026-11-11 02:45:00'
    UNION ALL
    SELECT 9, 'Se coordinó una visita al laboratorio para revisar físicamente el equipo.', '2026-12-05 08:51:00'
    UNION ALL
    SELECT 10, 'Se verificó el funcionamiento luego del cambio y no se observaron nuevos errores.', '2026-11-28 03:50:00'
    UNION ALL
    SELECT 10, 'Se revisó el equipo y se tomaron capturas del error para el análisis.', '2026-12-05 03:07:00'
    UNION ALL
    SELECT 12, 'Se probó el procedimiento en otro equipo y el resultado fue el mismo.', '2026-11-27 23:54:00'
    UNION ALL
    SELECT 12, 'Se verificó el funcionamiento luego del cambio y no se observaron nuevos errores.', '2026-12-10 17:25:00'
    UNION ALL
    SELECT 12, 'Se coordinó una visita al laboratorio para revisar físicamente el equipo.', '2026-12-11 17:24:00'
    UNION ALL
    SELECT 14, 'Se contactó a la persona usuaria para confirmar los detalles del problema.', '2026-11-07 01:41:00'
    UNION ALL
    SELECT 14, 'Se solicitó información adicional y se está a la espera de respuesta.', '2026-11-08 07:34:00'
    UNION ALL
    SELECT 14, 'Se escaló la revisión al proveedor del servicio.', '2026-11-15 03:05:00'
    UNION ALL
    SELECT 15, 'Se coordinó una visita al laboratorio para revisar físicamente el equipo.', '2026-11-17 08:28:00'
    UNION ALL
    SELECT 15, 'Se verificó el funcionamiento luego del cambio y no se observaron nuevos errores.', '2026-11-18 19:42:00'
    UNION ALL
    SELECT 15, 'Se contactó a la persona usuaria para confirmar los detalles del problema.', '2026-12-01 19:12:00'
    UNION ALL
    SELECT 17, 'Se solicitó información adicional y se está a la espera de respuesta.', '2026-11-06 01:27:00'
    UNION ALL
    SELECT 17, 'Se escaló la revisión al proveedor del servicio.', '2026-11-14 03:27:00'
    UNION ALL
    SELECT 17, 'Se contactó a la persona usuaria para confirmar los detalles del problema.', '2026-12-06 13:09:00'
    UNION ALL
    SELECT 18, 'Se escaló la revisión al proveedor del servicio.', '2026-11-03 22:05:00'
    UNION ALL
    SELECT 18, 'Se solicitó información adicional y se está a la espera de respuesta.', '2026-11-10 10:20:00'
    UNION ALL
    SELECT 19, 'Se probó el procedimiento en otro equipo y el resultado fue el mismo.', '2026-12-03 19:41:00'
    UNION ALL
    SELECT 19, 'Se verificó el funcionamiento luego del cambio y no se observaron nuevos errores.', '2026-12-09 13:38:00'
    UNION ALL
    SELECT 23, 'Se escaló la revisión al proveedor del servicio.', '2026-11-05 01:49:00'
    UNION ALL
    SELECT 25, 'Se coordinó una visita al laboratorio para revisar físicamente el equipo.', '2026-11-08 16:40:00'
    UNION ALL
    SELECT 25, 'Se contactó a la persona usuaria para confirmar los detalles del problema.', '2026-12-01 13:18:00'
    UNION ALL
    SELECT 28, 'Se verificó el funcionamiento luego del cambio y no se observaron nuevos errores.', '2026-12-06 10:02:00'
    UNION ALL
    SELECT 31, 'Se revisó el equipo y se tomaron capturas del error para el análisis.', '2026-11-22 23:44:00'
    UNION ALL
    SELECT 31, 'Se verificó el funcionamiento luego del cambio y no se observaron nuevos errores.', '2026-11-27 15:05:00'
    UNION ALL
    SELECT 32, 'Se escaló la revisión al proveedor del servicio.', '2026-12-12 17:12:00'
    UNION ALL
    SELECT 33, 'Se verificó el funcionamiento luego del cambio y no se observaron nuevos errores.', '2026-11-23 20:26:00'
    UNION ALL
    SELECT 33, 'Se aplicó una solución temporal mientras se prepara la corrección definitiva.', '2026-12-01 13:18:00'
    UNION ALL
    SELECT 34, 'Se solicitó información adicional y se está a la espera de respuesta.', '2026-12-02 02:10:00'
    UNION ALL
    SELECT 34, 'Se revisó el equipo y se tomaron capturas del error para el análisis.', '2026-12-05 01:27:00'
    UNION ALL
    SELECT 36, 'La persona usuaria confirmó que el problema ocurre solo en ciertos horarios.', '2026-11-24 11:34:00'
    UNION ALL
    SELECT 38, 'La persona usuaria confirmó que el problema ocurre solo en ciertos horarios.', '2026-11-23 23:48:00'
    UNION ALL
    SELECT 38, 'La persona usuaria confirmó que el problema ocurre solo en ciertos horarios.', '2026-12-07 02:21:00'
    UNION ALL
    SELECT 40, 'Se revisó el equipo y se tomaron capturas del error para el análisis.', '2026-12-02 21:23:00'
    UNION ALL
    SELECT 40, 'La persona usuaria confirmó que el problema ocurre solo en ciertos horarios.', '2026-12-06 07:27:00'
    UNION ALL
    SELECT 41, 'Se contactó a la persona usuaria para confirmar los detalles del problema.', '2026-11-26 08:39:00'
    UNION ALL
    SELECT 41, 'Se probó el procedimiento en otro equipo y el resultado fue el mismo.', '2026-12-09 02:37:00'
    UNION ALL
    SELECT 43, 'La persona usuaria confirmó que el problema ocurre solo en ciertos horarios.', '2026-12-06 18:36:00'
    UNION ALL
    SELECT 46, 'Se contactó a la persona usuaria para confirmar los detalles del problema.', '2026-12-03 17:44:00'
    UNION ALL
    SELECT 46, 'Se verificó el funcionamiento luego del cambio y no se observaron nuevos errores.', '2026-12-10 07:33:00'
    UNION ALL
    SELECT 46, 'Se verificó el funcionamiento luego del cambio y no se observaron nuevos errores.', '2026-12-11 20:33:00'
) AS d
WHERE NOT EXISTS (SELECT 1 FROM comentarios);

