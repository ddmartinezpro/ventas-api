# Módulo 3 · CRUD profesional

> Nivel: Básico · Antes: [Módulo 2](02-ef-core-postgresql.md) · Después: Módulo 4 (se publica al llegar)

## Objetivos

Al terminar este módulo sabrás:

- Separar el contrato de la API del modelo de base de datos con DTOs de entrada y de salida, y mapear entre ellos sin librerías mágicas.
- Validar la entrada con DataAnnotations o FluentValidation, y decidir qué reglas van en el validador y cuáles dependen de la base de datos.
- Devolver errores consistentes con ProblemDetails (RFC 9457) y centralizarlos con `IExceptionHandler`, traduciendo errores de PostgreSQL (clave foránea, unicidad) a respuestas `409`.
- Elegir el código de estado correcto en cada operación CRUD y documentarlo con `[ProducesResponseType]`, comentarios XML, Scalar y un fichero `.http`.
- Mantener los controladores finos.
- Respetar un contrato con un cliente real (el front Angular del portfolio) sin romperlo.

## Resumen

### El cliente que manda: el contrato del front

Antes de diseñar nada, mira quién consume esta API. VentasBack es el backend de la demo "Ventas" del portfolio de Angular. Ese front ya existe y espera cosas concretas. Un backend "profesional" no es el que más patrones usa, sino el que cumple su contrato de forma estable. Si cambias un nombre de campo o un código de estado, el front se rompe aunque tu backend compile y pase sus pruebas: **no rompas el front**.

**Reglas generales del contrato**

- Base `/api`, JSON en camelCase.
- Rutas: `/TipoPagos`, `/EstadoVentas`, `/CategoriaProductos`, `/Proveedores`, `/Productos`, `/Ventas`. Cada una con `GET` y `POST` sobre la colección, y `GET`, `PUT` y `DELETE` sobre `/{id}`.
- Todas las respuestas incluyen además `id`, `createdAt` y `updatedAt`.
- `PUT` y `DELETE` responden `204 No Content`: el front lee esas respuestas como texto e ignora el cuerpo.
- Las fechas se envían como `yyyy-MM-dd`.
- Los textos opcionales vacíos se envían como `''`, no como `null`. Solo las fechas vacías van como `null`.

**Campos por recurso** (`?` = opcional)

| Recurso | Respuesta | Payload |
|---|---|---|
| TipoPago | `tipoPagoNombre` | `tipoPagoNombre` |
| EstadoVenta | `nombre` | `nombre` |
| CategoriaProducto | `categoriaProductoNombre` | `categoriaProductoNombre` |
| Proveedor | `nombreApellidos`, `proveedorTelefono?`, `proveedorDireccion?` | igual |
| Producto | `productoNombre`, `descripcion?`, `productoImg?`, `cantidad`, `precio`, `precioVenta`, `fechaAdquisicion?`, `proveedor {id, nombre}`, `categoriaProducto {id, nombre}` | igual, pero con `proveedorId` y `categoriaProductoId` |
| Venta | `beneficiarioNombre`, `beneficiarioTelefono?`, `beneficiarioDireccion?`, `cantidadVenta`, `conDomicilio`, `fechaVenta`, `fechaPago?`, `fechaLiquidacion?`, `producto {id, nombre}`, `tipoPago {id, nombre}`, `estadoVenta {id, nombre}` | igual, pero con `productoId`, `tipoPagoId`, `estadoVentaId` |

Fíjate en la asimetría: la respuesta trae objetos anidados `{ id, nombre }` y el payload trae solo el id. Eso es exactamente lo que resuelven los DTOs de entrada y salida (siguiente sección).

**Cómo lee el front los errores.** La función `describeError` del front busca, en este orden:

1. `{ message }` en el cuerpo.
2. El campo `errors` de un ProblemDetails de validación (campo → lista de textos, los une).
3. `detail`.
4. `title`.
5. Si no hay nada utilizable, un texto genérico según el estado: 400/422 validación, 404 no encontrado, 409 conflicto, 5xx error de servidor.

Consecuencia práctica: un ProblemDetails bien relleno (con `detail` y, si procede, `errors`) ya es legible por el front sin tocar el front. Un `500` con una página HTML o un stack trace no lo es.

> **En VentasBack:** hoy los controladores de catálogo (por ejemplo `Controllers/TipoPagosController.cs`) responden errores con `BadRequest(new { message = "..." })` y `NotFound(new { message = ... })`. El front entiende ese formato (es el primero que busca). Cualquier cambio de formato que hagas debe seguir cayendo en alguna de las cuatro ramas de arriba.

### Por qué existen los DTOs

Un **DTO** (Data Transfer Object) es una clase que describe lo que viaja por la red, distinta de la entidad que EF Core guarda en la base de datos. Parece burocracia hasta que ves lo que evita:

1. **Over-posting (mass assignment).** Si recibes la entidad directamente como parámetro, el cliente puede enviar campos que tú no querías exponer (`id`, `createdAt`, un `esAdmin`...) y el binder los rellena. Con un DTO de entrada solo existen los campos permitidos.
2. **Acoplamiento al esquema.** Si la API devuelve la entidad, renombrar una columna o añadir una tabla cambia el JSON y rompe a los clientes. El DTO es el contrato; la entidad puede evolucionar detrás.
3. **Ciclos de serialización.** Las entidades con navegaciones bidireccionales (`Producto.Proveedor` y `Proveedor.Productos`) pueden provocar ciclos al serializar. Un DTO plano no tiene ese problema.
4. **Fugas de campos sensibles.** Hashes, notas internas, claves de auditoría: lo que no está en el DTO de salida no sale nunca por error.
5. **Versionado.** Si mañana necesitas `v2` con otra forma de respuesta, tienes dos DTOs sobre la misma entidad.

**Entrada y salida son cosas distintas.** Un `ProductoRequest` lleva `proveedorId`; un `ProductoResponse` lleva `proveedor { id, nombre }` más `id`, `createdAt`, `updatedAt`. Intentar usar una sola clase para las dos cosas acaba en campos opcionales que "a veces" se rellenan.

Los `record` son una buena forma de escribir DTOs: inmutables, cortos y con igualdad por valor:

```csharp
public sealed record TipoPagoRequest(string TipoPagoNombre);

public sealed record TipoPagoResponse(
    int Id, string TipoPagoNombre, DateTime CreatedAt, DateTime UpdatedAt);
```

Con `[ApiController]` el binder de MVC usa el constructor del record y funciona con JSON camelCase sin configuración extra. Si un valor requerido puede faltar en el JSON, recuerda que un `string` no anulable (con `Nullable` activado) se trata como obligatorio en la validación del modelo.

> **En VentasBack:** ya tienes la mitad de la idea. `Productos` y `Ventas` devuelven `ProductoResponseDto` / `VentaResponseDto` con `ReferenciaDto { id, nombre }` (mira `Dtos/` y el método `BuildProductoQuery` en `ProductosController.cs`). Los catálogos simples, en cambio, devuelven la entidad directamente. En este módulo llevas los catálogos al mismo nivel y los dos lados (entrada y salida) a un patrón consistente.

**Proyectar a DTO en la consulta.** Con `Select(x => new Dto(...))`, EF Core traduce a SQL solo las columnas necesarias y no rastrea las entidades. Es el patrón que ya usa `BuildProductoQuery`. Para escrituras necesitas la entidad (para que EF detecte los cambios); para lecturas, proyecta.

### Mapeo entre entidades y DTOs

Alguien tiene que copiar campos de un lado a otro. Tres opciones:

- **Manual** (métodos de extensión o un método estático `ToResponse()`). Es explícito, depurable y cero dependencias. Para un proyecto con seis entidades es lo más razonable.
- **Generadores en tiempo de compilación**, como [Mapperly](https://mapperly.riok.app/) (paquete `Riok.Mapperly`). Generan código C# normal en la compilación, sin reflexión en ejecución; si falta un campo, te avisa al compilar. Buena opción cuando el mapeo manual empieza a ser repetitivo.
- **Librerías de reflexión en ejecución**, como AutoMapper o Mapster. Menos código a mano, pero los fallos aparecen en ejecución. Además, **AutoMapper pasó a modelo comercial en 2025** (su mantenedor, Lucky Penny Software, lanzó una edición comercial con licencia dual). Antes de adoptarlo en un proyecto nuevo, revisa su licencia actual en NuGet.

**Recomendación para este proyecto:** mapeo manual con métodos de extensión; si te pesa, Mapperly. No añadas una librería de mapeo para seis entidades.

```csharp
public static class TipoPagoMappings
{
    public static TipoPagoResponse ToResponse(this TipoPago e) =>
        new(e.Id, e.TipoPagoNombre, e.CreatedAt, e.UpdatedAt);
}
```

Mapea **siempre en el borde**: la entidad no sale del servicio/controlador y el DTO no entra en EF.

### Validación

**Qué hace `[ApiController]` por ti.** Cuando un controlador lleva `[ApiController]`, MVC comprueba el `ModelState` antes de ejecutar la acción. Si es inválido, responde `400` con un `ValidationProblemDetails` sin que escribas ni un `if`. Su forma es:

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  "title": "One or more validation errors occurred.",
  "status": 400,
  "errors": { "TipoPagoNombre": ["The TipoPagoNombre field is required."] },
  "traceId": "00-..."
}
```

(Comprueba en tu respuesta real los textos exactos; varían con la versión.) El campo `errors` es el que `describeError` del front une y muestra. Ojo: esos mensajes salen en inglés; si quieres mensajes en español tendrás que escribirlos tú.

**DataAnnotations** (`[Required]`, `[StringLength(100)]`, `[Range]`, `[EmailAddress]`) son las reglas declarativas que MVC ya entiende. Sirven para reglas simples y por campo. Se quedan cortas para reglas condicionales (por ejemplo "si `conDomicilio` es true, `beneficiarioDireccion` es obligatoria") o entre campos (`fechaPago >= fechaVenta`), y mezclan reglas con el DTO.

**FluentValidation** extrae las reglas a una clase aparte y las escribe de forma legible:

```csharp
public sealed class TipoPagoRequestValidator : AbstractValidator<TipoPagoRequest>
{
    public TipoPagoRequestValidator()
    {
        RuleFor(x => x.TipoPagoNombre)
            .NotEmpty().WithMessage("El nombre es obligatorio.")
            .MaximumLength(100);
    }
}
```

**Cómo integrarlo hoy.** El paquete antiguo `FluentValidation.AspNetCore` (validación automática enganchada al pipeline de MVC) está **sin soporte** y la documentación oficial no lo recomienda para proyectos nuevos. Lo que recomienda es instalar `FluentValidation.DependencyInjectionExtensions`, registrar los validadores y **llamar al validador de forma explícita**:

```csharp
// Program.cs
builder.Services.AddValidatorsFromAssemblyContaining<TipoPagoRequestValidator>();

// En el controlador (o en un servicio)
var result = await validator.ValidateAsync(request, ct);
if (!result.IsValid)
    return ValidationProblem(new ValidationProblemDetails(result.ToDictionary()));
```

`ToDictionary()` devuelve campo → lista de mensajes (existe desde FluentValidation 11.1), que es justo la forma de `errors`. Así consigues un `400` con el mismo formato que el automático de MVC. Dos detalles:

- Si algún validador usa reglas asíncronas (`MustAsync`, `CustomAsync`), **hay que usar `ValidateAsync`**; `Validate` lanza una excepción.
- Existen paquetes de terceros que añaden un filtro de validación automática (por ejemplo `SharpGrip.FluentValidation.AutoValidation`). Es una opción válida si te cansa repetir las tres líneas, pero es una dependencia más que mantener.

**Qué reglas van en el validador y cuáles no.** Pregúntate: ¿puedo decidir esto mirando solo el DTO?

- *Sí* (obligatorio, longitud, rango, formato, relación entre campos del mismo DTO): validador. Responde `400` con `errors` por campo.
- *No, necesito la base de datos* (existe el proveedor `proveedorId`, el nombre no está duplicado, hay stock suficiente): son reglas de **negocio/estado**. Pertenecen a la lógica de la operación (hoy el controlador, desde el Módulo 5 un servicio), no a un validador de forma. Se pueden meter en un validador con `MustAsync`, pero mezcla responsabilidades y hace consultas escondidas.

Además, una comprobación previa a la BD **nunca es suficiente** por sí sola: entre tu `AnyAsync` y tu `SaveChangesAsync` otra petición puede insertar el mismo nombre (condición de carrera). La última palabra la tiene la restricción de la base de datos (índice único, clave foránea). Por eso necesitas ambas cosas: la comprobación previa da un mensaje bonito y barato en el caso normal; la restricción garantiza la consistencia, y tu código debe traducir su error (siguiente sección).

> **En VentasBack:** `ProductosController.Create` ya hace comprobaciones previas (`_context.Proveedores.AnyAsync(...)`) y devuelve `BadRequest`. Es la comprobación "bonita". En el ejercicio E3.2 discutirás cuáles siguen teniendo sentido cuando la traducción centralizada de errores de BD exista.

### Errores: ProblemDetails y manejo global

**ProblemDetails** es el formato estándar para describir un error HTTP en JSON: `type`, `title`, `status`, `detail`, `instance`, y extensiones propias (aquí `traceId`, y `errors` en validación). Se define en la **RFC 9457**, que sustituye (obsoleta) a la RFC 7807; el formato es compatible, y la documentación de ASP.NET Core aún menciona los dos números. El tipo de contenido es `application/problem+json`.

**Piezas de ASP.NET Core:**

| Pieza | Para qué sirve |
|---|---|
| `AddProblemDetails()` | Registra `IProblemDetailsService`, que genera respuestas ProblemDetails para errores sin cuerpo. |
| `UseExceptionHandler()` | Middleware que captura excepciones no controladas y las convierte en respuesta. Con `AddProblemDetails`, responde ProblemDetails. |
| `IExceptionHandler` | Interfaz con un método `TryHandleAsync(HttpContext, Exception, CancellationToken)`. Tu código central para excepciones conocidas. |
| `UseStatusCodePages()` | Rellena el cuerpo de respuestas 4xx/5xx que salen vacías (por ejemplo una ruta inexistente: `404` sin cuerpo). |

**Cómo se registran y en qué orden se llaman:**

```csharp
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DbExceptionHandler>();   // singleton
builder.Services.AddExceptionHandler<GlobalExceptionHandler>(); // se llaman en orden de registro

var app = builder.Build();
app.UseExceptionHandler();   // sin esto, los IExceptionHandler no se ejecutan nunca
app.UseStatusCodePages();
```

Reglas del mecanismo (verificadas en la documentación de Microsoft):

- Los handlers se invocan **en el orden en que se registran** hasta que uno devuelve `true` en `TryHandleAsync`. Devolver `false` significa "no es mío, que siga el siguiente".
- Si devuelves `true` debes haber escrito la respuesta completa (estado y cuerpo). Si devuelves `true` sin escribir nada, la respuesta termina como `404`.
- Si nadie lo maneja, el middleware aplica su comportamiento por defecto (con `AddProblemDetails`, un `500` ProblemDetails).
- **Desde .NET 10**, cuando un handler devuelve `true`, ya no se emiten por defecto los logs y métricas de esa excepción. Si quieres rastro del error, **regístralo tú** con `ILogger` dentro del handler.

**Nunca filtres detalles internos en Producción.** Mensajes de excepción, nombres de tablas, cadenas SQL o stack traces dan información a un atacante y no le sirven a un usuario. En Desarrollo la página de excepciones del desarrollador te ayuda; en Producción el `500` debe llevar un `title` genérico y un `traceId` para que puedas buscar el detalle en tus logs. El `traceId` es el puente entre "el usuario dice que falló" y "esto es lo que pasó en el servidor". Comprueba en una respuesta real que `traceId` aparece en el cuerpo.

**Errores de PostgreSQL → HTTP.** Cuando una operación viola una restricción, EF Core lanza `DbUpdateException` con la excepción del proveedor dentro (`InnerException`). Con Npgsql esa interna es `PostgresException`, que tiene `SqlState` (el código SQLSTATE), `ConstraintName`, `TableName` y `MessageText`. Los que importan aquí:

| SqlState | Significado | Respuesta |
|---|---|---|
| `23503` | Violación de clave foránea (`foreign_key_violation`) | `409 Conflict`: "el registro está en uso" (borrar algo referenciado) o `409`/`400` si el id referenciado no existe |
| `23505` | Violación de unicidad (`unique_violation`) | `409 Conflict`: duplicado |

Npgsql ofrece constantes (`PostgresErrorCodes.ForeignKeyViolation`, `PostgresErrorCodes.UniqueViolation`) para no escribir los números a mano. Patrón de coincidencia:

```csharp
if (exception is DbUpdateException { InnerException: PostgresException pg })
{
    // pg.SqlState, pg.ConstraintName ...
}
```

Todo esto lo vas a centralizar en E3.2. Mientras tanto, mantén en mente el principio: **el controlador no debería tener `try/catch` para esto**. Un handler global evita repetirlo en cada acción.

### Códigos de estado en un CRUD

| Operación | Éxito | Fallos habituales |
|---|---|---|
| `GET /recurso` | `200` con lista (puede ser `[]`) | — |
| `GET /recurso/{id}` | `200` | `404` |
| `POST /recurso` | `201 Created` + cabecera `Location` + cuerpo con el recurso creado | `400` validación, `409` conflicto |
| `PUT /recurso/{id}` | `204 No Content` (aquí) | `400`, `404`, `409` |
| `DELETE /recurso/{id}` | `204 No Content` | `404`, `409` si está en uso |

- **POST:** `CreatedAtAction(nameof(GetById), new { id }, dto)` rellena `Location` con la URL del `GET` por id. Es la forma de decir "creado, y puedes consultarlo aquí".
- **PUT: `204` o `200` con cuerpo.** Ambos son válidos en HTTP; es una **decisión de contrato**. Devolver el recurso actualizado ahorra un `GET` al cliente; `204` es más simple. En este proyecto el front ignora el cuerpo del PUT, así que se fija `204`. Si el contrato dijera lo contrario, la decisión sería otra: lo importante es decidirla una vez y aplicarla a las seis rutas.
- **`400` vs `422`.** `400 Bad Request` = la petición está mal formada o falla la validación (el valor por defecto de `[ApiController]`). `422 Unprocessable Content` = sintaxis correcta pero semánticamente inaceptable. Muchas APIs usan solo `400`; el front acepta ambos. Elige uno y sé consistente.
- **`409 Conflict`:** la petición es válida pero choca con el estado actual (nombre duplicado, registro en uso).
- **`404`** con un mensaje claro (`detail`) cuando el id no existe, en GET, PUT y DELETE.

**PUT vs PATCH.** `PUT` **reemplaza** el recurso con la representación completa que envías: si omites un campo opcional, queda en su valor vacío. `PATCH` modifica solo los campos enviados (más complejo de implementar correctamente). El front manda siempre el formulario completo, así que `PUT` encaja y no necesitas `PATCH`.

**Idempotencia.** Una operación es idempotente si repetirla produce el mismo estado final. `GET`, `PUT` y `DELETE` lo son; `POST` no (dos `POST` iguales crean dos recursos o provocan un conflicto). Detalle sutil con `DELETE`: la segunda llamada puede devolver `404` porque el recurso ya no existe; el *estado* es el mismo aunque el *código* cambie. Importa porque los clientes y proxies pueden reintentar peticiones idempotentes.

### Documentar la API

- **`[ProducesResponseType]`** declara qué estados y tipos puede devolver una acción. En controladores, los códigos que no declares **no aparecen** en el documento OpenAPI. Si la acción devuelve `ActionResult<T>`, el tipo del `200` se infiere y basta `[ProducesResponseType(StatusCodes.Status200OK)]`; para errores, declara el tipo de problema: `[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]`.
- **Comentarios XML.** Con `<GenerateDocumentationFile>true</GenerateDocumentationFile>` en el `.csproj`, `Microsoft.AspNetCore.OpenApi` (.NET 10) lee `<summary>`, `<param>`, `<returns>` y `<response code="...">` y los incluye en el documento. Ojo: `<response>` solo **describe** una respuesta ya declarada; si falta el `[ProducesResponseType]`, el código no aparece.
- **Scalar.** Es la interfaz web para explorar y probar el documento OpenAPI. Se sirve en `/scalar`, y solo en Desarrollo (las UIs de OpenAPI no deben estar abiertas en Producción).
- **Ficheros `.http`.** Son la documentación ejecutable: peticiones reales que cualquiera puede lanzar desde el editor. Un `.http` útil cubre **los casos de error además de los de éxito**: validación fallida, id inexistente, duplicado, borrado de algo en uso.

> **En VentasBack:** el fichero `VentasBack.http` ya existe con peticiones reales. Cada vez que cierres un ejercicio del módulo, añade a él las peticiones de los casos nuevos (incluidos los errores).

### Controladores finos

Un controlador es un **adaptador HTTP**: traduce petición → llamada → respuesta. Lo que le corresponde:

- Enlazar y validar la entrada (o delegar en el validador).
- Llamar a la operación.
- Elegir el código de estado y devolver el DTO.

Lo que **no** le corresponde (y acabará en un servicio en el Módulo 5): reglas de negocio ("una venta resta stock", "no se borra un registro en uso"), orquestación de varias consultas y cualquier cosa que quieras reutilizar o probar sin levantar HTTP. En este módulo el controlador aún hará algo de lógica; el criterio es no inflarlo: si una acción crece, es la señal de que parte de ella quiere ser un servicio.

Tres hábitos que sí aplican ya:

- Pasa siempre el `CancellationToken` de la acción a EF (`ToListAsync(ct)`, `SaveChangesAsync(ct)`). Si el cliente cancela, no se desperdicia trabajo en la base de datos.
- Lecturas con `AsNoTracking()` o proyección a DTO (no necesitas seguimiento de cambios para leer).
- Un solo `SaveChangesAsync` por operación: EF lo ejecuta en una transacción.

## Errores típicos

- **Devolver la entidad "porque ya funciona".** Funciona hasta que añades una navegación inversa, un campo interno o renombras una columna.
- **Reutilizar el mismo DTO para entrada y salida.** Acabas con `id` y `createdAt` que el cliente puede "enviar" y con campos opcionales ambiguos.
- **Confiar solo en la comprobación previa** (`AnyAsync`) y no en la restricción de la BD. Con dos peticiones simultáneas ambas pasan la comprobación y una falla al guardar.
- **Capturar `DbUpdateException` en cada acción** con un `try/catch` copiado. Se olvida en alguna y acaba en `500`.
- **Devolver `500` o un cuerpo vacío para un caso de negocio** (borrar algo en uso). Un `500` indica "fallo tuyo", no "el cliente pidió algo que choca con el estado".
- **Filtrar `ex.Message` o el stack trace** en el cuerpo de la respuesta de Producción.
- **Cambiar el código de PUT/DELETE (o el nombre de un campo) sin pensar en el front.** El contrato es compartido.
- **Declarar `IExceptionHandler` y olvidar `UseExceptionHandler()`.** Los handlers no se ejecutan nunca, y no hay ningún error que te lo avise.
- **Devolver `true` desde `TryHandleAsync` sin escribir la respuesta.** El resultado es un `404` confuso.
- **Contar con los logs automáticos en .NET 10** de una excepción manejada: ya no salen por defecto; regístrala tú.
- **Llamar a `Validate` con reglas asíncronas** en FluentValidation (lanza excepción; usa `ValidateAsync`).
- **Mensajes de error solo en inglés o genéricos** ("Bad Request"). El front muestra `detail` o `errors` tal cual: escríbelos para una persona.
- **Probar solo el camino feliz.** Un `.http` sin casos de error no demuestra nada sobre robustez.
- **Olvidar el `CancellationToken`** en las llamadas a EF.
- **Comparar nombres sin pensar en mayúsculas.** "Efectivo" y "efectivo" son el mismo tipo de pago para una persona, no para una comparación de cadenas literal.

## Autoevaluación

1. ¿Qué es el over-posting y cómo lo evitan los DTOs de entrada?

   <details><summary>Respuesta</summary>
   Es que el cliente envíe campos que no debía poder establecer (id, fechas de auditoría, campos internos) y el binder los copie a la entidad si ésta se recibe directamente como parámetro. Con un DTO de entrada solo existen los campos permitidos, así que los demás se ignoran.
   </details>

2. El front espera `proveedor { id, nombre }` al leer un producto pero envía `proveedorId` al crearlo. ¿Qué te dice eso sobre los DTOs?

   <details><summary>Respuesta</summary>
   Que entrada y salida son contratos distintos y necesitan DTOs distintos: uno para la petición (`proveedorId`) y otro para la respuesta (objeto anidado con `id` y `nombre`, más `id`, `createdAt`, `updatedAt`).
   </details>

3. ¿Cómo se integra FluentValidation hoy en un controlador y por qué ya no se usa el paquete `FluentValidation.AspNetCore`?

   <details><summary>Respuesta</summary>
   Se instala `FluentValidation.DependencyInjectionExtensions`, se registran los validadores (`AddValidatorsFromAssemblyContaining`) y se inyecta `IValidator<T>` para llamar a `ValidateAsync` explícitamente, devolviendo un `ValidationProblem` si no es válido. `FluentValidation.AspNetCore` (validación automática en el pipeline de MVC) ya no tiene soporte y la documentación no lo recomienda para proyectos nuevos.
   </details>

4. Quieres comprobar que el nombre de un tipo de pago no está duplicado. ¿Basta con un `AnyAsync` antes de guardar? ¿Por qué?

   <details><summary>Respuesta</summary>
   No. Entre la comprobación y el guardado otra petición puede insertar el mismo nombre (condición de carrera). La comprobación previa da un mensaje claro en el caso normal, pero la garantía real es el índice único de la base de datos; el error `23505` resultante debe traducirse a `409`.
   </details>

5. ¿Qué devuelve el cuerpo de un `[ApiController]` cuando la validación falla y qué campo usa el front para mostrar los mensajes?

   <details><summary>Respuesta</summary>
   Un `400` con `ValidationProblemDetails`. El front lee el campo `errors` (campo → lista de textos) y los une; si no existiera, usaría `detail` o `title`.
   </details>

6. ¿Qué diferencia hay entre devolver `true` y `false` en `IExceptionHandler.TryHandleAsync`, y qué debes hacer si devuelves `true`?

   <details><summary>Respuesta</summary>
   `false` significa "no manejo esta excepción" y se pasa al siguiente handler registrado (si ninguno la maneja, actúa el comportamiento por defecto del middleware). `true` detiene la cadena y obliga a haber escrito ya la respuesta completa (estado y cuerpo); si no, termina como `404`. En .NET 10, además, una excepción manejada ya no se registra sola: loguéala dentro del handler.
   </details>

7. Un borrado falla porque el tipo de pago está referenciado por ventas. ¿Qué código SQLSTATE llega, qué excepciones lo envuelven y qué estado HTTP corresponde?

   <details><summary>Respuesta</summary>
   `23503` (violación de clave foránea), dentro de una `PostgresException` que es la `InnerException` de una `DbUpdateException`. Corresponde a `409 Conflict` con un mensaje claro ("el registro está en uso..."), nunca a un `500`.
   </details>

8. ¿Por qué PUT devuelve `204` en este proyecto y qué cambia si el contrato dijera `200` con cuerpo?

   <details><summary>Respuesta</summary>
   Porque es el contrato con el front, que lee PUT como texto e ignora el cuerpo. Ambos códigos son válidos en HTTP; con `200` habría que devolver el DTO actualizado y declarar el tipo con `[ProducesResponseType]`. Lo importante es la consistencia en las seis rutas y no romper al cliente.
   </details>

## Ejercicios

> Cada ejercicio va en su rama, con su PR a `main`. No hay soluciones aquí: sí pistas. Empieza cada ejercicio leyendo el contrato de la sección "El cliente que manda".

### E3.1 · Catálogo modelo: TipoPagos

**Tipo:** CRUD "catálogo simple" · **Rama:** `ej/E3.1-tipopagos-modelo` · **Issue:** se crea en GitHub al empezar el módulo

**Ticket**

Esta es la implementación de referencia del catálogo simple. Cuando esté cerrada y revisada, se replicará el patrón en EstadoVentas, CategoriaProductos y Proveedores, así que cada decisión que tomes aquí se copiará cuatro veces. El front no debe notar ningún cambio salvo mensajes de error más claros.

**Criterios de aceptación**

- [ ] Ningún endpoint de TipoPagos devuelve ni recibe la entidad: hay DTO de entrada y de salida (`id`, `tipoPagoNombre`, `createdAt`, `updatedAt`).
- [ ] Un validador de FluentValidation comprueba el nombre: obligatorio, sin espacios de relleno (se guarda recortado) y máximo 100 caracteres. Los errores salen con el mismo formato que el `400` automático de MVC.
- [ ] El nombre es único sin distinguir mayúsculas: un duplicado responde `409` con un mensaje claro y legible por el front. La unicidad está garantizada por la base de datos, no solo por una comprobación previa.
- [ ] `PUT` y `DELETE` responden `204` en éxito, `404` si el id no existe.
- [ ] Borrar un tipo de pago que tiene ventas asociadas responde `409` con un mensaje claro. Nunca `500`.
- [ ] Todos los errores usan **un solo formato consistente**, legible por `describeError` del front: ProblemDetails (con `detail` y/o `errors`) o `{ message }`. Elige uno, aplícalo a todos los errores del controlador y justifica la elección en el PR.
- [ ] Cada acción lleva `[ProducesResponseType]` para todos los estados que puede devolver (éxitos y errores).
- [ ] El `CancellationToken` de cada acción se pasa a todas las llamadas de EF.
- [ ] `VentasBack.http` contiene peticiones para **cada caso de éxito y cada caso de error** (validación fallida, nombre duplicado con otra capitalización, id inexistente en GET/PUT/DELETE, borrado en uso).
- [ ] El front sigue funcionando con la demo de Ventas contra tu API local en la pantalla de tipos de pago (crear, editar, borrar, ver el error).

<details><summary>Pistas</summary>

- Empieza por los DTOs y por lo que ya sabes del contrato; un `record` para la entrada y otro para la salida bastan. Escribe un método de extensión `ToResponse` en lugar de repetir la conversión.
- Para la validación, registra los validadores en `Program.cs` e inyecta `IValidator<...>` en el controlador. Si algo falla, `ValidationProblem` con `ToDictionary()` de FluentValidation te da el formato estándar.
- La unicidad insensible a mayúsculas es una decisión de **base de datos**. PostgreSQL permite índices sobre expresiones (por ejemplo sobre `lower(columna)`); EF Core no los expresa directamente en el modelo, así que piensa qué herramienta de migraciones te deja ejecutar SQL. Alternativa a investigar: el tipo `citext`.
- Después de crear el índice, prueba a insertar `Efectivo` y `efectivo` y observa qué excepción llega al controlador y qué `SqlState` trae.
- Para el borrado en uso, decide primero qué comportamiento de borrado de EF tiene la relación (Módulo 2) y qué ocurre en la base de datos cuando se viola. ¿Qué excepción sale?
- Para el cuerpo del error: lee `describeError` en el front y comprueba qué rama usa cada formato que consideras. Recuerda que ProblemDetails no lleva `message`.
- `.http`: usa una variable para la base de la URL y nombra cada petición, para poder ejecutarlas una a una. Para "id inexistente" usa un id alto y fijo.
- Comprueba cada código de estado con la herramienta, no a ojo: ejecuta cada petición del `.http` y anota el estado real.
</details>

**Qué revisaré:** que no queda ninguna entidad en la superficie de la API; que el formato de error es único y está justificado; que la unicidad y el borrado en uso dependen de la restricción de la base de datos (y qué pasa con dos peticiones simultáneas); que `PUT` y `DELETE` cumplen el contrato; que el `.http` demuestra los casos de error; y que el patrón es lo bastante limpio para copiarlo tal cual a los otros tres catálogos.

### E3.2 · Manejo global de errores

**Tipo:** transversal · **Rama:** `ej/E3.2-errores-globales` · **Issue:** se crea en GitHub al empezar el módulo

**Ticket**

"El front muestra 'Error inesperado' y en los logs salen stack traces; necesitamos errores consistentes." Hay que centralizar el tratamiento de excepciones para que cualquier fallo de base de datos o inesperado llegue al cliente como un error claro y seguro, y para que lo que no es un endpoint (una ruta inexistente) tenga el mismo formato.

**Criterios de aceptación**

- [ ] Un `IExceptionHandler` traduce `DbUpdateException` con `PostgresException`: `23503` → `409` ("el registro está en uso..."), `23505` → `409` (duplicado). Los mensajes se leen bien en el front.
- [ ] Cualquier otra excepción responde `500` con ProblemDetails que incluye `traceId` y **no** contiene stack trace ni el mensaje interno de la excepción cuando el entorno es Producción.
- [ ] Los errores se registran con una plantilla estructurada de `ILogger` (propiedades, no concatenación de cadenas), incluyendo el `traceId` y el `SqlState` cuando aplique.
- [ ] `AddProblemDetails()` + `UseExceptionHandler()` + `UseStatusCodePages()` configurados: una ruta que no existe responde también con ProblemDetails (`404`), no con un cuerpo vacío.
- [ ] Probado ejecutando con `ASPNETCORE_ENVIRONMENT=Production` además de Development; pegas en el PR un ejemplo de respuesta de cada caso (409 por FK, 409 por unicidad, 500 genérico y 404 de ruta inexistente).
- [ ] Los casos del `.http` de E3.1 siguen devolviendo el estado esperado.
- [ ] En la descripción del PR hay una discusión razonada: qué comprobaciones previas de E3.1 (si las hay) ahora son redundantes y cuáles siguen teniendo sentido. Considera comprobar antes de guardar frente a depender de la restricción de la BD, y las condiciones de carrera.

<details><summary>Pistas</summary>

- El esqueleto es: una clase que implementa `IExceptionHandler`, registrada con `AddExceptionHandler<T>()`, y `UseExceptionHandler()` **sin argumentos** en el pipeline. Si no llamas a `UseExceptionHandler`, no se ejecuta nada.
- Piensa en dos handlers (uno específico de BD que devuelve `false` si no le toca, y uno general que lo recoge todo) y en el orden en que los registras.
- Dentro del handler, `IProblemDetailsService.TryWriteAsync` genera el cuerpo siguiendo la configuración global y te evita montar el JSON a mano. Si construyes el `ProblemDetails` tú, recuerda fijar `Status`, `Title` y `Detail`, y el código de estado de la respuesta.
- En .NET 10 una excepción manejada ya no se loguea sola: loguéala tú dentro del handler (con `ILogger<T>` y propiedades con nombre).
- Mira qué hace tu configuración en Development: la página de excepciones del desarrollador puede enmascarar lo que quieres comprobar. Para probar el comportamiento de Producción, cambia la variable de entorno al lanzar la app.
- Para `UseStatusCodePages`, fíjate en su posición en el pipeline respecto a los endpoints y en que solo actúa sobre respuestas 4xx/5xx **sin cuerpo**.
- Distingue en `PostgresException` entre `SqlState`, `ConstraintName` y `TableName`: el nombre de la restricción te permite dar un mensaje más específico, pero ¿quieres filtrar ese nombre al cliente?
- Para la discusión: imagina dos peticiones simultáneas con el mismo nombre. ¿Qué respuesta recibe cada una según uses solo la comprobación previa, solo la restricción, o ambas?
</details>

**Qué revisaré:** que no se filtra ningún detalle interno en Producción (compruebo el cuerpo real); que el orden y los `true`/`false` de los handlers tienen sentido; que los logs son estructurados y útiles; que la ruta inexistente devuelve ProblemDetails; y la calidad del razonamiento sobre redundancia y condiciones de carrera.

**Cierre de cada ejercicio.** Abre un PR a `main` con una descripción que incluya: **qué** cambia, **cómo probarlo** (comandos, peticiones del `.http`, resultados esperados) y las **decisiones** que tomaste y por qué. Después pídeme: "revisa E3.1" (o "revisa E3.2").

## Para profundizar

- [FluentValidation: integración con ASP.NET Core](https://docs.fluentvalidation.net/en/latest/aspnet.html) (estado de `FluentValidation.AspNetCore`, validación manual y registro de validadores).
- [FluentValidation: reglas asíncronas](https://docs.fluentvalidation.net/en/latest/async.html)
- [Manejar errores en ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/error-handling?view=aspnetcore-10.0) (`IExceptionHandler`, `UseExceptionHandler`, `UseStatusCodePages`).
- [Manejar errores en APIs de ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/web-api/handle-errors?view=aspnetcore-10.0) (ProblemDetails, `AddProblemDetails`, `CustomizeProblemDetails`).
- [RFC 9457: Problem Details for HTTP APIs](https://www.rfc-editor.org/rfc/rfc9457) (sustituye a la RFC 7807).
- [Tipos de retorno de acciones en controladores](https://learn.microsoft.com/en-us/aspnet/core/web-api/action-return-types?view=aspnetcore-10.0) (`ActionResult<T>`, `IActionResult`, `TypedResults`).
- [Incluir metadatos en documentos OpenAPI](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/openapi/include-metadata?view=aspnetcore-10.0) (`[ProducesResponseType]` con controladores).
- [Comentarios XML en OpenAPI](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/openapi/openapi-comments?view=aspnetcore-10.0)
- [Usar los documentos OpenAPI generados](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/openapi/using-openapi-documents?view=aspnetcore-10.0) (Scalar).
- [Npgsql: códigos de error de PostgreSQL](https://www.npgsql.org/doc/api/Npgsql.PostgresErrorCodes.html) y [`PostgresException`](https://www.npgsql.org/doc/api/Npgsql.PostgresException.html).
- [Mapperly](https://mapperly.riok.app/docs/getting-started/installation/) (generador de mapeos en tiempo de compilación).
