# Ventas API

API REST de la demo **Ventas** de mi portfolio ([ddmartinezpro.github.io](https://ddmartinezpro.github.io)): gestión de productos, proveedores y ventas con control de stock. También es el proyecto de un [curso práctico de backend con .NET y PostgreSQL](docs/curso/README.md) que estoy haciendo.

**Stack:** .NET 10 · ASP.NET Core (controladores) · Entity Framework Core 10 · PostgreSQL 16 · OpenAPI + Scalar

## Arrancar en local

Requisitos: SDK de .NET 10 y PostgreSQL.

```powershell
dotnet tool restore
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=127.0.0.1;Port=5433;Database=ventasdb;Username=postgres;Password=TU_PASSWORD" --project VentasBack
dotnet ef database update --project VentasBack
dotnet run --project VentasBack -- --seed   # datos de prueba (solo Development)
dotnet run --project VentasBack             # http://localhost:5297/scalar
```

La cadena de conexión no se guarda en el repo: en desarrollo va en user-secrets y en producción en la variable de entorno `ConnectionStrings__DefaultConnection`.

## Estructura

```
VentasBack/
  Controllers/   endpoints REST (/api/...)
  Data/          AppDbContext (EF Core) y DevSeeder (datos de prueba)
  Dtos/          contratos de entrada y salida
  Models/        entidades
  Migrations/    migraciones de EF Core
docs/curso/      curso: plan, módulos, revisiones e incidencias
```

## Recursos

| Ruta | Recurso |
|---|---|
| `/api/TipoPagos` | Tipos de pago |
| `/api/EstadoVentas` | Estados de venta |
| `/api/CategoriaProductos` | Categorías |
| `/api/Proveedores` | Proveedores |
| `/api/Productos` | Productos (con proveedor y categoría) |
| `/api/Ventas` | Ventas (con producto, tipo de pago y estado) |
| `/api/Usuarios` | Usuarios con avatar y documentos adjuntos |

Cada recurso tiene `GET`/`POST` en la colección y `GET`/`PUT`/`DELETE` en `/{id}`.
