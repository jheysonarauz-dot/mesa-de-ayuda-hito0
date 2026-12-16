# Diagrama de la base de datos

Base de datos `mesa_ayuda` (MySQL / MariaDB). Script de creación: [`Database/mesa_ayuda_final.sql`](../Database/mesa_ayuda_final.sql).

![Diagrama entidad-relación](diagrama-bd.png)

Versión vectorial para imprimir: [`diagrama-bd.svg`](diagrama-bd.svg).

## Mismo diagrama en Mermaid (se dibuja directamente en GitHub)

```mermaid
erDiagram
    categorias ||--o{ tickets : "clasifica"
    tecnicos |o--o{ tickets : "es responsable de"
    tickets ||--o{ cambios_estado : "tiene"
    tickets ||--o{ comentarios : "recibe"

    categorias {
        int id PK
        varchar nombre UK
    }
    tecnicos {
        int id PK
        varchar nombre
        varchar especialidad
        tinyint activo
    }
    tickets {
        int id PK
        varchar titulo
        varchar descripcion
        int categoria_id FK
        int tecnico_id FK "nulo = sin asignar"
        varchar prioridad
        varchar estado
        datetime fecha_creacion
        datetime fecha_cierre "nulo si no está cerrado"
        varchar nota_resolucion "nulo si no está cerrado"
    }
    cambios_estado {
        int id PK
        int ticket_id FK
        varchar estado_anterior
        varchar estado_nuevo
        datetime fecha_cambio
        varchar motivo
    }
    comentarios {
        int id PK
        int ticket_id FK
        varchar texto
        datetime fecha_comentario
    }
```

## Relaciones y cardinalidades

| Relación | Cardinalidad | Cómo se lee |
|---|---|---|
| `categorias` — `tickets` | 1 a 0..N | Cada ticket pertenece a **una** categoría. Una categoría puede no tener tickets o tener muchos. |
| `tecnicos` — `tickets` | 0..1 a 0..N | Cada ticket tiene **como máximo un** responsable actual (o ninguno). Un técnico puede no tener tickets o tener varios. |
| `tickets` — `cambios_estado` | 1 a 0..N | Un ticket nuevo no tiene cambios; cada cambio posterior agrega una fila. Cada cambio pertenece a un solo ticket. |
| `tickets` — `comentarios` | 1 a 0..N | Un ticket puede no tener comentarios o tener muchos. Cada comentario pertenece a un solo ticket. |

Todas las claves foráneas usan `ON UPDATE RESTRICT ON DELETE RESTRICT`.
