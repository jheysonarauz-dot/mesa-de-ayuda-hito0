-- =============================================================================
-- Mesa de Ayuda - Consultas de los reportes y su comprobacion
--
-- Son las mismas consultas que ejecuta Data/ReporteRepositorioMySql.cs (los parametros @...
-- se envian desde C#). Ejecutar DESPUES de mesa_ayuda_final.sql. Solo lee datos; no modifica nada:
--     mysql -u USUARIO -p < Database/pruebas_reportes.sql
--
-- Cambie los valores de la seccion «Filtro» para probar otras combinaciones. Las tres comprobaciones
-- del final deben dar OK con cualquier filtro valido.
--
-- Reglas del filtro:
--   * Las fechas filtran por fecha de creacion; @hasta_exclusivo = «Hasta» + 1 dia (Hasta inclusivo).
--   * Los resumenes listan TODOS los tecnicos y TODAS las categorias (tambien sin tickets o inactivos);
--     el filtro solo cambia los tickets que se cuentan. Con @tecnico_id o @categoria_id solo se
--     devuelve ese tecnico o esa categoria.
--   * Los tickets sin asignar salen en el listado y en «sin_asignar» del resumen por categoria,
--     nunca como fila del resumen por tecnico.
-- =============================================================================

USE mesa_ayuda;
SET NAMES utf8mb4 COLLATE utf8mb4_unicode_ci;

-- ---------------------------------- Filtro (NULL = sin filtrar) ----------------------------------
SET @desde            = NULL;           -- ej. '2026-11-01'
SET @hasta_exclusivo  = NULL;           -- ej. '2026-12-01' (para Hasta = 2026-11-30)
SET @estado           = NULL;           -- 'Abierto' | 'En proceso' | 'Cerrado'
SET @categoria_id     = NULL;
SET @tecnico_id       = NULL;
SET @solo_sin_asignar = 0;              -- 1 = solo tickets sin tecnico
SET @prioridad        = NULL;           -- 'Baja' | 'Media' | 'Alta'

-- ------------------------------------ 1. Listado de tickets ------------------------------------
SELECT t.id, t.titulo, c.nombre AS categoria,
       te.nombre AS tecnico, te.especialidad,
       t.prioridad, t.estado, t.fecha_creacion, t.fecha_cierre
FROM tickets t
INNER JOIN categorias c ON c.id = t.categoria_id
LEFT JOIN tecnicos te ON te.id = t.tecnico_id
WHERE (@desde IS NULL OR t.fecha_creacion >= @desde)
  AND (@hasta_exclusivo IS NULL OR t.fecha_creacion < @hasta_exclusivo)
  AND (@estado IS NULL OR t.estado = @estado)
  AND (@categoria_id IS NULL OR t.categoria_id = @categoria_id)
  AND (@prioridad IS NULL OR t.prioridad = @prioridad)
  AND (@tecnico_id IS NULL OR t.tecnico_id = @tecnico_id)
  AND (@solo_sin_asignar = 0 OR t.tecnico_id IS NULL)
ORDER BY t.fecha_creacion ASC, t.id ASC;

-- ------------------------------- 2. Resumen por tecnico -------------------------------
SELECT te.id, te.nombre, te.especialidad, te.activo,
       COUNT(t.id) AS total,
       COALESCE(SUM(t.estado = 'Abierto'), 0) AS abiertos,
       COALESCE(SUM(t.estado = 'En proceso'), 0) AS en_proceso,
       COALESCE(SUM(t.estado = 'Cerrado'), 0) AS cerrados
FROM tecnicos te
LEFT JOIN tickets t ON t.tecnico_id = te.id
     AND @solo_sin_asignar = 0
     AND (@desde IS NULL OR t.fecha_creacion >= @desde)
     AND (@hasta_exclusivo IS NULL OR t.fecha_creacion < @hasta_exclusivo)
     AND (@estado IS NULL OR t.estado = @estado)
     AND (@categoria_id IS NULL OR t.categoria_id = @categoria_id)
     AND (@prioridad IS NULL OR t.prioridad = @prioridad)
WHERE (@tecnico_id IS NULL OR te.id = @tecnico_id)
GROUP BY te.id, te.nombre, te.especialidad, te.activo
ORDER BY te.nombre ASC, te.id ASC;

-- ------------------------------ 3. Resumen por categoria ------------------------------
SELECT c.id, c.nombre,
       COUNT(t.id) AS total,
       COALESCE(SUM(t.estado = 'Abierto'), 0) AS abiertos,
       COALESCE(SUM(t.estado = 'En proceso'), 0) AS en_proceso,
       COALESCE(SUM(t.estado = 'Cerrado'), 0) AS cerrados,
       COALESCE(SUM(t.id IS NOT NULL AND t.tecnico_id IS NULL), 0) AS sin_asignar
FROM categorias c
LEFT JOIN tickets t ON t.categoria_id = c.id
     AND (@desde IS NULL OR t.fecha_creacion >= @desde)
     AND (@hasta_exclusivo IS NULL OR t.fecha_creacion < @hasta_exclusivo)
     AND (@estado IS NULL OR t.estado = @estado)
     AND (@categoria_id IS NULL OR t.categoria_id = @categoria_id)
     AND (@prioridad IS NULL OR t.prioridad = @prioridad)
     AND (@tecnico_id IS NULL OR t.tecnico_id = @tecnico_id)
     AND (@solo_sin_asignar = 0 OR t.tecnico_id IS NULL)
WHERE (@categoria_id IS NULL OR c.id = @categoria_id)
GROUP BY c.id, c.nombre
ORDER BY c.nombre ASC, c.id ASC;

-- ------------------------------------ Comprobaciones ------------------------------------
-- Cada fila debe decir OK. Se calculan los mismos resumenes de arriba y se comparan con el listado
-- obtenido con el mismo filtro.
WITH lista AS (
    SELECT t.id, t.tecnico_id
    FROM tickets t
    WHERE (@desde IS NULL OR t.fecha_creacion >= @desde)
      AND (@hasta_exclusivo IS NULL OR t.fecha_creacion < @hasta_exclusivo)
      AND (@estado IS NULL OR t.estado = @estado)
      AND (@categoria_id IS NULL OR t.categoria_id = @categoria_id)
      AND (@prioridad IS NULL OR t.prioridad = @prioridad)
      AND (@tecnico_id IS NULL OR t.tecnico_id = @tecnico_id)
      AND (@solo_sin_asignar = 0 OR t.tecnico_id IS NULL)
),
res_tecnico AS (
    SELECT te.id, COUNT(t.id) AS total
    FROM tecnicos te
    LEFT JOIN tickets t ON t.tecnico_id = te.id
         AND @solo_sin_asignar = 0
         AND (@desde IS NULL OR t.fecha_creacion >= @desde)
         AND (@hasta_exclusivo IS NULL OR t.fecha_creacion < @hasta_exclusivo)
         AND (@estado IS NULL OR t.estado = @estado)
         AND (@categoria_id IS NULL OR t.categoria_id = @categoria_id)
         AND (@prioridad IS NULL OR t.prioridad = @prioridad)
    WHERE (@tecnico_id IS NULL OR te.id = @tecnico_id)
    GROUP BY te.id
),
res_categoria AS (
    SELECT c.id, COUNT(t.id) AS total,
           COALESCE(SUM(t.id IS NOT NULL AND t.tecnico_id IS NULL), 0) AS sin_asignar
    FROM categorias c
    LEFT JOIN tickets t ON t.categoria_id = c.id
         AND (@desde IS NULL OR t.fecha_creacion >= @desde)
         AND (@hasta_exclusivo IS NULL OR t.fecha_creacion < @hasta_exclusivo)
         AND (@estado IS NULL OR t.estado = @estado)
         AND (@categoria_id IS NULL OR t.categoria_id = @categoria_id)
         AND (@prioridad IS NULL OR t.prioridad = @prioridad)
         AND (@tecnico_id IS NULL OR t.tecnico_id = @tecnico_id)
         AND (@solo_sin_asignar = 0 OR t.tecnico_id IS NULL)
    WHERE (@categoria_id IS NULL OR c.id = @categoria_id)
    GROUP BY c.id
)
SELECT 'el resumen por categoria suma las filas del listado' AS comprobacion,
       IF((SELECT COUNT(*) FROM lista) = (SELECT SUM(total) FROM res_categoria), 'OK', 'FALLA') AS resultado
UNION ALL
SELECT 'los sin asignar del resumen por categoria coinciden con el listado',
       IF((SELECT COUNT(*) FROM lista WHERE tecnico_id IS NULL) = (SELECT SUM(sin_asignar) FROM res_categoria), 'OK', 'FALLA')
UNION ALL
SELECT 'el resumen por tecnico mas los sin asignar suman el listado',
       IF((SELECT COUNT(*) FROM lista) = COALESCE((SELECT SUM(total) FROM res_tecnico), 0)
                                        + (SELECT COUNT(*) FROM lista WHERE tecnico_id IS NULL), 'OK', 'FALLA')
UNION ALL
SELECT 'todos los tickets tienen un estado que los reportes reconocen',
       IF((SELECT COUNT(*) FROM tickets WHERE estado IS NULL
   OR estado NOT IN ('Abierto', 'En proceso', 'Cerrado')) = 0, 'OK', 'FALLA');
