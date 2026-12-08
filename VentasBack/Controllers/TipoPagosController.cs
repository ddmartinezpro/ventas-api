using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VentasBack.Data;
using VentasBack.Dtos;
using VentasBack.Models;

namespace VentasBack.Controllers;

[ApiController]
[Route("api/[controller]")]
public class TipoPagosController : ControllerBase
{
    private readonly AppDbContext _context;

    public TipoPagosController(AppDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<TipoPago>>> GetAll()
    {
        var tiposPago = await _context.TipoPagos
            .OrderBy(tp => tp.Id)
            .ToListAsync();

        return Ok(tiposPago);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<TipoPago>> GetById(int id)
    {
        var tipoPago = await _context.TipoPagos.FindAsync(id);

        if (tipoPago is null)
        {
            return NotFound(new { message = $"No existe un tipo de pago con id {id}." });
        }

        return Ok(tipoPago);
    }

    [HttpPost]
    public async Task<ActionResult<TipoPago>> Create(TipoPagoDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.TipoPagoNombre))
        {
            return BadRequest(new { message = "El nombre del tipo de pago es obligatorio." });
        }

        var tipoPago = new TipoPago
        {
            TipoPagoNombre = dto.TipoPagoNombre.Trim(),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _context.TipoPagos.Add(tipoPago);
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = tipoPago.Id }, tipoPago);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<TipoPago>> Update(int id, TipoPagoDto dto)
    {
        var tipoPago = await _context.TipoPagos.FindAsync(id);

        if (tipoPago is null)
        {
            return NotFound(new { message = $"No existe un tipo de pago con id {id}." });
        }

        if (string.IsNullOrWhiteSpace(dto.TipoPagoNombre))
        {
            return BadRequest(new { message = "El nombre del tipo de pago es obligatorio." });
        }

        tipoPago.TipoPagoNombre = dto.TipoPagoNombre.Trim();
        tipoPago.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        return Ok(tipoPago);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var tipoPago = await _context.TipoPagos.FindAsync(id);

        if (tipoPago is null)
        {
            return NotFound(new { message = $"No existe un tipo de pago con id {id}." });
        }

        _context.TipoPagos.Remove(tipoPago);
        await _context.SaveChangesAsync();

        return NoContent();
    }
}