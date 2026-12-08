using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VentasBack.Data;
using VentasBack.Dtos;
using VentasBack.Models;

namespace VentasBack.Controllers;

[ApiController]
[Route("api/[controller]")]
public class VentasController : ControllerBase
{
    private readonly AppDbContext _context;

    public VentasController(AppDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<VentaResponseDto>>> GetAll()
    {
        var items = await BuildVentaQuery()
            .OrderBy(x => x.Id)
            .ToListAsync();

        return Ok(items);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<VentaResponseDto>> GetById(int id)
    {
        var item = await BuildVentaQuery()
            .FirstOrDefaultAsync(x => x.Id == id);

        if (item is null)
            return NotFound(new { message = $"No existe venta con id {id}." });

        return Ok(item);
    }

    [HttpPost]
    public async Task<ActionResult<VentaResponseDto>> Create(VentaDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.BeneficiarioNombre))
            return BadRequest(new { message = "El beneficiarioNombre es obligatorio." });

        if (!await _context.Productos.AnyAsync(x => x.Id == dto.ProductoId))
            return BadRequest(new { message = "El producto_id no existe." });

        if (!await _context.TipoPagos.AnyAsync(x => x.Id == dto.TipoPagoId))
            return BadRequest(new { message = "El tipo_pago_id no existe." });

        if (!await _context.EstadoVentas.AnyAsync(x => x.Id == dto.EstadoVentaId))
            return BadRequest(new { message = "El estado_venta_id no existe." });

        var item = new Venta
        {
            BeneficiarioNombre = dto.BeneficiarioNombre.Trim(),
            BeneficiarioTelefono = dto.BeneficiarioTelefono,
            BeneficiarioDireccion = dto.BeneficiarioDireccion,
            ProductoId = dto.ProductoId,
            CantidadVenta = dto.CantidadVenta,
            ConDomicilio = dto.ConDomicilio,
            EstadoVentaId = dto.EstadoVentaId,
            FechaVenta = dto.FechaVenta,
            FechaPago = dto.FechaPago,
            FechaLiquidacion = dto.FechaLiquidacion,
            TipoPagoId = dto.TipoPagoId,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _context.Ventas.Add(item);
        await _context.SaveChangesAsync();

        var response = await BuildVentaQuery()
            .FirstAsync(x => x.Id == item.Id);

        return CreatedAtAction(nameof(GetById), new { id = item.Id }, response);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<VentaResponseDto>> Update(int id, VentaDto dto)
    {
        var item = await _context.Ventas.FindAsync(id);

        if (item is null)
            return NotFound(new { message = $"No existe venta con id {id}." });

        if (string.IsNullOrWhiteSpace(dto.BeneficiarioNombre))
            return BadRequest(new { message = "El beneficiarioNombre es obligatorio." });

        if (!await _context.Productos.AnyAsync(x => x.Id == dto.ProductoId))
            return BadRequest(new { message = "El producto_id no existe." });

        if (!await _context.TipoPagos.AnyAsync(x => x.Id == dto.TipoPagoId))
            return BadRequest(new { message = "El tipo_pago_id no existe." });

        if (!await _context.EstadoVentas.AnyAsync(x => x.Id == dto.EstadoVentaId))
            return BadRequest(new { message = "El estado_venta_id no existe." });

        item.BeneficiarioNombre = dto.BeneficiarioNombre.Trim();
        item.BeneficiarioTelefono = dto.BeneficiarioTelefono;
        item.BeneficiarioDireccion = dto.BeneficiarioDireccion;
        item.ProductoId = dto.ProductoId;
        item.CantidadVenta = dto.CantidadVenta;
        item.ConDomicilio = dto.ConDomicilio;
        item.EstadoVentaId = dto.EstadoVentaId;
        item.FechaVenta = dto.FechaVenta;
        item.FechaPago = dto.FechaPago;
        item.FechaLiquidacion = dto.FechaLiquidacion;
        item.TipoPagoId = dto.TipoPagoId;
        item.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        var response = await BuildVentaQuery()
            .FirstAsync(x => x.Id == item.Id);

        return Ok(response);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var item = await _context.Ventas.FindAsync(id);

        if (item is null)
            return NotFound(new { message = $"No existe venta con id {id}." });

        _context.Ventas.Remove(item);
        await _context.SaveChangesAsync();

        return NoContent();
    }

    private IQueryable<VentaResponseDto> BuildVentaQuery()
    {
        return _context.Ventas
            .Include(x => x.Producto)
            .Include(x => x.TipoPago)
            .Include(x => x.EstadoVenta)
            .Select(x => new VentaResponseDto
            {
                Id = x.Id,
                BeneficiarioNombre = x.BeneficiarioNombre,
                BeneficiarioTelefono = x.BeneficiarioTelefono,
                BeneficiarioDireccion = x.BeneficiarioDireccion,
                CantidadVenta = x.CantidadVenta,
                ConDomicilio = x.ConDomicilio,
                FechaVenta = x.FechaVenta,
                FechaPago = x.FechaPago,
                FechaLiquidacion = x.FechaLiquidacion,
                CreatedAt = x.CreatedAt,
                UpdatedAt = x.UpdatedAt,
                Producto = x.Producto == null
                    ? new ReferenciaDto()
                    : new ReferenciaDto
                    {
                        Id = x.Producto.Id,
                        Nombre = x.Producto.ProductoNombre
                    },
                TipoPago = x.TipoPago == null
                    ? new ReferenciaDto()
                    : new ReferenciaDto
                    {
                        Id = x.TipoPago.Id,
                        Nombre = x.TipoPago.TipoPagoNombre
                    },
                EstadoVenta = x.EstadoVenta == null
                    ? new ReferenciaDto()
                    : new ReferenciaDto
                    {
                        Id = x.EstadoVenta.Id,
                        Nombre = x.EstadoVenta.Nombre
                    }
            });
    }
}