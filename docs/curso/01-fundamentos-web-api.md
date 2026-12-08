# Módulo 1 · Fundamentos de una Web API en ASP.NET Core

> Nivel: Básico · Antes: [Módulo 0](00-puesta-a-punto.md) · Después: [Módulo 2](02-ef-core-postgresql.md)

## Objetivos

Al terminar este módulo podrás:

- Explicar qué hace cada método HTTP y elegir el código de estado correcto para cada respuesta de un CRUD.
- Seguir el camino de una petición desde Kestrel hasta tu acción de controlador y de vuelta como JSON, y saber en qué punto intervenir.
- Leer `Program.cs` línea a línea y colocar un middleware en la posición correcta del pipeline.
- Registrar servicios en el contenedor de DI con el ciclo de vida adecuado y reconocer una *captive dependency*.
- Configurar la app por entorno (appsettings, user-secrets, variables de entorno) y validar esa configuración al arrancar con el patrón Options.
- Escribir acciones `async` que propagan `CancellationToken`, y registrar con `ILogger<T>` usando plantillas estructuradas.
- Probar la API con Scalar y archivos `.http`, y depurar con el debugger de Rider.

Si aún no tienes el proyecto corriendo (SDK, PostgreSQL, user-secrets, `dotnet tool restore`, seeder), empieza por el [Módulo 0](00-puesta-a-punto.md); aquí no se repite.

## Resumen

### 1. HTTP y REST en lo esencial

HTTP es un protocolo petición/respuesta. Una petición lleva un **método**, una **URL**, **cabeceras** y, a veces, un **cuerpo**. La respuesta lleva un **código de estado**, cabeceras y, a veces, un cuerpo.

**Métodos y sus propiedades.** *Segura* = no modifica el estado del servidor. *Idempotente* = repetir la misma petición N veces deja el servidor igual que hacerla una sola vez.

| Método | Uso en un CRUD | Segura | Idempotente |
|--------|----------------|:------:|:-----------:|
| `GET` | Leer un recurso o una lista | sí | sí |
| `POST` | Crear un recurso (el servidor asigna el id) | no | no |
| `PUT` | Reemplazar un recurso completo | no | sí |
| `PATCH` | Modificar parcialmente | no | no (depende) |
| `DELETE` | Borrar | no | sí |
| `OPTIONS` | Preguntar qué se permite (preflight de CORS) | sí | sí |

Por qué importa: un cliente o proxy puede reintentar sin miedo un `GET` o un `PUT` tras un corte de red; reintentar un `POST` puede crear dos ventas.

**Familias de códigos de estado.**

| Familia | Significa | Quién se equivocó |
|---------|-----------|-------------------|
| 2xx | Éxito | — |
| 3xx | Redirección | — |
| 4xx | Error del cliente | El que llama |
| 5xx | Error del servidor | Tu código o tu infraestructura |

Los que usa un CRUD:

| Código | Cuándo |
|--------|--------|
| `200 OK` | GET, PUT correcto con cuerpo |
| `201 Created` | POST correcto; incluye cabecera `Location` con la URL del recurso nuevo |
| `204 No Content` | DELETE (o PUT) correcto sin cuerpo |
| `400 Bad Request` | La petición es inválida (JSON mal formado, validación fallida) |
| `401 Unauthorized` | No sabemos quién eres (falta autenticación) |
| `403 Forbidden` | Sabemos quién eres, pero no puedes |
| `404 Not Found` | El recurso no existe |
| `409 Conflict` | El estado actual lo impide (p. ej. borrar algo en uso) |
| `500 Internal Server Error` | Excepción no controlada |

**Cabeceras** que verás a diario: `Content-Type` (formato del cuerpo que envías), `Accept` (formato que quieres), `Location`, `Origin` (la pone el navegador, base de CORS), `Authorization`.

**JSON y camelCase.** ASP.NET Core serializa con `System.Text.Json`. Por defecto, en aplicaciones web, convierte los nombres de propiedad a **camelCase**: la propiedad C# `NombreApellidos` viaja como `nombreApellidos`. Al deserializar, la comparación no distingue mayúsculas/minúsculas. Por eso un front en TypeScript recibe `nombreApellidos` sin que tú hagas nada.

> **En VentasBack:** abre `VentasBack/Models/Proveedor.cs` y compara sus propiedades con el JSON que devuelve `GET /api/proveedores` en Scalar.

**REST** es un estilo, no un estándar: recursos como sustantivos en plural (`/api/proveedores`, `/api/proveedores/5`), el verbo lo pone el método HTTP, y códigos de estado con significado. No es dogma; es una convención que el front y cualquiera que consuma tu API ya espera.

### 2. La vida de una petición

Una petición `POST /api/proveedores` atraviesa estas etapas:

```
Cliente ──► Kestrel ──► [ middleware 1 → middleware 2 → … ] ──► Routing ──► Endpoint
                                                                            │
                          Model binding ◄── (JSON, ruta, query, form) ◄─────┘
                                │
                 ¿ModelState válido? ── no ──► 400 automático ([ApiController])
                                │ sí
                         Acción del controlador ──► IActionResult / ActionResult<T>
                                │
                      Serialización (System.Text.Json) ──► respuesta ──► vuelta por los middleware
```

- **Kestrel** es el servidor web integrado de ASP.NET Core. Escucha en un puerto (en local, el de `Properties/launchSettings.json`), parsea HTTP y construye un `HttpContext`.
- **Middleware** son componentes encadenados. Cada uno recibe el `HttpContext`, puede actuar **antes** y **después** del siguiente (`await next()`), o cortocircuitar y responder él mismo. Es una cebolla: la petición entra capa a capa y la respuesta sale en orden inverso.
- **Routing** decide qué *endpoint* (acción) atiende la URL y el método.
- **Model binding** rellena los parámetros de la acción a partir de la petición.
- **`[ApiController]`** añade comportamientos automáticos: valida el modelo y responde `400` con un `ProblemDetails` si no es válido, infiere el origen de los parámetros, y exige routing por atributos.

**Orígenes del model binding.**

| Atributo | De dónde lee | Ejemplo |
|----------|--------------|---------|
| `[FromRoute]` | Segmentos de la URL | `/api/productos/{id}` |
| `[FromQuery]` | Query string | `/api/productos?categoriaId=3` |
| `[FromBody]` | Cuerpo (JSON) | un DTO en un `POST` |
| `[FromForm]` | `multipart/form-data` o `x-www-form-urlencoded` | subida de ficheros |
| `[FromHeader]` | Cabeceras | `X-Request-Id` |
| `[FromServices]` | Contenedor de DI | un servicio en la acción |

Con `[ApiController]` no siempre hay que escribirlos: los tipos complejos se infieren `[FromBody]`, los parámetros que aparecen en la plantilla de ruta se infieren `[FromRoute]`, y el resto simple, `[FromQuery]`. Es buena práctica ser explícito cuando haya duda (en especial con `IFormFile`, que es `[FromForm]`).

**Un 400 automático se ve así** (cuerpo `ProblemDetails`, estándar RFC 9457):

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  "title": "One or more validation errors occurred.",
  "status": 400,
  "errors": { "NombreApellidos": ["The NombreApellidos field is required."] }
}
```

Las reglas que lo producen salen de DataAnnotations (`[Required]`, `[StringLength]`, `[Range]`…) en el DTO, y de la nulabilidad: con nullable reference types activos, una propiedad `string` no nula sin valor por defecto se trata como requerida.

**Resultado → respuesta.** La acción devuelve un `IActionResult` o un `ActionResult<T>`. Helpers de `ControllerBase`: `Ok(x)` (200), `CreatedAtAction(...)` (201 + `Location`), `NoContent()` (204), `BadRequest(x)` (400), `NotFound(x)` (404), `Conflict(x)` (409). Si devuelves directamente un objeto, es un 200.

#### `Program.cs` paso a paso

Este es el esqueleto del proyecto en el estado con el que empiezas el curso. Léelo con calma; es el mapa de todo lo demás.

```csharp
var builder = WebApplication.CreateBuilder(args);          // (1)

builder.Services.AddControllers();                         // (2)
builder.Services.AddOpenApi();                             // (3)

var connectionString = builder.Configuration               // (4)
    .GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("Falta la cadena de conexión…");

builder.Services.AddDbContext<AppDbContext>(o => o.UseNpgsql(connectionString)); // (5)

builder.Services.AddCors(options =>                        // (6)
{
    options.AddPolicy("AngularPolicy", policy => policy
        .WithOrigins("http://localhost:4200")
        .AllowAnyHeader()
        .AllowAnyMethod());
});

var app = builder.Build();                                 // (7)

if (app.Environment.IsDevelopment())                       // (8)
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseCors("AngularPolicy");                              // (9)
app.UseStaticFiles();                                      // (10)
app.UseAuthorization();                                    // (11)
app.MapControllers();                                      // (12)

app.Run();                                                 // (13)
```

1. `CreateBuilder(args)` crea el *host*: carga la configuración (appsettings, user-secrets, variables de entorno, `args`), el logging y el contenedor de DI, y configura Kestrel. `args` permite flags como `--seed` o `--environment`.
2. `AddControllers()` registra MVC/controladores, model binding y serialización JSON.
3. `AddOpenApi()` registra el generador de documentos OpenAPI (paquete `Microsoft.AspNetCore.OpenApi`). Genera el contrato de la API a partir de tus controladores.
4. Se lee la configuración **ya** y se falla pronto con un mensaje claro: mejor que la app no arranque a que falle con un error críptico en la primera petición (*fail fast*).
5. Se registra `AppDbContext` en el contenedor, con ciclo de vida *Scoped* por defecto (ver sección 3).
6. Se define una política de CORS con nombre. Solo **registra** la política; aún no se aplica.
7. `Build()` cierra la fase de **registro de servicios**. A partir de aquí ya no se pueden añadir servicios; empieza la fase de **configuración del pipeline**.
8. Solo en Development: `MapOpenApi()` expone el JSON del contrato (por defecto en `/openapi/v1.json`) y `MapScalarApiReference()` la UI interactiva (paquete `Scalar.AspNetCore`, en `/scalar`).
9-12. **Aquí se construye el pipeline y el orden importa.** Cada `Use…` añade un middleware al final de la cadena.
13. `Run()` arranca Kestrel y bloquea hasta que la app se detiene.

**Por qué el orden importa.** La petición recorre los middleware en el orden en que los añadiste. Reglas prácticas del orden canónico:

| Posición | Middleware | Motivo |
|----------|-----------|--------|
| 1 | Manejo de excepciones (`UseExceptionHandler`) | Debe estar fuera para capturar lo que falle más adentro |
| 2 | `UseHttpsRedirection`, `UseHsts` | Redirigir antes de hacer trabajo |
| 3 | `UseStaticFiles` | Responde ficheros sin pasar por el resto, y es barato |
| 4 | `UseRouting` (implícito en minimal hosting) | Decide el endpoint |
| 5 | `UseCors` | Debe ir antes de auth/endpoints para que **también** responda al preflight y añada sus cabeceras |
| 6 | `UseAuthentication` → `UseAuthorization` | Primero quién eres, luego qué puedes |
| 7 | Tus middleware propios | Según lo que necesiten ver |
| 8 | `MapControllers()` | El endpoint final |

Un middleware que mide tiempos totales debe ir **al principio** (para incluir a los demás); uno que necesita saber el usuario autenticado debe ir **después** de la autenticación. Cambiar dos líneas de sitio cambia el comportamiento sin que el compilador diga nada.

> **En VentasBack:** abre `VentasBack/Program.cs` y localiza los bloques de las secciones (2) a (13). Marca con un comentario en tu cuaderno, no en el código, qué middleware va antes de cuál y por qué.

Un middleware propio, en su forma de clase (la que usarás en E1.1), tiene esta forma:

```csharp
public sealed class MiMiddleware(RequestDelegate next, ILogger<MiMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        // antes del resto del pipeline
        await next(context);
        // después del resto del pipeline
    }
}

// registro en Program.cs:
app.UseMiddleware<MiMiddleware>();
```

Se puede construir con un lambda inline (`app.Use(async (ctx, next) => …)`), pero una clase es testeable, reutilizable y admite inyección por constructor.

### 3. Inyección de dependencias (DI)

En lugar de que una clase haga `new` de lo que necesita, **declara** lo que necesita en su constructor y el **contenedor** se lo entrega. Ventajas: acoplamiento bajo, pruebas con dobles, y el framework gestiona la vida y el `Dispose` de los objetos.

```csharp
// Registro (Program.cs, antes de Build)
builder.Services.AddScoped<IMiServicio, MiServicio>();

// Consumo (constructor primario, C# 12+)
public class ProductosController(AppDbContext context, IMiServicio servicio) : ControllerBase
{
    // `context` y `servicio` ya están disponibles
}
```

> **En VentasBack:** los controladores reciben `AppDbContext` por constructor (por ejemplo `VentasBack/Controllers/ProveedoresController.cs`). Nadie hace `new AppDbContext()`: lo entrega el contenedor gracias a `AddDbContext` en `Program.cs`.

**Ciclos de vida.**

| Ciclo | Instancia nueva… | Úsalo para |
|-------|------------------|------------|
| `Singleton` | Una sola vez durante toda la vida de la app | Cachés, clientes compartidos, estado global; debe ser **thread-safe** |
| `Scoped` | Una por petición HTTP (un *scope*) | `DbContext`, unidad de trabajo, estado de la petición |
| `Transient` | Cada vez que se pide | Servicios ligeros y sin estado |

**Por qué `DbContext` es Scoped.** Un `DbContext` representa una unidad de trabajo: lleva un seguimiento de cambios (*change tracker*) y una conexión, y **no es thread-safe**. Una instancia por petición evita que dos peticiones simultáneas compartan estado y se pisen. Un Singleton tendría el change tracker creciendo para siempre y accesos concurrentes; un Transient perdería la coherencia dentro de una misma petición (dos servicios verían contextos distintos).

**Captive dependency (dependencia cautiva).** Ocurre cuando un servicio de vida **larga** captura a uno de vida **corta**: un Singleton que recibe un Scoped en su constructor. El Scoped queda "cautivo" y vive tanto como el Singleton, con lo que deja de ser por-petición (y, en el caso del `DbContext`, se usa concurrentemente). Regla: un servicio solo puede depender de otros de **igual o mayor** duración que la suya.

Para detectarlo, el host de **Development** activa por defecto `ValidateScopes` y `ValidateOnBuild`: al arrancar (o al resolver) lanza una excepción si encuentra una dependencia así. En Production esas validaciones están apagadas por rendimiento, así que **desarrolla siempre en Development**.

Si un Singleton de verdad necesita un servicio Scoped, la forma legítima es inyectar `IServiceScopeFactory` y crear un scope manual cada vez que lo necesite:

```csharp
using var scope = scopeFactory.CreateScope();
var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
```

Otras reglas: registra por interfaz cuando haya varias implementaciones posibles; no uses el contenedor como *service locator* (`GetService` suelto) salvo en casos como el de arriba.

### 4. Configuración

La configuración es un diccionario plano clave→valor construido por **proveedores** (*providers*) en un orden. Si dos proveedores definen la misma clave, **gana el último**. Orden por defecto en `WebApplication.CreateBuilder`, de menor a mayor precedencia:

| # | Fuente | Notas |
|---|--------|-------|
| 1 | `appsettings.json` | Valores base, **se versiona** (sin secretos) |
| 2 | `appsettings.{Environment}.json` | Sobrescribe lo anterior en ese entorno |
| 3 | user-secrets | **Solo en Development**; viven fuera del repo, en tu perfil de usuario |
| 4 | Variables de entorno | Lo normal en producción |
| 5 | Argumentos de línea de comandos | `--Clave=valor`, la máxima precedencia |

**Jerarquía y separadores.** En JSON las secciones se anidan; en variables de entorno y línea de comandos se aplanan. Se usa `:` como separador en JSON/código (`Cors:OrigenesPermitidos`) y **`__` (doble guion bajo)** en variables de entorno, porque `:` no es válido en todos los sistemas. Los elementos de un array se indexan: `Cors__OrigenesPermitidos__0`, `Cors__OrigenesPermitidos__1`.

```json
{ "App": { "Nombre": "VentasBack", "Version": "1.0.0" } }
```
```
App__Version=1.2.0           (variable de entorno, sobrescribe el JSON)
```

**Entornos.** `ASPNETCORE_ENVIRONMENT` (o `DOTNET_ENVIRONMENT`) vale `Development`, `Staging` o `Production` (por defecto `Production` si no se define). Controla qué `appsettings.{Environment}.json` se carga, si hay user-secrets, y lo que hagas con `app.Environment.IsDevelopment()`. Rider lo fija a `Development` con los perfiles de `launchSettings.json`.

> **En VentasBack:** `appsettings.json` deja `ConnectionStrings:DefaultConnection` vacío a propósito; el valor real viene de user-secrets en local y de `ConnectionStrings__DefaultConnection` en producción. `Program.cs` lanza un error claro si falta. Lo configuraste en el [Módulo 0](00-puesta-a-punto.md).

**Leer valores.** `builder.Configuration["App:Version"]`, `GetSection("App").Get<AppOptions>()`, o `GetConnectionString("Nombre")` (atajo para `ConnectionStrings:Nombre`). Funciona, pero produce strings sueltos y errores tardíos. Lo idiomático es el **patrón Options**.

#### Patrón Options

Se enlaza una sección de configuración a una clase tipada y se inyecta ya validada:

```csharp
public sealed class AppOptions
{
    public const string Seccion = "App";

    [Required, MinLength(1)] public string Nombre  { get; init; } = "";
    [Required]               public string Version { get; init; } = "";
}

builder.Services
    .AddOptions<AppOptions>()
    .BindConfiguration(AppOptions.Seccion)
    .ValidateDataAnnotations()   // aplica los atributos de la clase
    .ValidateOnStart();          // valida al arrancar, no en el primer uso
```

Y se consume con la interfaz que corresponda:

| Interfaz | Ciclo | ¿Recarga si cambia el fichero? | Cuándo |
|----------|-------|:------------------------------:|--------|
| `IOptions<T>` | Singleton | No | Valores fijos durante la vida de la app (lo habitual) |
| `IOptionsSnapshot<T>` | Scoped | Sí, por petición | Valores que pueden cambiar entre peticiones |
| `IOptionsMonitor<T>` | Singleton | Sí, con notificación (`OnChange`) | Servicios Singleton que deben reaccionar a cambios |

```csharp
public class InfoController(IOptions<AppOptions> opciones) : ControllerBase
{
    private readonly AppOptions _app = opciones.Value;
}
```

Sin `ValidateOnStart()`, la validación ocurre **la primera vez que se lee `.Value`**: la app arranca "sana" y falla en la primera petición. Con él, un valor ausente impide el arranque con un mensaje que nombra la propiedad (`OptionsValidationException`). Eso es lo deseable en un despliegue: el fallo ocurre en el arranque, no con el usuario delante.

### 5. Controladores frente a Minimal APIs

| | Controladores | Minimal APIs |
|---|---------------|--------------|
| Estilo | Clases con atributos | Lambdas/métodos mapeados con `MapGet`, `MapPost`… |
| Filtros, binding, validación | Muy completos y automáticos (`[ApiController]`) | Más manual, mejorando en cada versión |
| Organización | Natural: una clase por recurso | Hay que agrupar a mano (`MapGroup`, métodos de extensión) |
| Rendimiento | Muy bueno | Ligeramente menor sobrecarga |
| Mejor para | APIs grandes con muchos endpoints y convenciones | Servicios pequeños, microservicios, endpoints sueltos |

Ninguno es "el nuevo y mejor": comparten Kestrel, middleware, DI y configuración. Todo lo de este módulo aplica a los dos. **VentasBack usa controladores y los mantiene**: son la forma más extendida en proyectos reales y se aprecia bien la separación por recurso.

> **En VentasBack:** cada fichero de `VentasBack/Controllers/` es un recurso. `[Route("api/[controller]")]` sustituye `[controller]` por el nombre de la clase sin "Controller": `ProveedoresController` → `/api/proveedores`.

### 6. `async`/`await` y `CancellationToken`

Una Web API pasa casi todo su tiempo **esperando** (base de datos, red, disco). Con `async`/`await`, mientras una petición espera una operación de I/O, el hilo vuelve al *thread pool* y atiende otra; sin él, cada petición bloquea un hilo y la app deja de escalar. Reglas:

- Si una operación tiene versión `async` (`ToListAsync`, `SaveChangesAsync`, `FindAsync`), úsala y haz `await`.
- Las acciones devuelven `Task<…>` (o `ValueTask`), nunca `async void`.
- No bloquees con `.Result` ni `.Wait()`: puede provocar *deadlocks* y agota hilos.
- `async` no sirve para trabajo de CPU; solo para esperas de I/O.

**`CancellationToken`.** Si el cliente cierra la conexión o cancela, ASP.NET Core lo señala en `HttpContext.RequestAborted`. Si declaras un parámetro `CancellationToken` en la acción, el framework lo enlaza automáticamente a ese token. Pásalo hacia abajo para que EF Core cancele la consulta a la base de datos en vez de seguir trabajando para nadie:

```csharp
[HttpGet]
public async Task<ActionResult<IEnumerable<Proveedor>>> GetAll(CancellationToken ct)
{
    var items = await _context.Proveedores
        .OrderBy(x => x.Id)
        .ToListAsync(ct);          // se cancela si el cliente se va
    return Ok(items);
}
```

Cuando se cancela, la operación lanza `OperationCanceledException`; el framework la trata como una cancelación normal y no como un error de servidor.

### 7. Logging con `ILogger<T>`

Se inyecta `ILogger<T>` (la `T` es la clase que escribe, y aparece como categoría del mensaje). El host ya configura la consola; los niveles se ajustan en la sección `Logging` de la configuración.

**Niveles**, de menor a mayor gravedad:

| Nivel | Uso |
|-------|-----|
| `Trace` / `Debug` | Detalle para diagnóstico, apagado en producción |
| `Information` | Hitos normales ("venta creada") |
| `Warning` | Algo raro pero recuperable |
| `Error` | Una operación falló (pasa también la excepción) |
| `Critical` | La app no puede seguir |

Una línea `"Microsoft.AspNetCore": "Warning"` en `appsettings.json` significa: para categorías que empiezan por ese prefijo, mostrar `Warning` o más; para el resto, el `Default`.

**Plantillas de mensaje frente a interpolación.**

```csharp
// Bien: plantilla estructurada. {Id} es un parámetro con nombre.
logger.LogInformation("Venta {VentaId} creada por {UsuarioId}", venta.Id, usuarioId);

// Mal: interpolación. El mensaje llega ya "aplanado" a un string.
logger.LogInformation($"Venta {venta.Id} creada por {usuarioId}");
```

Con la plantilla, el proveedor de logs conserva `VentaId` y `UsuarioId` como **campos** buscables y filtrables (Seq, Application Insights, Loki…) y la cadena de formato es constante, así que se agrupa y es más barata cuando el nivel está desactivado. Con interpolación se construye el string siempre y se pierde la estructura. Los nombres van en PascalCase, y los argumentos, en el mismo orden que los marcadores. Para errores: `logger.LogError(ex, "Falló al crear la venta {VentaId}", id)`; la excepción va como primer argumento, **no** concatenada.

No registres datos sensibles (contraseñas, tokens, datos personales).

### 8. Herramientas de trabajo

**OpenAPI y Scalar.** OpenAPI es un contrato (JSON) que describe tus endpoints, parámetros y respuestas. `MapOpenApi()` lo publica y **Scalar** lo muestra como documentación interactiva en `/scalar`, desde donde puedes lanzar peticiones. Es el sustituto de Swagger UI/Swashbuckle en este proyecto. Úsalo para explorar; para peticiones que quieras conservar, usa `.http`.

**Archivos `.http`.** Son peticiones guardadas en texto plano que Rider ejecuta con un clic y que se versionan con el código:

```http
@host = http://localhost:5297

### Listar proveedores
GET {{host}}/api/proveedores
Accept: application/json

### Crear proveedor
POST {{host}}/api/proveedores
Content-Type: application/json

{
  "nombreApellidos": "Ana Pérez",
  "proveedorTelefono": "600123123",
  "proveedorDireccion": "Calle Mayor 1"
}
```

Cada `###` separa una petición. Cuentan como documentación ejecutable: añade las nuevas a `VentasBack/VentasBack.http`.

**Debugger de Rider** (ejecuta con el icono del escarabajo o "Debug"):

| Acción | Para qué |
|--------|----------|
| Breakpoint (clic en el margen) | Detener la ejecución en esa línea |
| Step Over (F8) | Ejecutar la línea actual sin entrar en las llamadas |
| Step Into (F7) | Entrar en el método llamado |
| Resume (F9) | Continuar hasta el siguiente breakpoint |
| Evaluate Expression (Alt+F8) | Calcular o inspeccionar una expresión con el estado actual |
| Breakpoint condicional | Clic derecho en el breakpoint → condición (`dto.Id == 7`) |

Truco: pon un breakpoint dentro de un middleware y otro en una acción, lanza una petición, y verás el viaje de ida y vuelta con tus propios ojos (el código posterior a `await next(context)` se ejecuta al volver).

## Errores típicos

- **Poner un middleware en la posición equivocada.** `UseCors` después de `MapControllers`, o un middleware de tiempos al final, hace que no se aplique o que mida solo parte. Si "no hace nada", revisa el orden.
- **Modificar cabeceras después de empezar la respuesta.** Cuando el cuerpo ya empezó a enviarse, las cabeceras salieron; escribir una cabecera lanza `InvalidOperationException` ("Headers are read-only, response has already started"). Si necesitas fijar una cabecera con información que solo conoces al final (como la duración), registra un callback con `context.Response.OnStarting(...)`.
- **Olvidar `ValidateOnStart()`.** La validación de opciones se aplaza al primer uso y el despliegue "arranca bien" pero falla en la primera petición.
- **Variable de entorno con `:` en lugar de `__`.** `Cors:OrigenesPermitidos:0=…` funciona en algunos sistemas y en otros no. Usa siempre `__`.
- **Registrar con el ciclo de vida equivocado.** Un Singleton que depende de un Scoped (captive dependency) o un servicio con estado registrado como Singleton sin ser thread-safe.
- **Usar `.Result`/`.Wait()` o `async void`.** Bloquea hilos, genera deadlocks y excepciones no capturables.
- **No propagar el `CancellationToken`.** La acción acepta el token, pero la llamada a EF Core no lo recibe y la consulta sigue ejecutándose.
- **Loguear con interpolación** (`$"..."`), con lo que pierdes los campos estructurados.
- **Confiar en CORS como seguridad.** CORS lo aplica el **navegador**; `curl`, Postman o un servidor lo ignoran por completo. Protege el acceso con autenticación y autorización, no con CORS.
- **Confundir 401 y 403, o devolver 200 con un error en el cuerpo.** Los clientes y proxies deciden por el código de estado.
- **Guardar secretos en `appsettings.json`.** Se versionan. Usa user-secrets y variables de entorno.
- **Desarrollar en `Production` por accidente.** Sin `ASPNETCORE_ENVIRONMENT=Development` no cargan user-secrets, ni Scalar, ni la validación de scopes.

## Autoevaluación

**1. ¿Qué diferencia hay entre `PUT` y `POST` en cuanto a idempotencia, y por qué le importa a un cliente?**

<details><summary>Respuesta</summary>

`PUT` es idempotente: aplicar la misma petición varias veces deja el recurso en el mismo estado que aplicarla una. `POST` (crear) no lo es: repetirlo puede crear varios recursos. Al cliente le importa porque, tras un fallo de red sin saber si llegó la petición, puede reintentar un `PUT` con seguridad, pero reintentar un `POST` puede duplicar datos.

</details>

**2. Una petición llega a la API con un JSON mal formado, otra con un campo requerido ausente, y otra a un id que no existe. ¿Qué código esperas en cada caso y quién genera cada uno?**

<details><summary>Respuesta</summary>

Las dos primeras son `400 Bad Request`: el JSON mal formado y el campo requerido ausente los detecta el model binding / la validación automática de `[ApiController]`, sin ejecutar tu acción. La tercera es `404 Not Found`, que devuelve tu acción al no encontrar el recurso (`NotFound(...)`).

</details>

**3. En `Program.cs`, ¿por qué `UseCors` va antes de `MapControllers`, y qué pasaría si fuera después?**

<details><summary>Respuesta</summary>

Los middleware se ejecutan en el orden en que se añaden, y `MapControllers` es el endpoint final. `UseCors` debe ejecutarse antes para añadir las cabeceras CORS a la respuesta y contestar el preflight `OPTIONS` antes de llegar al endpoint. Si estuviera después, las peticiones ya se habrían resuelto sin pasar por CORS y el navegador bloquearía las respuestas.

</details>

**4. ¿Por qué se registra `DbContext` como Scoped y no como Singleton?**

<details><summary>Respuesta</summary>

Porque un `DbContext` es una unidad de trabajo con seguimiento de cambios y una conexión, y no es thread-safe. Una instancia por petición evita que peticiones simultáneas compartan estado y accedan a la vez al mismo objeto, y evita que el change tracker acumule entidades durante toda la vida de la aplicación.

</details>

**5. Un Singleton recibe por constructor un servicio Scoped. ¿Cómo se llama el problema, qué pasa en Development y cómo se resuelve sin cambiar el ciclo de vida?**

<details><summary>Respuesta</summary>

Es una *captive dependency*. En Development el contenedor valida scopes (`ValidateScopes`/`ValidateOnBuild`) y lanza una excepción al construir/resolver. Se resuelve inyectando `IServiceScopeFactory` en el Singleton, creando un scope manual cuando necesite el servicio Scoped y resolviéndolo de ese scope.

</details>

**6. Defines `App:Version` en `appsettings.json` y también la variable de entorno `App__Version`. ¿Cuál gana? ¿Y si además la pasas con `--App:Version=9` por línea de comandos?**

<details><summary>Respuesta</summary>

Gana la variable de entorno sobre el JSON, porque los proveedores se leen en orden y el último gana. Con el argumento de línea de comandos, gana este: tiene la máxima precedencia por defecto.

</details>

**7. ¿Qué diferencia hay entre `IOptions<T>`, `IOptionsSnapshot<T>` e `IOptionsMonitor<T>`, y qué añade `ValidateOnStart()`?**

<details><summary>Respuesta</summary>

`IOptions<T>` es Singleton y no recarga cambios. `IOptionsSnapshot<T>` es Scoped y relee la configuración en cada petición. `IOptionsMonitor<T>` es Singleton y expone el valor actual con notificación de cambios (`OnChange`). `ValidateOnStart()` hace que las validaciones se ejecuten al arrancar la aplicación en lugar de en el primer uso de `.Value`, de modo que una configuración inválida impide el arranque.

</details>

**8. ¿Por qué `logger.LogInformation("Venta {Id} creada", id)` es mejor que `logger.LogInformation($"Venta {id} creada")`?**

<details><summary>Respuesta</summary>

La plantilla mantiene `Id` como campo estructurado, filtrable y buscable en el sistema de logs, y la cadena de formato es constante (agrupable, y no se construye si el nivel está desactivado). La interpolación crea el texto siempre y se pierde la estructura.

</details>

## Ejercicios

Los tres ejercicios son independientes entre sí. El E1.1 sirve además para **calibrar el ritmo del nivel básico**: la revisión me dirá si el ritmo y el nivel de detalle de los siguientes módulos son los adecuados para ti o hay que ajustarlos.

### E1.1 · Diagnóstico — endpoint de información y middleware de tiempos
**Tipo:** diagnóstico · **Rama:** `ej/E1.1-info-y-tiempos` · **Issue:** [#1](https://github.com/ddmartinezpro/ventas-api/issues/1)

**Ticket** (de Operaciones): «Cuando algo va mal en producción no sabemos qué versión está desplegada, ni cuánto tarda cada petición. Necesitamos un endpoint para consultar la versión y el entorno, y que cada respuesta nos diga cuánto ha tardado el servidor. Además queremos ver esos tiempos en los logs.»

**Criterios de aceptación**
- [ ] `GET /api/info` devuelve `{ nombre, version, entorno, horaServidorUtc }` (camelCase, hora en UTC).
- [ ] `nombre` y `version` salen de la sección de configuración `App` mediante el patrón Options, con validación al arrancar: si falta `version`, la aplicación **no arranca** y el mensaje de error indica qué falta.
- [ ] Un middleware **implementado como clase** (no lambda inline) mide cada petición con `Stopwatch`, añade la cabecera de respuesta `X-Elapsed-Ms` y escribe **una línea de log estructurada** con método, ruta, código de estado y milisegundos.
- [ ] El middleware está colocado en la posición correcta del pipeline, y en la PR se justifica por qué ahí y no en otra.
- [ ] Las peticiones nuevas están añadidas a `VentasBack/VentasBack.http`.

<details><summary>Pistas</summary>

- Para el Options, mira `AddOptions<T>().BindConfiguration(...)`, `ValidateDataAnnotations()` y `ValidateOnStart()`. Prueba a quitar `App:Version` de la configuración y comprueba que el fallo ocurre al arrancar, no en la primera petición.
- La clase del middleware necesita un constructor con `RequestDelegate` y un método `InvokeAsync(HttpContext)`; se registra con `UseMiddleware<T>()`.
- **Gotcha:** si intentas escribir la cabecera después de `await next(context)`, es probable que la respuesta ya haya empezado y falle. Busca `Response.OnStarting` y piensa dónde calculas el tiempo y dónde lo escribes.
- Piensa qué tiempo quieres medir: si el middleware está más adentro, ¿incluye el trabajo de los demás? ¿Y si una excepción atraviesa el pipeline?
- Para el log, `{Metodo}`, `{Ruta}`, `{Estado}` y `{Ms}` como marcadores con nombre; nada de `$""`.
- El entorno lo da `IWebHostEnvironment.EnvironmentName`.

</details>

**Qué revisaré:** que la validación realmente impide el arranque (y cómo lo has probado), la posición del middleware y su justificación, que el log es estructurado, que la cabecera aparece también en respuestas de error y en los 404, que no hay secretos ni valores fijos en el código, y que el `.http` es útil para otra persona.

### E1.2 · Investigación — ciclos de vida de DI
**Tipo:** investigación · **Rama:** `ej/E1.2-ciclos-de-vida-di` · **Issue:** [#2](https://github.com/ddmartinezpro/ventas-api/issues/2)

**Ticket** (del equipo): «En la revisión de código salió que nadie en el equipo tiene claro la diferencia real entre Singleton, Scoped y Transient. Antes de tocar nada más, necesitamos una demostración práctica con evidencias, y entender qué pasa si alguien mete un `DbContext` en un servicio equivocado.»

**Criterios de aceptación**
- [ ] Un servicio mínimo que exponga un `Guid` generado al construirse, registrado **tres veces** (Singleton, Scoped y Transient) detrás de **interfaces distintas**.
- [ ] Un endpoint de diagnóstico disponible **solo en Development** que inyecta los tres en el controlador y además a través de un segundo servicio que también los recibe, y devuelve todos los Guids.
- [ ] Haces **dos peticiones** seguidas y rellenas una tabla con los Guids observados en `docs/curso/respuestas/E1.2.md`, con una explicación propia de cada comportamiento (qué cambia entre peticiones, qué cambia dentro de la misma petición).
- [ ] Haces que un Singleton dependa de `AppDbContext`, arrancas en Development, **pegas el error de arranque** completo en el documento, explicas por qué ocurre (captive dependency) y propones y describes la forma legítima de resolverlo (`IServiceScopeFactory`).
- [ ] El código de la demostración **no llega a `main`** o queda protegido para que solo exista en Development; justificas la decisión en la PR.

<details><summary>Pistas</summary>

- Una interfaz vacía por ciclo de vida (`ISingletonGuid`, `IScopedGuid`, `ITransientGuid`) con una sola implementación base te evita copiar código tres veces.
- Fíjate especialmente en el Transient: ¿es igual el Guid en el controlador y en el segundo servicio dentro de la **misma** petición? ¿Y el Scoped?
- Para limitar a Development, hay dos sitios donde puede hacerse (el registro y el endpoint); piensa cuál es más seguro y por qué. Un endpoint de diagnóstico expuesto en producción es una fuga de información.
- Para el error de captive dependency, no cambies el entorno: ejecuta en Development y lee el mensaje; menciona qué servicio y qué dependencia nombra.
- El experimento del `DbContext` es para **ver el error**, no para dejarlo en la rama final: documenta el mensaje y revierte el cambio, o déjalo en una rama separada.

</details>

**Qué revisaré:** que la tabla coincide con lo que el código haría realmente (puedo ejecutarlo), que las explicaciones son tuyas y precisas (no copiadas de la teoría), que el error pegado es el real, y que la solución con `IServiceScopeFactory` está bien razonada incluyendo cuándo **no** hace falta.

### E1.3 · CORS configurable por entorno
**Tipo:** configuración · **Rama:** `ej/E1.3-cors-por-entorno` · **Issue:** [#3](https://github.com/ddmartinezpro/ventas-api/issues/3)

**Ticket** (de Producto): «El front se publicará en https://ddmartinezpro.github.io y habrá dominios de previsualización. Hoy el origen permitido está escrito a mano en el código y cada cambio exige recompilar. Queremos configurarlo por entorno y que sea imposible desplegar sin él.»

**Criterios de aceptación**
- [ ] Los orígenes permitidos salen de la configuración `Cors:OrigenesPermitidos` (un array).
- [ ] En Development el valor es `http://localhost:4200`; en Production se define con variable de entorno (`Cors__OrigenesPermitidos__0=...`) sin tocar el código ni ningún fichero versionado con valores de producción.
- [ ] En Production, si la lista está vacía o no existe, la aplicación **falla al arrancar** con un mensaje claro.
- [ ] Verificas con `curl` o `.http` un preflight `OPTIONS` con un `Origin` permitido y otro **no** permitido, y explicas en la PR qué diferencia hay en las cabeceras de respuesta.
- [ ] La variable queda documentada en el README del proyecto.
- [ ] La PR incluye un párrafo propio explicando por qué CORS no es un mecanismo de seguridad de la API.

<details><summary>Pistas</summary>

- Un preflight es un `OPTIONS` con las cabeceras `Origin`, `Access-Control-Request-Method` y, a menudo, `Access-Control-Request-Headers`. Compara si la respuesta incluye o no `Access-Control-Allow-Origin`.
- `GetSection("Cors:OrigenesPermitidos").Get<string[]>()` te da el array; ¿qué devuelve si no existe?
- Piensa si quieres que el fallo rápido se aplique solo en Production o en todos los entornos, y por qué.
- Para probar la variable de entorno sin cambiar ficheros, puedes definirla solo para el proceso que lanzas.
- Cuidado con la barra final en los orígenes: `https://x.github.io` y `https://x.github.io/` no son el mismo origen.

</details>

**Qué revisaré:** que no queda ningún origen escrito a mano en el código, que el fallo en Production es real y el mensaje es útil, que has probado el caso permitido y el no permitido y entiendes la diferencia, que el README sirve a quien despliega, y que tu explicación sobre CORS y seguridad es correcta.

---

**Cómo entregar cada ejercicio:** abre una PR hacia `main` desde su rama (`ej/E1.x-slug`). La descripción debe contener **qué** has hecho, **cómo probarlo** (comandos o peticiones `.http`) y las **decisiones** que tomaste y por qué. Cuando esté lista, pídeme a Claude: «revisa E1.x».

## Para profundizar

- [Middleware de ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/middleware/) (orden, `Use`/`Run`/`Map`, middleware como clase)
- [Inyección de dependencias en ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/dependency-injection) (ciclos de vida, validación de scopes)
- [Configuración en ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/configuration/) (proveedores y orden de precedencia)
- [Patrón Options](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/configuration/options) (`IOptions`, `IOptionsSnapshot`, `IOptionsMonitor`, validación)
- [Secretos en desarrollo (user-secrets)](https://learn.microsoft.com/en-us/aspnet/core/security/app-secrets)
- [Enrutamiento](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/routing)
- [Model binding](https://learn.microsoft.com/en-us/aspnet/core/mvc/models/model-binding)
- [Crear una Web API (tutorial)](https://learn.microsoft.com/en-us/aspnet/core/tutorials/first-web-api)
- [Elegir entre controladores y Minimal APIs](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/apis)
- [Logging en .NET y ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/logging/)
- [Habilitar CORS](https://learn.microsoft.com/en-us/aspnet/core/security/cors)
- [Generar documentos OpenAPI](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/openapi/overview)
- [Servidor web Kestrel](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/servers/kestrel)
