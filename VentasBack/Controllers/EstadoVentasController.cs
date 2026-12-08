using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VentasBack.Data;
using VentasBack.Dtos;
using VentasBack.Models;

namespace VentasBack.Controllers;

[ApiController]
[Route("api/[controller]")]
public class EstadoVentasController : ControllerBase
{
    private readonly AppDbContext _context;

    public EstadoVentasController(AppDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<EstadoVenta>>> GetAll()
    {
        var items = await _context.EstadoVentas
            .OrderBy(x => x.Id)
            .ToListAsync();

        return Ok(items);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<EstadoVenta>> GetById(int id)
    {
        var item = await _context.EstadoVentas.FindAsync(id);

        if (item is null)
            return NotFound(new { message = $"No existe estado_venta con id {id}." });

        return Ok(item);
    }

    [HttpPost]
    public async Task<ActionResult<EstadoVenta>> Create(EstadoVentaDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Nombre))
            return BadRequest(new { message = "El nombre es obligatorio." });

        var item = new EstadoVenta
        {
            Nombre = dto.Nombre.Trim(),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _context.EstadoVentas.Add(item);
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = item.Id }, item);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<EstadoVenta>> Update(int id, EstadoVentaDto dto)
    {
        var item = await _context.EstadoVentas.FindAsync(id);

        if (item is null)
            return NotFound(new { message = $"No existe estado_venta con id {id}." });

        if (string.IsNullOrWhiteSpace(dto.Nombre))
            return BadRequest(new { message = "El nombre es obligatorio." });

        item.Nombre = dto.Nombre.Trim();
        item.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        return Ok(item);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var item = await _context.EstadoVentas.FindAsync(id);

        if (item is null)
            return NotFound(new { message = $"No existe estado_venta con id {id}." });

        _context.EstadoVentas.Remove(item);
        await _context.SaveChangesAsync();

        return NoContent();
    }
}