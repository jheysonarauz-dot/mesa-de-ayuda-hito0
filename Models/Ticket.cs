namespace MesaAyuda.Models;

/// <summary>
/// Modelo del ticket. Protege sus propias reglas (encapsulamiento):
/// las propiedades solo se pueden modificar desde esta clase, y los datos
/// siempre pasan por la validacion antes de aceptarse.
/// </summary>
public sealed class Ticket
{
    public const int LongitudMaximaTitulo = 120;
    public const int LongitudMaximaDescripcion = 1000;
    public const int LongitudMaximaNota = 500;

    public static readonly IReadOnlyList<string> PrioridadesPermitidas = new[] { "Baja", "Media", "Alta" };

    public int Id { get; private set; }
    public string Titulo { get; private set; } = string.Empty;
    public string Descripcion { get; private set; } = string.Empty;
    public int CategoriaId { get; private set; }
    public string CategoriaNombre { get; private set; } = string.Empty;
    public int? TecnicoId { get; private set; }
    public string? TecnicoNombre { get; private set; }
    public string? TecnicoEspecialidad { get; private set; }
    public bool? TecnicoActivo { get; private set; }
    public string Prioridad { get; private set; } = string.Empty;
    public EstadoTicket Estado { get; private set; } = EstadoTicket.Abierto;
    public DateTime FechaCreacion { get; private set; }
    public DateTime? FechaCierre { get; private set; }
    public string? NotaResolucion { get; private set; }

    // Compatibilidad temporal con el codigo del Hito 2 (repositorio y pantalla).
    // No almacenan una copia: solo exponen el mismo dato con el nombre anterior.
    // Se retiraran cuando la alineacion con el esquema final este completa.
    public int ProyectoId => CategoriaId;
    public string ProyectoNombre => CategoriaNombre;

    // Constructor privado: un ticket solo se obtiene con Crear (datos nuevos) o Reconstruir (datos de la base).
    private Ticket() { }

    /// <summary>Devuelve la lista de errores de los datos recibidos (vacia si son validos).</summary>
    public static List<string> Validar(string? titulo, string? descripcion, int categoriaId, string? prioridad)
    {
        var errores = new List<string>();

        if (string.IsNullOrWhiteSpace(titulo))
            errores.Add("El título no puede estar vacío.");
        else if (titulo.Trim().Length > LongitudMaximaTitulo)
            errores.Add($"El título no puede superar {LongitudMaximaTitulo} caracteres.");

        if (string.IsNullOrWhiteSpace(descripcion))
            errores.Add("La descripción no puede estar vacía.");
        else if (descripcion.Trim().Length > LongitudMaximaDescripcion)
            errores.Add($"La descripción no puede superar {LongitudMaximaDescripcion} caracteres.");

        if (categoriaId <= 0)
            errores.Add("Debe seleccionar una categoría.");

        if (NormalizarPrioridad(prioridad) is null)
            errores.Add($"La prioridad debe ser una de: {string.Join(", ", PrioridadesPermitidas)}.");

        return errores;
    }

    /// <summary>Crea un ticket nuevo: siempre queda Abierto, sin tecnico y sin cierre.</summary>
    public static Ticket Crear(string? titulo, string? descripcion, int categoriaId, string? prioridad)
    {
        var errores = Validar(titulo, descripcion, categoriaId, prioridad);
        if (errores.Count > 0)
            throw new ArgumentException(string.Join(" ", errores));

        return new Ticket
        {
            Titulo = titulo!.Trim(),
            Descripcion = descripcion!.Trim(),
            CategoriaId = categoriaId,
            Prioridad = NormalizarPrioridad(prioridad)!,
            Estado = EstadoTicket.Abierto,
            FechaCreacion = DateTime.Now
        };
    }

    /// <summary>
    /// Reconstruye un ticket con los valores que ya estan guardados en la base de datos.
    /// Los dos parametros con nombre "proyecto" se conservan temporalmente para no
    /// romper el repositorio del Hito 2; representan la categoria del ticket.
    /// </summary>
    public static Ticket Reconstruir(int id, string titulo, string descripcion, int proyectoId, string proyectoNombre,
        string prioridad, EstadoTicket estado, DateTime fechaCreacion, string? notaResolucion,
        int? tecnicoId = null, string? tecnicoNombre = null, string? tecnicoEspecialidad = null,
        DateTime? fechaCierre = null, bool? tecnicoActivo = null)
    {
        return new Ticket
        {
            Id = id,
            Titulo = titulo,
            Descripcion = descripcion,
            CategoriaId = proyectoId,
            CategoriaNombre = proyectoNombre,
            TecnicoId = tecnicoId,
            TecnicoNombre = tecnicoNombre,
            TecnicoEspecialidad = tecnicoEspecialidad,
            TecnicoActivo = tecnicoActivo,
            Prioridad = prioridad,
            Estado = estado,
            FechaCreacion = fechaCreacion,
            FechaCierre = fechaCierre,
            NotaResolucion = notaResolucion
        };
    }

    /// <summary>
    /// Asigna un tecnico activo al ticket. El servicio comprueba en la base que el
    /// tecnico exista y este activo antes de llamar a este metodo.
    /// </summary>
    public void AsignarTecnico(int tecnicoId, string? nombre, string? especialidad)
    {
        if (Estado == EstadoTicket.Cerrado)
            throw new InvalidOperationException("El ticket está cerrado. Primero debe reabrirlo para cambiar la asignación.");

        if (tecnicoId <= 0)
            throw new ArgumentException("El técnico seleccionado no es válido.", nameof(tecnicoId));

        if (string.IsNullOrWhiteSpace(nombre))
            throw new ArgumentException("El nombre del técnico no puede estar vacío.", nameof(nombre));

        if (string.IsNullOrWhiteSpace(especialidad))
            throw new ArgumentException("La especialidad del técnico no puede estar vacía.", nameof(especialidad));

        TecnicoId = tecnicoId;
        TecnicoNombre = nombre.Trim();
        TecnicoEspecialidad = especialidad.Trim();
        TecnicoActivo = true;
    }

    /// <summary>
    /// Retira al responsable actual. Se usa al reabrir un ticket cuyo tecnico ya no
    /// existe o esta inactivo; no borra historial ni comentarios.
    /// </summary>
    public void RetirarTecnico()
    {
        if (Estado == EstadoTicket.Cerrado)
            throw new InvalidOperationException("El ticket está cerrado. Primero debe reabrirlo para retirar la asignación.");

        TecnicoId = null;
        TecnicoNombre = null;
        TecnicoEspecialidad = null;
        TecnicoActivo = null;
    }

    /// <summary>Modifica los datos editables. Un ticket cerrado no se puede editar.</summary>
    public void Editar(string? titulo, string? descripcion, int categoriaId, string? prioridad)
    {
        if (Estado == EstadoTicket.Cerrado)
            throw new InvalidOperationException("El ticket está cerrado. Primero debe reabrirlo para editarlo.");

        var errores = Validar(titulo, descripcion, categoriaId, prioridad);
        if (errores.Count > 0)
            throw new ArgumentException(string.Join(" ", errores));

        Titulo = titulo!.Trim();
        Descripcion = descripcion!.Trim();
        CategoriaId = categoriaId;
        Prioridad = NormalizarPrioridad(prioridad)!;
    }

    /// <summary>Pasa el ticket de Abierto a En proceso (inicio de la atencion).</summary>
    public void IniciarAtencion()
    {
        if (!ReglasEstado.EsTransicionPermitida(Estado, EstadoTicket.EnProceso))
            throw new InvalidOperationException(
                $"No se puede pasar a En proceso un ticket en estado {ReglasEstado.AEtiqueta(Estado)}.");

        Estado = EstadoTicket.EnProceso;
    }

    /// <summary>
    /// Cierra el ticket. Solo se cierra desde Abierto o En proceso, exige un tecnico
    /// asignado y una explicacion de resolucion. La comprobacion de que el tecnico
    /// siga activo se integrara cuando este disponible el contrato de tecnicos.
    /// </summary>
    public void Cerrar(string? nota)
    {
        if (!ReglasEstado.EsTransicionPermitida(Estado, EstadoTicket.Cerrado))
            throw new InvalidOperationException(
                $"No se puede cerrar un ticket en estado {ReglasEstado.AEtiqueta(Estado)}.");

        if (!TecnicoId.HasValue)
            throw new InvalidOperationException("Debe asignar un técnico antes de cerrar el ticket.");

        if (string.IsNullOrWhiteSpace(nota))
            throw new ArgumentException("Debe indicar la explicación de resolución para cerrar el ticket.");

        if (nota.Trim().Length > LongitudMaximaNota)
            throw new ArgumentException($"La explicación de resolución no puede superar {LongitudMaximaNota} caracteres.");

        // La fecha de cierre nunca puede ser anterior a la de creacion.
        DateTime ahora = DateTime.Now;
        Estado = EstadoTicket.Cerrado;
        FechaCierre = ahora < FechaCreacion ? FechaCreacion : ahora;
        NotaResolucion = nota.Trim();
    }

    /// <summary>
    /// Reabre un ticket cerrado: vuelve a Abierto y limpia solo el cierre vigente.
    /// El historial y los comentarios no se tocan. El motivo obligatorio lo valida
    /// el cambio de estado; la politica de tecnico activo/inactivo queda pendiente
    /// hasta integrar el contrato de tecnicos.
    /// </summary>
    public void Reabrir()
    {
        if (Estado != EstadoTicket.Cerrado)
            throw new InvalidOperationException("Solo se puede reabrir un ticket cerrado.");

        Estado = EstadoTicket.Abierto;
        FechaCierre = null;
        NotaResolucion = null;
    }

    // Devuelve la prioridad con su escritura oficial ("alta" -> "Alta") o null si no esta permitida.
    private static string? NormalizarPrioridad(string? prioridad)
    {
        if (string.IsNullOrWhiteSpace(prioridad)) return null;
        return PrioridadesPermitidas.FirstOrDefault(p => p.Equals(prioridad.Trim(), StringComparison.OrdinalIgnoreCase));
    }
}
