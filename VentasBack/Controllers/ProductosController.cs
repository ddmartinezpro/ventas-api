using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VentasBack.Data;
using VentasBack.Dtos;
using VentasBack.Models;

namespace VentasBack.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ProductosController : ControllerBase
{
    private readonly AppDbContext _context;

    public ProductosController(AppDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<ProductoResponseDto>>> GetAll()
    {
        var items = await BuildProductoQuery()
            .OrderBy(x => x.Id)
            .ToListAsync();

        return Ok(items);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ProductoResponseDto>> GetById(int id)
    {
        var item = await BuildProductoQuery()
            .FirstOrDefaultAsync(x => x.Id == id);

        if (item is null)
            return NotFound(new { message = $"No existe producto con id {id}." });

        return Ok(item);
    }

    [HttpPost]
    public async Task<ActionResult<ProductoResponseDto>> Create(ProductoDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.ProductoNombre))
            return BadRequest(new { message = "El nombre del producto es obligatorio." });

        if (!await _context.Proveedores.AnyAsync(x => x.Id == dto.ProveedorId))
            return BadRequest(new { message = "El proveedor_id no existe." });

        if (!await _context.CategoriaProductos.AnyAsync(x => x.Id == dto.CategoriaProductoId))
            return BadRequest(new { message = "La categoria_producto_id no existe." });

        var item = new Producto
        {
            ProductoNombre = dto.ProductoNombre.Trim(),
            Descripcion = dto.Descripcion,
            ProductoImg = dto.ProductoImg,
            Cantidad = dto.Cantidad,
            Precio = dto.Precio,
            PrecioVenta = dto.PrecioVenta,
            FechaAdquisicion = dto.FechaAdquisicion,
            ProveedorId = dto.ProveedorId,
            CategoriaProductoId = dto.CategoriaProductoId,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _context.Productos.Add(item);
        await _context.SaveChangesAsync();

        var response = await BuildProductoQuery()
            .FirstAsync(x => x.Id == item.Id);

        return CreatedAtAction(nameof(GetById), new { id = item.Id }, response);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<ProductoResponseDto>> Update(int id, ProductoDto dto)
    {
        var item = await _context.Productos.FindAsync(id);

        if (item is null)
            return NotFound(new { message = $"No existe producto con id {id}." });

        if (string.IsNullOrWhiteSpace(dto.ProductoNombre))
            return BadRequest(new { message = "El nombre del producto es obligatorio." });

        if (!await _context.Proveedores.AnyAsync(x => x.Id == dto.ProveedorId))
            return BadRequest(new { message = "El proveedor_id no existe." });

        if (!await _context.CategoriaProductos.AnyAsync(x => x.Id == dto.CategoriaProductoId))
            return BadRequest(new { message = "La categoria_producto_id no existe." });

        item.ProductoNombre = dto.ProductoNombre.Trim();
        item.Descripcion = dto.Descripcion;
        item.ProductoImg = dto.ProductoImg;
        item.Cantidad = dto.Cantidad;
        item.Precio = dto.Precio;
        item.PrecioVenta = dto.PrecioVenta;
        item.FechaAdquisicion = dto.FechaAdquisicion;
        item.ProveedorId = dto.ProveedorId;
        item.CategoriaProductoId = dto.CategoriaProductoId;
        item.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        var response = await BuildProductoQuery()
            .FirstAsync(x => x.Id == item.Id);

        return Ok(response);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var item = await _context.Productos.FindAsync(id);

        if (item is null)
            return NotFound(new { message = $"No existe producto con id {id}." });

        _context.Productos.Remove(item);
        await _context.SaveChangesAsync();

        return NoContent();
    }

    private IQueryable<ProductoResponseDto> BuildProductoQuery()
    {
        return _context.Productos
            .Include(x => x.Proveedor)
            .Include(x => x.CategoriaProducto)
            .Select(x => new ProductoResponseDto
            {
                Id = x.Id,
                ProductoNombre = x.ProductoNombre,
                Descripcion = x.Descripcion,
                ProductoImg = x.ProductoImg,
                Cantidad = x.Cantidad,
                Precio = x.Precio,
                PrecioVenta = x.PrecioVenta,
                FechaAdquisicion = x.FechaAdquisicion,
                CreatedAt = x.CreatedAt,
                UpdatedAt = x.UpdatedAt,
                Proveedor = x.Proveedor == null
                    ? new ReferenciaDto()
                    : new ReferenciaDto
                    {
                        Id = x.Proveedor.Id,
                        Nombre = x.Proveedor.NombreApellidos
                    },
                CategoriaProducto = x.CategoriaProducto == null
                    ? new ReferenciaDto()
                    : new ReferenciaDto
                    {
                        Id = x.CategoriaProducto.Id,
                        Nombre = x.CategoriaProducto.CategoriaProductoNombre
                    }
            });
    }
}