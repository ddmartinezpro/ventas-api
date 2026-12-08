using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;
using VentasBack.Data;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();

// Documento OpenAPI (JSON en /openapi/v1.json); la interfaz para probarlo es Scalar (/scalar).
builder.Services.AddOpenApi();

// La cadena de conexión NO se guarda en el repo: en desarrollo viene de user-secrets
// y en producción de la variable de entorno ConnectionStrings__DefaultConnection.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Falta la cadena de conexión 'DefaultConnection'. En desarrollo: " +
        "dotnet user-secrets set \"ConnectionStrings:DefaultConnection\" \"Host=...;Password=...\" (ver README).");
}

builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));

builder.Services.AddCors(options =>
{
    options.AddPolicy("AngularPolicy", policy =>
    {
        policy
            .WithOrigins("http://localhost:4200")
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

var app = builder.Build();

// Datos de prueba (solo en Development): "-- --seed" si la BD está vacía, "-- --reseed" para borrar y volver a sembrar.
if (args.Contains("--seed") || args.Contains("--reseed"))
{
    if (!app.Environment.IsDevelopment())
        throw new InvalidOperationException("El seeder solo se puede ejecutar en Development.");

    await DevSeeder.RunAsync(app.Services, reseed: args.Contains("--reseed"));
    return;
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseCors("AngularPolicy");

// app.UseHttpsRedirection();

app.UseStaticFiles();

app.UseAuthorization();

app.MapControllers();

app.Run();