using Bogus;
using Microsoft.EntityFrameworkCore;
using VentasBack.Models;

namespace VentasBack.Data;

/// <summary>
/// Rellena la base de datos con datos de prueba realistas. Solo para desarrollo.
/// <code>
/// dotnet run --project VentasBack -- --seed     # solo si las tablas de ventas están vacías
/// dotnet run --project VentasBack -- --reseed   # borra ventas, productos y catálogos y vuelve a sembrar
/// </code>
/// La semilla es fija: cada ejecución genera los mismos datos (salvo las fechas, que se
/// calculan respecto al momento en que se ejecuta).
/// </summary>
public static class DevSeeder
{
    private const int Semilla = 20261208;
    private const int NumProveedores = 30;
    private const int ProveedoresSinProductos = 3;
    private const int NumProductos = 300;
    private const int ProductosNuncaVendidos = 15;
    private const int NumClientes = 6000;
    private const int NumVentas = 20_000;

    /// <summary>Categoría → (artículos, precio de compra mínimo y máximo).</summary>
    private static readonly (string Nombre, string[] Articulos, decimal Min, decimal Max)[] Categorias =
    [
        ("Electrónica", ["Auriculares inalámbricos", "Altavoz Bluetooth", "Smartwatch", "Cargador USB-C", "Batería externa", "Cámara deportiva", "Barra de sonido", "Tablet 10\""], 12m, 380m),
        ("Informática", ["Ratón inalámbrico", "Teclado mecánico", "Monitor 24\"", "Disco SSD 1 TB", "Memoria USB 64 GB", "Webcam HD", "Router Wi-Fi 6", "Hub USB"], 6m, 320m),
        ("Hogar", ["Lámpara de pie", "Juego de sábanas", "Cojín decorativo", "Cortina opaca", "Alfombra", "Espejo de pared", "Reloj de pared", "Caja organizadora"], 5m, 140m),
        ("Cocina", ["Sartén antiadherente", "Juego de cuchillos", "Cafetera", "Batidora de vaso", "Tostadora", "Olla a presión", "Hervidor eléctrico", "Freidora de aire"], 8m, 220m),
        ("Deportes", ["Esterilla de yoga", "Mancuernas 5 kg", "Balón de fútbol", "Pala de pádel", "Bicicleta estática", "Comba", "Botella térmica", "Mochila de senderismo"], 4m, 300m),
        ("Juguetes", ["Puzle 1000 piezas", "Bloques de construcción", "Peluche", "Juego de mesa", "Coche teledirigido", "Muñeca articulada", "Pizarra magnética", "Kit de ciencia"], 5m, 80m),
        ("Papelería", ["Cuaderno A4", "Bolígrafos (pack 10)", "Agenda 2027", "Rotuladores (pack 12)", "Archivador", "Calculadora científica", "Mochila escolar", "Estuche"], 1m, 35m),
        ("Belleza", ["Secador de pelo", "Plancha de pelo", "Crema hidratante", "Perfume 100 ml", "Set de brochas", "Cortapelos", "Cepillo eléctrico", "Sérum facial"], 4m, 110m),
    ];

    private static readonly string[] Marcas =
        ["Nexo", "Valia", "Kora", "Brisa", "Altea", "Zenit", "Lumo", "Pirka", "Orbe", "Sendo", "Taro", "Vela"];

    private static readonly string[] Modelos = ["", "", " Pro", " Mini", " Max", " Plus", " X2", " Eco"];

    private static readonly string[] TiposPago =
        ["Efectivo", "Tarjeta de débito", "Tarjeta de crédito", "Transferencia bancaria", "PayPal"];

    private static readonly string[] Estados = ["Pendiente", "Pagada", "Enviada", "Entregada", "Cancelada"];

    public static async Task RunAsync(IServiceProvider services, bool reseed, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(DevSeeder));

        if (reseed)
        {
            // Usuarios y sus adjuntos no se tocan: no dependen de estas tablas.
            await db.Database.ExecuteSqlRawAsync(
                "TRUNCATE ventas, productos, proveedors, categoria_productos, tipo_pagos, estado_ventas RESTART IDENTITY CASCADE",
                ct);
        }
        else if (await HayDatosAsync(db, ct))
        {
            logger.LogWarning("La base de datos ya tiene datos de ventas. Usa --reseed para borrarlos y volver a sembrar.");
            return;
        }

        Randomizer.Seed = new Random(Semilla);
        var faker = new Faker("es");
        var ahora = DateTime.UtcNow;
        db.ChangeTracker.AutoDetectChangesEnabled = false;

        // 1. Catálogos
        var categorias = Categorias.Select(c => new CategoriaProducto
        {
            CategoriaProductoNombre = c.Nombre, CreatedAt = ahora, UpdatedAt = ahora
        }).ToList();
        var tiposPago = TiposPago.Select(nombre => new TipoPago
        {
            TipoPagoNombre = nombre, CreatedAt = ahora, UpdatedAt = ahora
        }).ToList();
        var estados = Estados.Select(nombre => new EstadoVenta
        {
            Nombre = nombre, CreatedAt = ahora, UpdatedAt = ahora
        }).ToList();
        var proveedores = Enumerable.Range(0, NumProveedores).Select(_ =>
        {
            var alta = Pasado(faker, ahora, 1100);
            return new Proveedor
            {
                NombreApellidos = faker.Name.FullName(),
                ProveedorTelefono = Telefono(faker),
                ProveedorDireccion = Direccion(faker),
                CreatedAt = alta,
                UpdatedAt = alta
            };
        }).ToList();

        db.AddRange(categorias);
        db.AddRange(tiposPago);
        db.AddRange(estados);
        db.AddRange(proveedores);
        await db.SaveChangesAsync(ct);

        // 2. Productos: nombres coherentes con su categoría; los últimos proveedores se quedan sin productos
        var proveedoresConProductos = proveedores.Take(NumProveedores - ProveedoresSinProductos).ToList();
        var nombresUsados = new HashSet<string>();
        var productos = new List<Producto>(NumProductos);
        while (productos.Count < NumProductos)
        {
            var i = faker.Random.Int(0, Categorias.Length - 1);
            var (_, articulos, min, max) = Categorias[i];
            var nombre = $"{faker.PickRandom(articulos)} {faker.PickRandom(Marcas)}{faker.PickRandom(Modelos)}";
            if (!nombresUsados.Add(nombre)) continue;

            var precio = Math.Round(faker.Random.Decimal(min, max), 2);
            var alta = Pasado(faker, ahora, 900);
            productos.Add(new Producto
            {
                ProductoNombre = nombre,
                Descripcion = faker.Random.Bool(0.8f) ? $"{nombre}. {faker.Commerce.ProductDescription()}" : null,
                Cantidad = faker.Random.Bool(0.15f) ? faker.Random.Int(0, 10) : faker.Random.Int(11, 250),
                Precio = precio,
                PrecioVenta = Math.Round(precio * faker.Random.Decimal(1.15m, 1.9m), 2),
                FechaAdquisicion = faker.Random.Bool(0.9f) ? alta : null,
                ProveedorId = faker.PickRandom(proveedoresConProductos).Id,
                CategoriaProductoId = categorias[i].Id,
                CreatedAt = alta,
                UpdatedAt = alta
            });
        }

        foreach (var producto in productos)
        {
            if (producto.Descripcion is { Length: > 500 }) producto.Descripcion = producto.Descripcion[..500];
        }

        db.AddRange(productos);
        await db.SaveChangesAsync(ct);

        // 3. Ventas. Popularidad desigual (pocos productos y clientes concentran muchas ventas, como en la
        //    realidad) y estados coherentes con la antigüedad de la venta.
        var vendibles = faker.Random.Shuffle(productos.Take(NumProductos - ProductosNuncaVendidos)).ToArray();
        var pesosProducto = Pesos(vendibles.Length, desplazamiento: 8);
        var clientes = Enumerable.Range(0, NumClientes).Select(_ => new Cliente(
            faker.Name.FullName(),
            faker.Random.Bool(0.85f) ? Telefono(faker) : null,
            Direccion(faker))).ToArray();
        var pesosCliente = Pesos(clientes.Length, desplazamiento: 20);
        var pesosTipoPago = new[] { 0.25f, 0.25f, 0.30f, 0.15f, 0.05f };
        var idEstado = estados.ToDictionary(e => e.Nombre, e => e.Id);

        var ventas = new List<Venta>(NumVentas);
        for (var i = 0; i < NumVentas; i++)
        {
            var cliente = faker.Random.WeightedRandom(clientes, pesosCliente);
            var producto = faker.Random.WeightedRandom(vendibles, pesosProducto);
            var fechaVenta = Pasado(faker, ahora, 730);
            var estado = EstadoSegunAntiguedad(faker, ahora - fechaVenta);
            var conDomicilio = faker.Random.Bool(0.4f);

            DateTime? fechaPago = estado is "Pendiente" || (estado is "Cancelada" && faker.Random.Bool())
                ? null
                : fechaVenta.AddHours(faker.Random.Int(0, 120));
            DateTime? fechaLiquidacion = estado is "Entregada" && fechaPago is not null
                ? fechaPago.Value.AddDays(faker.Random.Int(1, 15))
                : null;
            if (fechaPago > ahora) fechaPago = ahora;
            if (fechaLiquidacion > ahora) fechaLiquidacion = null;

            ventas.Add(new Venta
            {
                BeneficiarioNombre = cliente.Nombre,
                BeneficiarioTelefono = cliente.Telefono,
                BeneficiarioDireccion = conDomicilio ? cliente.Direccion : null,
                ProductoId = producto.Id,
                CantidadVenta = faker.Random.WeightedRandom([1, 2, 3, 4, 5], [0.55f, 0.25f, 0.1f, 0.06f, 0.04f]),
                ConDomicilio = conDomicilio,
                EstadoVentaId = idEstado[estado],
                FechaVenta = fechaVenta,
                FechaPago = fechaPago,
                FechaLiquidacion = fechaLiquidacion,
                TipoPagoId = faker.Random.WeightedRandom(tiposPago.ToArray(), pesosTipoPago).Id,
                CreatedAt = fechaVenta,
                UpdatedAt = fechaLiquidacion ?? fechaPago ?? fechaVenta
            });
        }

        db.AddRange(ventas);
        await db.SaveChangesAsync(ct);

        logger.LogInformation(
            "Datos de prueba creados: {Categorias} categorías, {Proveedores} proveedores, {Productos} productos, {Ventas} ventas.",
            categorias.Count, proveedores.Count, productos.Count, ventas.Count);
    }

    private sealed record Cliente(string Nombre, string? Telefono, string Direccion);

    private static async Task<bool> HayDatosAsync(AppDbContext db, CancellationToken ct) =>
        await db.Ventas.AnyAsync(ct) || await db.Productos.AnyAsync(ct) || await db.Proveedores.AnyAsync(ct) ||
        await db.CategoriaProductos.AnyAsync(ct) || await db.TipoPagos.AnyAsync(ct) || await db.EstadoVentas.AnyAsync(ct);

    /// <summary>Pesos tipo Zipf: el elemento i pesa 1/(i + desplazamiento). Cuanto menor el desplazamiento, más concentrado.</summary>
    private static float[] Pesos(int n, int desplazamiento)
    {
        var pesos = Enumerable.Range(0, n).Select(i => 1f / (i + desplazamiento)).ToArray();
        var total = pesos.Sum();
        return pesos.Select(p => p / total).ToArray();
    }

    /// <summary>Una fecha UTC aleatoria entre ahora y hace <paramref name="dias"/> días.</summary>
    private static DateTime Pasado(Faker faker, DateTime ahora, int dias) =>
        ahora.AddMinutes(-faker.Random.Int(0, dias * 24 * 60));

    private static string EstadoSegunAntiguedad(Faker faker, TimeSpan antiguedad) => antiguedad.TotalDays > 30
        ? faker.Random.WeightedRandom(Estados, [0.04f, 0.07f, 0.01f, 0.80f, 0.08f])
        : faker.Random.WeightedRandom(Estados, [0.30f, 0.30f, 0.25f, 0.10f, 0.05f]);

    private static string Telefono(Faker faker) => faker.Phone.PhoneNumber("6## ### ###");

    private static string Direccion(Faker faker) => $"{faker.Address.StreetAddress()}, {faker.Address.City()}";
}
