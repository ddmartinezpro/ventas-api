namespace VentasBack.Models;

public class UsuarioAdjunto
{
    public int Id { get; set; }

    public string FileName { get; set; } = string.Empty;
    public string OriginalName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long Size { get; set; }
    public string Url { get; set; } = string.Empty;

    public int UsuarioId { get; set; }
    public Usuario? Usuario { get; set; }

    public DateTime CreatedAt { get; set; }
}