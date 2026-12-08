namespace VentasBack.Models;

public class Usuario
{
    public int Id { get; set; }

    public string Nombre { get; set; } = string.Empty;

    public string? AvatarFileName { get; set; }
    public string? AvatarOriginalName { get; set; }
    public string? AvatarContentType { get; set; }
    public string? AvatarUrl { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public List<UsuarioAdjunto> Adjuntos { get; set; } = new();
}