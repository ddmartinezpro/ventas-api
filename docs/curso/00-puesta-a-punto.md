# Módulo 0 · Puesta a punto

> Nivel: 0 (hecho por Claude) · Después: [Módulo 1](01-fundamentos-web-api.md)

Antes de empezar el curso, el proyecto necesitaba cinco cosas que en cualquier empresa se hacen el primer día: control de versiones, secretos fuera del código, una versión de .NET con soporte, quitar los restos de la plantilla y datos con los que trabajar. Las hice yo; aquí tienes **qué** se hizo, **por qué** y **cómo usarlo**. Léelo con el historial de commits al lado: cada apartado es un commit.

## Cómo arrancar el proyecto

**Requisitos:** SDK de .NET 10 (tienes el 10.0.401) · PostgreSQL 16 (el servicio local, puerto 5433) · Rider actualizado (con soporte de .NET 10) · DataGrip.

**Primera vez en un equipo nuevo** (en el tuyo ya está todo hecho):

```powershell
dotnet tool restore
```

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=127.0.0.1;Port=5433;Database=ventasdb;Username=postgres;Password=TU_PASSWORD" --project VentasBack
```

```powershell
dotnet ef database update --project VentasBack
```

```powershell
dotnet run --project VentasBack -- --seed
```

**Día a día:** en Rider, perfil **http** y ▶. Se abre `http://localhost:5297/scalar`, la documentación interactiva de la API. Las peticiones que quieras guardar van en `VentasBack/VentasBack.http`.

**Con el front:** arranca el portfolio (`npm start` en su carpeta) y abre la demo de Ventas. En desarrollo apunta a `http://localhost:5297/api`; si la API no responde, el front se pasa solo al modo demo (datos en el navegador).

**Comprueba que todo va:** `GET /api/Ventas/1` devuelve una venta, y en DataGrip `select count(*) from ventas;` da 20000.

---

## 0.1 · Git y `.gitignore`

El proyecto no estaba en ningún repositorio. Ahora está en https://github.com/ddmartinezpro/ventas-api (público, la misma cuenta que el portfolio).

El `.gitignore` es la plantilla oficial de .NET (`dotnet new gitignore`) más dos reglas propias:

| Se ignora | Por qué |
|---|---|
| `bin/`, `obj/` | Son el resultado de compilar: se regeneran y cambian en cada build. |
| `.idea/` | Configuración personal de Rider (ventanas abiertas, rutas locales). |
| `**/wwwroot/uploads/` | Archivos que suben los usuarios en ejecución. Son datos, no código. |
| `.env` | Por si algún día usas un archivo de variables de entorno local. |

> **Regla:** en git va lo necesario para reconstruir el proyecto, nunca lo que se genera ni lo que es personal o secreto.

## 0.2 · La contraseña, fuera del código

`appsettings.json` tenía la cadena de conexión **con la contraseña de PostgreSQL**. Si se hubiera subido a un repo público, cualquiera podría leerla, y quedaría en el historial de git para siempre aunque después la borraras. No llegó a subirse: lo primero que hice fue moverla.

**Dónde está ahora.** En **user-secrets**, un archivo JSON fuera del proyecto (`%APPDATA%\Microsoft\UserSecrets\<UserSecretsId>\secrets.json`). El `UserSecretsId` está en el `.csproj` y no es secreto: solo dice qué carpeta usar.

```powershell
dotnet user-secrets list --project VentasBack
```

**Cómo llega a la aplicación.** ASP.NET Core junta la configuración de varias fuentes y la última gana: `appsettings.json` → `appsettings.Development.json` → user-secrets (**solo en Development**) → variables de entorno → argumentos de línea de comandos. En `appsettings.json` la clave sigue existiendo, vacía, para documentar que hace falta. En producción vendrá de la variable de entorno `ConnectionStrings__DefaultConnection` (el `__` equivale al `:` de la jerarquía). Lo verás a fondo en el Módulo 1.

**Fallar pronto.** `Program.cs` comprueba al arrancar que la cadena existe. Si no está, la aplicación se para con un mensaje que dice exactamente qué hacer, en lugar de fallar más tarde con un error críptico de Npgsql en la primera consulta.

> Si esa contraseña la usas en algún otro sitio, cámbiala igualmente: es buena costumbre que la contraseña de la BD local sea solo para eso.

## 0.3 · De .NET 8 a .NET 10

**Por qué.** .NET tiene dos tipos de versión: **LTS** (pares, 3 años de soporte) y **STS** (impares, 2 años). .NET 8 (LTS) y .NET 9 (STS) dejaron de tener soporte el 10 de noviembre de 2026: ya no reciben parches de seguridad. Las opciones eran .NET 10 (LTS, soporte hasta noviembre de 2028) o .NET 11 (STS, recién salido). Para un proyecto que quieres mantener, LTS.

**Qué cambió:**

| Archivo | Cambio |
|---|---|
| `global.json` | SDK `10.0.100` con `rollForward: latestFeature`: usa el SDK 10.0.x más reciente que tengas instalado, nunca uno de otra versión mayor. |
| `VentasBack.csproj` | `net8.0` → `net10.0`. EF Core 10.0.15, Npgsql 10.0.4. Los paquetes van en la misma versión mayor que el framework: NuGet ya ofrece las 11.x, que exigen .NET 11. |
| `Program.cs` | Swashbuckle (Swagger) se sustituye por `AddOpenApi()` + `MapOpenApi()` (paquete oficial `Microsoft.AspNetCore.OpenApi`) y la interfaz **Scalar** (`MapScalarApiReference()`). Es lo que traen las plantillas desde .NET 9. |
| `launchSettings.json` | Rider abre `/scalar` al arrancar. |
| `dotnet-tools.json` | `dotnet-ef` como **herramienta local** del repo (10.0.15). Antes estaba instalada global en la 8.0.8. Así todo el que clone el repo usa la misma versión: `dotnet tool restore` y listo. |

**Cómo se comprobó:** compila sin avisos, `dotnet ef migrations list` ve las 3 migraciones aplicadas y todos los endpoints responden igual que antes.

> **Actualizar de versión es una tarea real y recurrente.** El proceso es siempre el mismo: leer la guía de *breaking changes* de cada versión intermedia, cambiar el framework, subir los paquetes a la misma versión mayor, compilar, probar todo y revisar los avisos nuevos. Lo repetirás en la incidencia INC-09.

## 0.4 · Restos de la plantilla

- Eliminados `WeatherForecastController` y `WeatherForecast`, el ejemplo que crea `dotnet new webapi`.
- `VentasBack.http` tenía solo la petición del ejemplo. Ahora tiene peticiones reales de cada recurso, incluida una subida de archivo `multipart/form-data`. En Rider se ejecutan con el ▶ de cada petición.

## 0.5 · Datos de prueba realistas

Una API con la base de datos vacía no enseña casi nada: las consultas lentas, los informes y los errores de datos solo aparecen con volumen. `Data/DevSeeder.cs` genera datos con **Bogus**, una librería de datos falsos (nombres, teléfonos, direcciones en español):

| Tabla | Filas | Detalles pensados para los ejercicios |
|---|---|---|
| `categoria_productos` | 8 | Electrónica, Informática, Hogar, Cocina, Deportes, Juguetes, Papelería, Belleza. |
| `tipo_pagos` | 5 | Efectivo, tarjetas, transferencia y PayPal, con frecuencias distintas. |
| `estado_ventas` | 5 | Pendiente, Pagada, Enviada, Entregada, Cancelada. |
| `proveedors` | 30 | 3 no tienen ningún producto. |
| `productos` | 300 | Nombres coherentes con su categoría; 15 no se han vendido nunca; algunos tienen poco stock. |
| `ventas` | 20.000 | Dos años de historia. Clientes recurrentes (hay nombres que se repiten, como en la vida real). Pocos productos y clientes concentran muchas ventas. El estado depende de la antigüedad: las ventas viejas casi siempre están entregadas, y las pendientes no tienen fecha de pago. |

```powershell
dotnet run --project VentasBack -- --seed
```

```powershell
dotnet run --project VentasBack -- --reseed
```

- `--seed` solo siembra si las tablas están vacías.
- `--reseed` **borra** ventas, productos y catálogos (con `TRUNCATE … RESTART IDENTITY CASCADE`, que también reinicia los ids) y vuelve a sembrar. Los usuarios no se tocan.
- La semilla aleatoria es fija: siempre salen los mismos datos, así tus resultados y los míos coinciden. Las fechas se calculan respecto al momento en que lo ejecutas.
- Solo funciona en Development: en producción lanza una excepción.
- Tarda unos 7 segundos.

Úsalo sin miedo cada vez que quieras volver a un estado limpio. Antes de sembrar por primera vez hice una copia de la base de datos anterior (solo tenía un proveedor). Aprenderás a hacer y restaurar copias así en el Módulo 12.

---

## Lo que **no** se ha tocado

El resto del código está tal cual lo dejaste: controladores, modelos, DTOs y migraciones. Mejorarlo es justo el trabajo del curso. Algunos problemas que encontré al analizarlo se han quedado así a propósito, porque son tus primeras incidencias.
