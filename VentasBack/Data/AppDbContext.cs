using Microsoft.EntityFrameworkCore;
using VentasBack.Models;

namespace VentasBack.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<Proveedor> Proveedores => Set<Proveedor>();
    public DbSet<CategoriaProducto> CategoriaProductos => Set<CategoriaProducto>();
    public DbSet<Producto> Productos => Set<Producto>();
    public DbSet<TipoPago> TipoPagos => Set<TipoPago>();
    public DbSet<EstadoVenta> EstadoVentas => Set<EstadoVenta>();
    public DbSet<Venta> Ventas => Set<Venta>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<UsuarioAdjunto> UsuarioAdjuntos => Set<UsuarioAdjunto>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Proveedor>(entity =>
        {
            entity.ToTable("proveedors");

            entity.HasKey(e => e.Id);

            entity.Property(e => e.NombreApellidos)
                .HasColumnName("nombreApellidos")
                .HasMaxLength(150)
                .IsRequired();

            entity.Property(e => e.ProveedorTelefono)
                .HasColumnName("proveedorTelefono")
                .HasMaxLength(30);

            entity.Property(e => e.ProveedorDireccion)
                .HasColumnName("proveedorDireccion")
                .HasMaxLength(250);

            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");
        });

        modelBuilder.Entity<CategoriaProducto>(entity =>
        {
            entity.ToTable("categoria_productos");

            entity.HasKey(e => e.Id);

            entity.Property(e => e.CategoriaProductoNombre)
                .HasColumnName("categoriaProducto")
                .HasMaxLength(100)
                .IsRequired();

            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");
        });

        modelBuilder.Entity<TipoPago>(entity =>
        {
            entity.ToTable("tipo_pagos");

            entity.HasKey(e => e.Id);

            entity.Property(e => e.TipoPagoNombre)
                .HasColumnName("tipoPago")
                .HasMaxLength(100)
                .IsRequired();

            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");
        });

        modelBuilder.Entity<Producto>(entity =>
        {
            entity.ToTable("productos");

            entity.HasKey(e => e.Id);

            entity.Property(e => e.ProductoNombre)
                .HasColumnName("producto")
                .HasMaxLength(150)
                .IsRequired();

            entity.Property(e => e.Descripcion)
                .HasColumnName("descripcion")
                .HasMaxLength(500);

            entity.Property(e => e.ProductoImg)
                .HasColumnName("productoImg")
                .HasMaxLength(500);

            entity.Property(e => e.Cantidad).HasColumnName("cantidad");

            entity.Property(e => e.Precio)
                .HasColumnName("precio")
                .HasColumnType("numeric(10,2)");

            entity.Property(e => e.PrecioVenta)
                .HasColumnName("precioVenta")
                .HasColumnType("numeric(10,2)");

            entity.Property(e => e.ProveedorId).HasColumnName("proveedor_id");
            entity.Property(e => e.CategoriaProductoId).HasColumnName("categoria_producto_id");
            entity.Property(e => e.FechaAdquisicion).HasColumnName("fechaAdquisicion");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");

            entity.HasOne(e => e.Proveedor)
                .WithMany(p => p.Productos)
                .HasForeignKey(e => e.ProveedorId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.CategoriaProducto)
                .WithMany(c => c.Productos)
                .HasForeignKey(e => e.CategoriaProductoId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<EstadoVenta>(entity =>
        {
            entity.ToTable("estado_ventas");

            entity.HasKey(e => e.Id);

            entity.Property(e => e.Nombre)
                .HasColumnName("nombre")
                .HasMaxLength(100)
                .IsRequired();

            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");
        });

        modelBuilder.Entity<Venta>(entity =>
        {
            entity.ToTable("ventas");

            entity.HasKey(e => e.Id);

            entity.Property(e => e.BeneficiarioNombre)
                .HasColumnName("beneficiarioNombre")
                .HasMaxLength(150)
                .IsRequired();

            entity.Property(e => e.BeneficiarioTelefono)
                .HasColumnName("beneficiarioTelefono")
                .HasMaxLength(30);

            entity.Property(e => e.BeneficiarioDireccion)
                .HasColumnName("beneficiarioDireccion")
                .HasMaxLength(250);

            entity.Property(e => e.ProductoId).HasColumnName("producto_id");
            entity.Property(e => e.CantidadVenta).HasColumnName("cantidadVenta");
            entity.Property(e => e.ConDomicilio).HasColumnName("conDomicilio");
            entity.Property(e => e.EstadoVentaId).HasColumnName("estado_venta_id");
            entity.Property(e => e.FechaVenta).HasColumnName("fechaVenta");
            entity.Property(e => e.FechaPago).HasColumnName("fechaPago");
            entity.Property(e => e.FechaLiquidacion).HasColumnName("fechaLiquidacion");
            entity.Property(e => e.TipoPagoId).HasColumnName("tipo_pago_id");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");

            entity.HasOne(e => e.Producto)
                .WithMany(p => p.Ventas)
                .HasForeignKey(e => e.ProductoId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.TipoPago)
                .WithMany(tp => tp.Ventas)
                .HasForeignKey(e => e.TipoPagoId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.EstadoVenta)
                .WithMany(ev => ev.Ventas)
                .HasForeignKey(e => e.EstadoVentaId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Usuario>(entity =>
        {
            entity.ToTable("usuarios");

            entity.HasKey(e => e.Id);

            entity.Property(e => e.Nombre)
                .HasColumnName("nombre")
                .HasMaxLength(150)
                .IsRequired();

            entity.Property(e => e.AvatarFileName)
                .HasMaxLength(255)
                .HasColumnName("avatar_file_name");

            entity.Property(e => e.AvatarOriginalName)
                .HasMaxLength(255)
                .HasColumnName("avatar_original_name");

            entity.Property(e => e.AvatarContentType)
                .HasMaxLength(100)
                .HasColumnName("avatar_content_type");

            entity.Property(e => e.AvatarUrl)
                .HasMaxLength(500)
                .HasColumnName("avatar_url");

            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");

            entity.HasMany(e => e.Adjuntos)
                .WithOne(a => a.Usuario)
                .HasForeignKey(a => a.UsuarioId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.Property(e => e.AvatarFileName)
                .HasMaxLength(255)
                .HasColumnName("avatar_file_name");

            entity.Property(e => e.AvatarOriginalName)
                .HasMaxLength(255)
                .HasColumnName("avatar_original_name");

            entity.Property(e => e.AvatarContentType)
                .HasMaxLength(100)
                .HasColumnName("avatar_content_type");

            entity.Property(e => e.AvatarUrl)
                .HasMaxLength(500)
                .HasColumnName("avatar_url");
        });

        modelBuilder.Entity<UsuarioAdjunto>(entity =>
        {
            entity.ToTable("usuario_adjuntos");

            entity.HasKey(e => e.Id);

            entity.Property(e => e.FileName).HasColumnName("file_name").IsRequired();
            entity.Property(e => e.OriginalName).HasColumnName("original_name").IsRequired();
            entity.Property(e => e.ContentType).HasColumnName("content_type").IsRequired();
            entity.Property(e => e.Size).HasColumnName("size");
            entity.Property(e => e.Url).HasColumnName("url").IsRequired();
            entity.Property(e => e.UsuarioId).HasColumnName("usuario_id");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
        });
    }
}