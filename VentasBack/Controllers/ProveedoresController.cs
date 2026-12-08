using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VentasBack.Data;
using VentasBack.Dtos;
using VentasBack.Models;

namespace VentasBack.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ProveedoresController : ControllerBase
{
    private readonly AppDbContext _context;

    public ProveedoresController(AppDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Proveedor>>> GetAll()
    {
        var items = await _context.Proveedores.OrderBy(x => x.Id).ToListAsync();
        return Ok(items);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<Proveedor>> GetById(int id)
    {
        var item = await _context.Proveedores.FindAsync(id);

        if (item is null)
            return NotFound(new { message = $"No existe proveedor con id {id}." });

        return Ok(item);
    }

    [HttpPost]
    public async Task<ActionResult<Proveedor>> Create(ProveedorDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.NombreApellidos))
            return BadRequest(new { message = "El nombre del proveedor es obligatorio." });

        var item = new Proveedor
        {
            NombreApellidos = dto.NombreApellidos.Trim(),
            ProveedorTelefono = dto.ProveedorTelefono,
            ProveedorDireccion = dto.ProveedorDireccion,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _context.Proveedores.Add(item);
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = item.Id }, item);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<Proveedor>> Update(int id, ProveedorDto dto)
    {
        var item = await _context.Proveedores.FindAsync(id);

        if (item is null)
            return NotFound(new { message = $"No existe proveedor con id {id}." });

        if (string.IsNullOrWhiteSpace(dto.NombreApellidos))
            return BadRequest(new { message = "El nombre del proveedor es obligatorio." });

        item.NombreApellidos = dto.NombreApellidos.Trim();
        item.ProveedorTelefono = dto.ProveedorTelefono;
        item.ProveedorDireccion = dto.ProveedorDireccion;
        item.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        return Ok(item);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var item = await _context.Proveedores.FindAsync(id);

        if (item is null)
            return NotFound(new { message = $"No existe proveedor con id {id}." });

        _context.Proveedores.Remove(item);
        await _context.SaveChangesAsync();

        return NoContent();
    }
}