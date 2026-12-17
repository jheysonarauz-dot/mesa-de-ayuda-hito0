namespace MesaAyuda.Models;

/// <summary>
/// Tecnico de la mesa de ayuda. Contrato compartido con el modulo de tickets:
/// Tecnico(int Id, string Nombre, string Especialidad, bool Activo).
/// El nombre puede repetirse: cada tecnico se distingue por su Id.
/// </summary>
public sealed record Tecnico(int Id, string Nombre, string Especialidad, bool Activo)
{
    // Coinciden con tecnicos.nombre VARCHAR(100) y tecnicos.especialidad VARCHAR(80).
    public const int LongitudMaximaNombre = 100;
    public const int LongitudMaximaEspecialidad = 80;

    /// <summary>Valida los datos de un tecnico. Devuelve la lista de errores (vacia si es correcto).</summary>
    public static List<string> Validar(string? nombre, string? especialidad)
    {
        var errores = new List<string>();

        if (string.IsNullOrWhiteSpace(nombre))
            errores.Add("El nombre del técnico no puede estar vacío.");
        else if (nombre.Trim().Length > LongitudMaximaNombre)
            errores.Add($"El nombre del técnico no puede superar {LongitudMaximaNombre} caracteres.");

        if (string.IsNullOrWhiteSpace(especialidad))
            errores.Add("La especialidad no puede estar vacía.");
        else if (especialidad.Trim().Length > LongitudMaximaEspecialidad)
            errores.Add($"La especialidad no puede superar {LongitudMaximaEspecialidad} caracteres.");

        return errores;
    }
}