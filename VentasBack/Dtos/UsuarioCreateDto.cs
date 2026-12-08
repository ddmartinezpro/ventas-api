using Microsoft.AspNetCore.Http;

namespace VentasBack.Dtos;

public class UsuarioCreateDto
{
    public string Nombre { get; set; } = string.Empty;
    public IFormFile? Avatar { get; set; }
    public List<IFormFile>? Adjuntos { get; set; }
}