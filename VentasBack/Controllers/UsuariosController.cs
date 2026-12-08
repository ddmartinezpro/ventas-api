using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VentasBack.Data;
using VentasBack.Dtos;
using VentasBack.Models;

namespace VentasBack.Controllers;

[ApiController]
[Route("api/[controller]")]
public class UsuariosController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly IWebHostEnvironment _environment;

    private readonly string[] _allowedImageExtensions = [".jpg", ".jpeg", ".png", ".webp"];
    private readonly string[] _allowedDocumentExtensions = [".pdf", ".doc", ".docx", ".xls", ".xlsx", ".txt"];

    public UsuariosController(AppDbContext context, IWebHostEnvironment environment)
    {
        _context = context;
        _environment = environment;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var usuarios = await _context.Usuarios
            .Include(u => u.Adjuntos)
            .OrderBy(u => u.Id)
            .ToListAsync();

        return Ok(usuarios);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var usuario = await _context.Usuarios
            .Include(u => u.Adjuntos)
            .FirstOrDefaultAsync(u => u.Id == id);

        if (usuario is null)
            return NotFound(new { message = $"No existe usuario con id {id}." });

        return Ok(usuario);
    }

    [HttpPost]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> Create([FromForm] UsuarioCreateDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Nombre))
            return BadRequest(new { message = "El nombre es obligatorio." });

        var usuario = new Usuario
        {
            Nombre = dto.Nombre.Trim(),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        if (dto.Avatar is not null)
        {
            var avatarResult = await SaveFile(dto.Avatar, "avatars", _allowedImageExtensions);

            usuario.AvatarFileName = avatarResult.FileName;
            usuario.AvatarOriginalName = avatarResult.OriginalName;
            usuario.AvatarContentType = avatarResult.ContentType;
            usuario.AvatarUrl = avatarResult.Url;
        }

        if (dto.Adjuntos is not null && dto.Adjuntos.Count > 0)
        {
            foreach (var file in dto.Adjuntos)
            {
                var adjuntoResult = await SaveFile(file, "documents", _allowedDocumentExtensions);

                usuario.Adjuntos.Add(new UsuarioAdjunto
                {
                    FileName = adjuntoResult.FileName,
                    OriginalName = adjuntoResult.OriginalName,
                    ContentType = adjuntoResult.ContentType,
                    Size = adjuntoResult.Size,
                    Url = adjuntoResult.Url,
                    CreatedAt = DateTime.UtcNow
                });
            }
        }

        _context.Usuarios.Add(usuario);
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = usuario.Id }, usuario);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, UsuarioUpdateDto dto)
    {
        var usuario = await _context.Usuarios.FindAsync(id);

        if (usuario is null)
            return NotFound(new { message = $"No existe usuario con id {id}." });

        if (string.IsNullOrWhiteSpace(dto.Nombre))
            return BadRequest(new { message = "El nombre es obligatorio." });

        usuario.Nombre = dto.Nombre.Trim();
        usuario.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        return Ok(usuario);
    }

    [HttpPut("{id:int}/avatar")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> UpdateAvatar(int id, IFormFile avatar)
    {
        var usuario = await _context.Usuarios.FindAsync(id);

        if (usuario is null)
            return NotFound(new { message = $"No existe usuario con id {id}." });

        if (avatar is null)
            return BadRequest(new { message = "Debes enviar una imagen." });

        if (!string.IsNullOrWhiteSpace(usuario.AvatarUrl))
        {
            DeletePhysicalFile(usuario.AvatarUrl);
        }

        var avatarResult = await SaveFile(avatar, "avatars", _allowedImageExtensions);

        usuario.AvatarFileName = avatarResult.FileName;
        usuario.AvatarOriginalName = avatarResult.OriginalName;
        usuario.AvatarContentType = avatarResult.ContentType;
        usuario.AvatarUrl = avatarResult.Url;
        usuario.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        return Ok(usuario);
    }

    [HttpDelete("{id:int}/avatar")]
    public async Task<IActionResult> DeleteAvatar(int id)
    {
        var usuario = await _context.Usuarios.FindAsync(id);

        if (usuario is null)
            return NotFound(new { message = $"No existe usuario con id {id}." });

        if (!string.IsNullOrWhiteSpace(usuario.AvatarUrl))
        {
            DeletePhysicalFile(usuario.AvatarUrl);
        }

        usuario.AvatarFileName = null;
        usuario.AvatarOriginalName = null;
        usuario.AvatarContentType = null;
        usuario.AvatarUrl = null;
        usuario.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        return NoContent();
    }

    [HttpPost("{id:int}/adjuntos")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> AddAdjuntos(int id, List<IFormFile> adjuntos)
    {
        var usuario = await _context.Usuarios
            .Include(u => u.Adjuntos)
            .FirstOrDefaultAsync(u => u.Id == id);

        if (usuario is null)
            return NotFound(new { message = $"No existe usuario con id {id}." });

        if (adjuntos is null || adjuntos.Count == 0)
            return BadRequest(new { message = "Debes enviar al menos un documento." });

        foreach (var file in adjuntos)
        {
            var adjuntoResult = await SaveFile(file, "documents", _allowedDocumentExtensions);

            usuario.Adjuntos.Add(new UsuarioAdjunto
            {
                FileName = adjuntoResult.FileName,
                OriginalName = adjuntoResult.OriginalName,
                ContentType = adjuntoResult.ContentType,
                Size = adjuntoResult.Size,
                Url = adjuntoResult.Url,
                CreatedAt = DateTime.UtcNow
            });
        }

        usuario.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        return Ok(usuario);
    }

    [HttpDelete("{usuarioId:int}/adjuntos/{adjuntoId:int}")]
    public async Task<IActionResult> DeleteAdjunto(int usuarioId, int adjuntoId)
    {
        var adjunto = await _context.UsuarioAdjuntos
            .FirstOrDefaultAsync(a => a.Id == adjuntoId && a.UsuarioId == usuarioId);

        if (adjunto is null)
            return NotFound(new { message = "No existe el adjunto indicado para este usuario." });

        DeletePhysicalFile(adjunto.Url);

        _context.UsuarioAdjuntos.Remove(adjunto);
        await _context.SaveChangesAsync();

        return NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteUsuario(int id)
    {
        var usuario = await _context.Usuarios
            .Include(u => u.Adjuntos)
            .FirstOrDefaultAsync(u => u.Id == id);

        if (usuario is null)
            return NotFound(new { message = $"No existe usuario con id {id}." });

        if (!string.IsNullOrWhiteSpace(usuario.AvatarUrl))
        {
            DeletePhysicalFile(usuario.AvatarUrl);
        }

        foreach (var adjunto in usuario.Adjuntos)
        {
            DeletePhysicalFile(adjunto.Url);
        }

        _context.Usuarios.Remove(usuario);
        await _context.SaveChangesAsync();

        return NoContent();
    }

    private async Task<FileSaveResult> SaveFile(
        IFormFile file,
        string folder,
        string[] allowedExtensions)
    {
        if (file.Length == 0)
            throw new BadHttpRequestException("El archivo está vacío.");

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();

        if (!allowedExtensions.Contains(extension))
            throw new BadHttpRequestException($"Extensión no permitida: {extension}");

        var uploadsPath = Path.Combine(_environment.WebRootPath ?? "wwwroot", "uploads", folder);

        if (!Directory.Exists(uploadsPath))
            Directory.CreateDirectory(uploadsPath);

        var fileName = $"{Guid.NewGuid()}{extension}";
        var filePath = Path.Combine(uploadsPath, fileName);

        await using var stream = new FileStream(filePath, FileMode.Create);
        await file.CopyToAsync(stream);

        var url = $"/uploads/{folder}/{fileName}";

        return new FileSaveResult
        {
            FileName = fileName,
            OriginalName = file.FileName,
            ContentType = file.ContentType,
            Size = file.Length,
            Url = url
        };
    }

    private void DeletePhysicalFile(string url)
    {
        var relativePath = url.TrimStart('/').Replace("/", Path.DirectorySeparatorChar.ToString());
        var fullPath = Path.Combine(_environment.WebRootPath ?? "wwwroot", relativePath);

        if (System.IO.File.Exists(fullPath))
        {
            System.IO.File.Delete(fullPath);
        }
    }

    private class FileSaveResult
    {
        public string FileName { get; set; } = string.Empty;
        public string OriginalName { get; set; } = string.Empty;
        public string ContentType { get; set; } = string.Empty;
        public long Size { get; set; }
        public string Url { get; set; } = string.Empty;
    }
}