using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VentasBack.Data;
using VentasBack.Dtos;
using VentasBack.Models;

namespace VentasBack.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CategoriaProductosController : ControllerBase
{
    private readonly AppDbContext _context;

    public CategoriaProductosController(AppDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<CategoriaProducto>>> GetAll()
    {
        var items = await _context.CategoriaProductos.OrderBy(x => x.Id).ToListAsync();
        return Ok(items);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<CategoriaProducto>> GetById(int id)
    {
        var item = await _context.CategoriaProductos.FindAsync(id);

        if (item is null)
            return NotFound(new { message = $"No existe categoria_producto con id {id}." });

        return Ok(item);
    }

    [HttpPost]
    public async Task<ActionResult<CategoriaProducto>> Create(CategoriaProductoDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.CategoriaProductoNombre))
            return BadRequest(new { message = "El nombre de la categoría es obligatorio." });

        var item = new CategoriaProducto
        {
            CategoriaProductoNombre = dto.CategoriaProductoNombre.Trim(),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _context.CategoriaProductos.Add(item);
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = item.Id }, item);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<CategoriaProducto>> Update(int id, CategoriaProductoDto dto)
    {
        var item = await _context.CategoriaProductos.FindAsync(id);

        if (item is null)
            return NotFound(new { message = $"No existe categoria_producto con id {id}." });

        if (string.IsNullOrWhiteSpace(dto.CategoriaProductoNombre))
            return BadRequest(new { message = "El nombre de la categoría es obligatorio." });

        item.CategoriaProductoNombre = dto.CategoriaProductoNombre.Trim();
        item.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        return Ok(item);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var item = await _context.CategoriaProductos.FindAsync(id);

        if (item is null)
            return NotFound(new { message = $"No existe categoria_producto con id {id}." });

        _context.CategoriaProductos.Remove(item);
        await _context.SaveChangesAsync();

        return NoContent();
    }
}