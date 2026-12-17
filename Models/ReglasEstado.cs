namespace MesaAyuda.Models;

/// <summary>
/// Reglas y conversiones de los estados de un ticket. El texto que se guarda en la
/// base no siempre coincide con el nombre del enum ("EnProceso" se guarda como
/// "En proceso"), por eso la conversion se concentra aqui y no se usa ToString().
/// </summary>
public static class ReglasEstado
{
    public const string AbiertoBd = "Abierto";
    public const string EnProcesoBd = "En proceso";
    public const string CerradoBd = "Cerrado";

    /// <summary>Devuelve el texto exacto que acepta la base de datos.</summary>
    public static string ATextoBd(EstadoTicket estado) => estado switch
    {
        EstadoTicket.Abierto => AbiertoBd,
        EstadoTicket.EnProceso => EnProcesoBd,
        EstadoTicket.Cerrado => CerradoBd,
        _ => throw new ArgumentOutOfRangeException(nameof(estado), estado, "Estado de ticket no reconocido.")
    };

    /// <summary>Devuelve el texto que se muestra en pantalla.</summary>
    public static string AEtiqueta(EstadoTicket estado) => ATextoBd(estado);

    /// <summary>Convierte el texto almacenado en la base al enum correspondiente.</summary>
    public static EstadoTicket DesdeTextoBd(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
            throw new ArgumentException("El estado no puede estar vacío.", nameof(texto));

        return texto.Trim() switch
        {
            AbiertoBd => EstadoTicket.Abierto,
            EnProcesoBd => EstadoTicket.EnProceso,
            CerradoBd => EstadoTicket.Cerrado,
            _ => throw new ArgumentException($"El estado \"{texto}\" no es válido.", nameof(texto))
        };
    }

    /// <summary>Intenta convertir el texto de la base sin lanzar excepciones.</summary>
    public static bool TryDesdeTextoBd(string? texto, out EstadoTicket estado)
    {
        estado = default;

        if (string.IsNullOrWhiteSpace(texto))
            return false;

        switch (texto.Trim())
        {
            case AbiertoBd:
                estado = EstadoTicket.Abierto;
                return true;
            case EnProcesoBd:
                estado = EstadoTicket.EnProceso;
                return true;
            case CerradoBd:
                estado = EstadoTicket.Cerrado;
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// Matriz aprobada: Abierto -> En proceso, Abierto -> Cerrado,
    /// En proceso -> Cerrado y Cerrado -> Abierto.
    /// </summary>
    public static bool EsTransicionPermitida(EstadoTicket desde, EstadoTicket hacia) =>
        (desde, hacia) switch
        {
            (EstadoTicket.Abierto, EstadoTicket.EnProceso) => true,
            (EstadoTicket.Abierto, EstadoTicket.Cerrado) => true,
            (EstadoTicket.EnProceso, EstadoTicket.Cerrado) => true,
            (EstadoTicket.Cerrado, EstadoTicket.Abierto) => true,
            _ => false
        };

    /// <summary>Estados a los que puede pasar un ticket desde el estado indicado.</summary>
    public static IReadOnlyList<EstadoTicket> SiguientesPermitidos(EstadoTicket actual) => actual switch
    {
        EstadoTicket.Abierto => new[] { EstadoTicket.EnProceso, EstadoTicket.Cerrado },
        EstadoTicket.EnProceso => new[] { EstadoTicket.Cerrado },
        EstadoTicket.Cerrado => new[] { EstadoTicket.Abierto },
        _ => Array.Empty<EstadoTicket>()
    };
}
