# Módulo 2 · EF Core y PostgreSQL

> Nivel: Básico · Antes: [Módulo 1](01-fundamentos-web-api.md) · Después: [Módulo 3](03-crud-profesional.md)

En este módulo trabajas la capa que está debajo de los controladores: cómo EF Core traduce tus clases a tablas, cómo evolucionas el esquema con migraciones, cómo se escriben las consultas LINQ y, sobre todo, el SQL que EF genera por ti. Si no entiendes el SQL, no entiendes tu aplicación. Parte de la puesta en marcha (herramientas, secretos, base de datos con datos) está en [00 · Puesta a punto](00-puesta-a-punto.md); aquí damos por hecho que ya la hiciste.

## Objetivos

Al terminar el módulo sabrás:

- Elegir entre EF Core, Dapper y SQL a mano según el caso.
- Explicar qué hace el `DbContext`, el change tracker y `SaveChanges`.
- Modelar entidades y relaciones con Fluent API y saber qué crea cada decisión en PostgreSQL.
- Elegir los tipos correctos de PostgreSQL (dinero, fechas, texto) y evitar la trampa de `DateTime` y UTC.
- Crear, revisar, aplicar y revertir migraciones, incluidas las que necesitan mover datos.
- Escribir consultas LINQ que se ejecutan en la base de datos y ver el SQL que producen.
- Escribir SQL de negocio (joins, agrupaciones, CTE, funciones de ventana) en DataGrip sobre `ventasdb`.

## Resumen

### 1. ORM o SQL: qué usar y cuándo

Un **ORM** (Object-Relational Mapper) traduce entre objetos C# y filas de tablas. Tienes tres niveles de abstracción:

| Herramienta | Qué es | Úsala cuando |
|---|---|---|
| **EF Core** | ORM completo: modelo, migraciones, LINQ, change tracking | CRUD, lógica de negocio con entidades, esquema que evoluciona (el 90 % de una API como esta) |
| **Dapper** | Micro-ORM: tú escribes el SQL, él mapea filas a objetos | Consultas de lectura muy ajustadas o de rendimiento crítico, sin necesidad de tracking |
| **SQL a mano** (Npgsql directo, o `FromSql`/`ExecuteSql` de EF) | Control total | Informes complejos, operaciones masivas, funciones específicas de PostgreSQL |

No son excluyentes: es habitual usar EF Core para escribir y para el CRUD, y SQL (vía EF o Dapper) para un informe pesado. EF Core permite lanzar SQL propio con `FromSql` (devuelve entidades) y `ExecuteSqlAsync` (comandos), con parámetros seguros por interpolación.

La regla práctica: **EF Core te ahorra escribir SQL repetitivo, pero no te exime de saber SQL.** Tienes que poder leer lo que genera y decidir cuándo es mejor escribirlo tú.

> **En VentasBack:** todo el acceso a datos usa EF Core a través de `VentasBack/Data/AppDbContext.cs`. En este módulo escribirás SQL directamente en DataGrip (ejercicio E2.1) para entender qué hay detrás de lo que EF hace por ti.

### 2. DbContext, change tracker y SaveChanges

El `DbContext` es tu sesión de trabajo con la base de datos. Cada `DbSet<T>` representa una tabla.

```csharp
public DbSet<Producto> Productos => Set<Producto>();
```

Dos ideas clave:

**Change tracker.** Cuando cargas una entidad con una consulta normal, EF la "rastrea": guarda una copia de sus valores originales. Cada entidad rastreada tiene un estado (`EntityState`):

| Estado | Significado | `SaveChanges` hace |
|---|---|---|
| `Detached` | EF no la conoce | nada |
| `Unchanged` | cargada, sin cambios | nada |
| `Added` | nueva (`Add`) | `INSERT` |
| `Modified` | alguna propiedad cambió | `UPDATE` solo de lo cambiado |
| `Deleted` | marcada con `Remove` | `DELETE` |

Por eso un `PUT` típico es: cargar la entidad, asignar propiedades, `SaveChangesAsync()`. EF detecta la diferencia y genera el `UPDATE`.

**Unit of Work.** `SaveChanges` envía todos los cambios pendientes en **una única transacción implícita**: o se aplican todos o ninguno. Si necesitas que varias operaciones (por ejemplo, descontar stock y crear una venta) sean atómicas, hazlas sobre el mismo `DbContext` y llama a `SaveChanges` una vez.

El `DbContext` es **ligero y de vida corta**: en ASP.NET Core se registra como *scoped* (una instancia por petición HTTP) con `AddDbContext`. No es seguro entre hilos y no se comparte entre peticiones.

> **En VentasBack:** en `VentasBack/Controllers/VentasController.cs` el método `Create` hace `_context.Ventas.Add(item)` (estado `Added`) y `SaveChangesAsync()` (un `INSERT`). El `Update` carga con `FindAsync`, modifica propiedades y guarda (un `UPDATE`).

### 3. Modelar: convenciones, Fluent API y DataAnnotations

EF deduce mucho por **convención**: una propiedad `Id` es la clave primaria; un `string?` es nullable; un `string` no anulable es `NOT NULL`; `ProveedorId` + `Proveedor` forman una relación. Lo que la convención no cubre se configura de dos maneras:

- **DataAnnotations**: atributos sobre la clase (`[Required]`, `[MaxLength(150)]`, `[Column("x")]`). Cómodo, pero mezcla persistencia con el modelo y cubre menos casos.
- **Fluent API**: código en `OnModelCreating`. Más potente (índices, relaciones, tipos de columna, comportamiento al borrar) y deja las entidades limpias. Si ambas dicen cosas distintas, gana Fluent API.

Cuando el `OnModelCreating` crece, se reparte en clases `IEntityTypeConfiguration<T>`, una por entidad, y se cargan con `modelBuilder.ApplyConfigurationsFromAssembly(...)`. No es obligatorio, pero con 8 entidades ya compensa.

```csharp
public class ProductoConfiguration : IEntityTypeConfiguration<Producto>
{
    public void Configure(EntityTypeBuilder<Producto> entity)
    {
        entity.ToTable("productos");
        entity.Property(e => e.ProductoNombre).HasMaxLength(150).IsRequired();
    }
}
```

> **En VentasBack:** `AppDbContext.OnModelCreating` usa Fluent API para todo: nombres de tabla (`ToTable("productos")`), nombres de columna (`HasColumnName("precioVenta")`), longitudes (`HasMaxLength(150)`), tipos (`HasColumnType("numeric(10,2)")`) y relaciones. Léelo entero con el esquema de DataGrip al lado: cada línea de Fluent API tiene su reflejo en una columna o restricción.

Un detalle que debes tener presente al escribir SQL a mano: el esquema mezcla estilos. Hay columnas en camelCase (`"beneficiarioNombre"`, `"precioVenta"`, `"cantidadVenta"`, `"fechaVenta"`, `"fechaPago"`, `"conDomicilio"`, `"categoriaProducto"`, `"tipoPago"`, `"nombreApellidos"`), otras en snake_case (`created_at`, `producto_id`, `estado_venta_id`) y la clave primaria se llama `"Id"`. Más adelante en el curso se unificará; por ahora hay que convivir con ello (ver sección 9).

### 4. Relaciones y qué crean en la base de datos

Una relación se define con una **clave foránea** (FK) en el lado "muchos" y, opcionalmente, **propiedades de navegación** en uno o ambos lados.

- **1-N (uno a muchos):** un proveedor tiene muchos productos. La FK (`proveedor_id`) vive en `productos`. Es el caso más común.
- **N-N (muchos a muchos):** un producto con muchas etiquetas y una etiqueta en muchos productos. En SQL siempre hay una **tabla intermedia**. EF Core la crea sola si declaras `List<Etiqueta>` en un lado y `List<Producto>` en el otro (*skip navigation*), o puedes modelarla tú como entidad si necesita columnas propias (por ejemplo, cantidad).
- **1-1 (uno a uno):** un usuario con un perfil. La FK va en una de las dos tablas y lleva un índice único.

```csharp
entity.HasOne(e => e.Proveedor)          // cada producto tiene un proveedor
      .WithMany(p => p.Productos)        // un proveedor tiene muchos productos
      .HasForeignKey(e => e.ProveedorId)
      .OnDelete(DeleteBehavior.Restrict);
```

**DeleteBehavior** decide qué hace PostgreSQL (y EF) al borrar el registro padre:

| Valor | En la base de datos | Efecto |
|---|---|---|
| `Restrict` | `ON DELETE RESTRICT` | No deja borrar un padre con hijos: error de FK |
| `Cascade` | `ON DELETE CASCADE` | Al borrar el padre se borran los hijos |
| `SetNull` | `ON DELETE SET NULL` | Pone la FK a `NULL` (requiere FK anulable) |
| `NoAction` | `ON DELETE NO ACTION` | Similar a `Restrict`, comprobado al final de la sentencia |

`Cascade` es cómodo y peligroso: un borrado puede arrastrar miles de filas. Úsalo solo cuando el hijo no tiene sentido sin el padre.

> **En VentasBack:** `Venta` → `Producto`, `TipoPago` y `EstadoVenta` y `Producto` → `Proveedor` y `CategoriaProducto` usan `Restrict`: no puedes borrar un proveedor que tiene productos. En cambio `UsuarioAdjunto` → `Usuario` usa `Cascade`: al borrar un usuario se borran sus adjuntos. Compruébalo en DataGrip: abre el DDL de `usuario_adjuntos` y de `ventas` y busca `ON DELETE`.

### 5. Tipos de PostgreSQL que debes dominar

| Concepto | Tipo recomendado | Notas |
|---|---|---|
| Clave autonumérica | `integer GENERATED BY DEFAULT AS IDENTITY` | Npgsql lo usa por defecto para claves `int`. Sustituye al antiguo `serial` |
| Dinero | `numeric(p,s)` / `decimal` en C# | **Nunca `float`/`double`**: son binarios y no representan 0.1 exactamente; los errores se acumulan. `numeric(10,2)` = hasta 10 dígitos, 2 decimales |
| Texto con límite | `varchar(n)` | `HasMaxLength(n)`. Útil para validar y documentar |
| Texto sin límite | `text` | En PostgreSQL no es más lento que `varchar`; es lo que EF usa si no pones longitud |
| Booleano | `boolean` | `bool` en C# |
| Fecha con hora | `timestamp with time zone` (`timestamptz`) | El estándar para momentos en el tiempo |
| Solo fecha | `date` | `DateOnly` en C# |
| Hora sin fecha | `time` | `TimeOnly` |

**`timestamptz` vs `timestamp`.** A pesar del nombre, `timestamptz` **no guarda la zona horaria**: guarda un instante absoluto normalizado a UTC y, al leerlo con SQL, te lo muestra en la zona de la sesión. `timestamp` (sin zona) guarda "reloj de pared" sin saber de qué zona es. Para momentos reales (una venta ocurrió *en este instante*) usa `timestamptz`.

**La regla de Npgsql con `DateTime`.** El tipo `DateTime` de .NET tiene una propiedad `Kind` (`Utc`, `Local` o `Unspecified`). Desde Npgsql 6 la regla es estricta y sin conversiones silenciosas:

- Para escribir en `timestamp with time zone` el `DateTime` debe tener `Kind = Utc`. Uno con `Local` o `Unspecified` lanza una excepción al guardar.
- Al leer un `timestamptz`, siempre recibes `Kind = Utc`.
- `timestamp without time zone` se usa con `Unspecified` (hay que pedirlo explícitamente).

Consecuencia práctica: usa `DateTime.UtcNow` (no `DateTime.Now`), y presta atención a cómo llegan las fechas desde JSON: una cadena ISO sin `Z` ni desplazamiento se deserializa como `Unspecified`. Alternativas: `DateTimeOffset`, o `DateOnly` si en realidad solo importa el día.

**Tipos y nulos.** `DateTime?` produce una columna `NULL`able; `DateTime` produce `NOT NULL`. Con `string`, el análisis de nulabilidad (`string` vs `string?`) de C# se traduce igual: `string?` es opcional en la tabla.

> **En VentasBack:** `Producto.Precio` y `PrecioVenta` son `decimal` mapeados con `HasColumnType("numeric(10,2)")`. Las fechas (`FechaVenta`, `FechaPago`, `CreatedAt`…) son `DateTime` y por defecto Npgsql las mapea a `timestamp with time zone`. `FechaPago` es `DateTime?`: una venta sin pagar tiene `NULL` ahí. Mira el DDL de `ventas` en DataGrip y comprueba cada tipo.

### 6. Migraciones

Una **migración** es una clase C# con dos métodos, `Up()` (aplicar) y `Down()` (deshacer), que describe un cambio de esquema. EF las genera comparando tu modelo actual con el **ModelSnapshot** (`AppDbContextModelSnapshot.cs`), una foto del modelo tal como quedó en la última migración. En la base de datos, la tabla `__EFMigrationsHistory` apunta qué migraciones ya se aplicaron.

Con `dotnet-ef` como herramienta local (ya restaurada con `dotnet tool restore`), desde la raíz del repositorio:

```bash
dotnet ef migrations add NombreCambio --project VentasBack   # genera la migración
dotnet ef migrations list --project VentasBack               # lista y marca las aplicadas
dotnet ef database update --project VentasBack               # aplica las pendientes
dotnet ef database update NombreAnterior --project VentasBack # vuelve a esa migración (ejecuta Down)
dotnet ef migrations remove --project VentasBack             # borra la última (solo si NO está aplicada)
dotnet ef migrations script --idempotent --project VentasBack # genera el SQL completo
dotnet ef migrations has-pending-model-changes --project VentasBack
```

Qué hace cada una, en una frase:

- **`add`**: crea los archivos `<fecha>_<Nombre>.cs` y `.Designer.cs` y actualiza el snapshot. **No toca la base de datos.**
- **`database update`**: ejecuta las migraciones pendientes y las anota en `__EFMigrationsHistory`. Si pasas un nombre, sube o *baja* hasta esa migración.
- **`remove`**: borra la última migración y revierte el snapshot. Si ya está aplicada, antes hay que hacer `database update` a la anterior.
- **`script --idempotent`**: produce un script SQL que comprueba `__EFMigrationsHistory` y solo ejecuta lo que falta. Es la forma habitual de desplegar en producción y de **leer** qué SQL va a ejecutarse.
- **`has-pending-model-changes`**: dice si tu modelo difiere del snapshot (es decir, si falta una migración).

**Reglas de oro:**

1. **Lee siempre la migración generada antes de aplicarla.** EF infiere lo que quieres comparando modelos y puede equivocarse. Si ves una operación que no esperabas, entiéndela antes de aplicar (o corrige el modelo y regenera).
2. **Nunca edites una migración ya aplicada o compartida** (en `main`, en otra máquina, en producción). Para corregir algo, crea una migración nueva. Editar una migración antigua deja bases de datos con historiales que dicen una cosa y esquemas que son otra.
3. **Una migración por cambio lógico**, con un nombre que lo describa (`AddProductoSkuYStockMinimo`, no `Cambios2`).
4. **Rename vs drop+create.** Si renombras una propiedad (`Nombre` → `NombreCompleto`), EF puede generar `DropColumn` + `AddColumn`: **pierdes los datos de esa columna**. Cámbialo a mano por `migrationBuilder.RenameColumn(...)`. Es el fallo clásico y por eso se lee antes de aplicar.
5. **Migraciones con datos.** Añadir una columna `NOT NULL` a una tabla con filas falla si no hay valor por defecto. El patrón seguro es en pasos: añadir la columna como anulable → rellenar con SQL → hacerla `NOT NULL` → crear el índice único. El relleno se escribe con `migrationBuilder.Sql("UPDATE ...")` dentro de `Up()`.

```csharp
migrationBuilder.AddColumn<string>(name: "Algo", table: "productos", maxLength: 30, nullable: true);
migrationBuilder.Sql("UPDATE productos SET \"Algo\" = ... ;");   // aquí rellenas
migrationBuilder.AlterColumn<string>(name: "Algo", table: "productos", maxLength: 30, nullable: false, ...);
```

**Modelo con cambios pendientes.** Desde EF Core 9, si el modelo tiene cambios sin migración, `dotnet ef database update` y `Migrate()` / `MigrateAsync()` **lanzan una excepción** ("The model for context ... has pending changes. Add a new migration before updating the database"). Es el evento `RelationalEventId.PendingModelChangesWarning`, que EF eleva a error por defecto. Es una red de seguridad: se acabó olvidar el `migrations add`. Si lo ves, la solución no es silenciarlo, es crear la migración que falta (y revisarla). `has-pending-model-changes` te permite comprobarlo antes, y es útil en CI.

Otra red de seguridad: tras `migrations add`, ejecuta de nuevo `has-pending-model-changes`; debe decir que no hay cambios pendientes.

> **En VentasBack:** mira `VentasBack/Migrations/`: cada fichero `<fecha>_<Nombre>.cs` es un cambio de esquema (`InitialCreate`, `AddEstadoVentas`, `AddUsuariosWithFiles`) y `AppDbContextModelSnapshot.cs` es la foto del modelo. Abre `20260413225921_AddEstadoVentas.cs`, lee `Up()` y `Down()` y relaciona cada operación (`CreateTable`, `AddColumn`, `AddForeignKey`, `CreateIndex`) con el cambio en el modelo. En DataGrip, mira el contenido de `__EFMigrationsHistory`.

### 7. LINQ: consultas que EF traduce a SQL

**`IQueryable` vs `IEnumerable`** es la distinción más importante. Una consulta sobre un `DbSet` es un `IQueryable<T>`: un árbol de expresiones que EF traduce a SQL **cuando la materializas** (`ToListAsync`, `FirstOrDefaultAsync`, `CountAsync`, `AnyAsync`…). Todo lo que añadas antes (`Where`, `OrderBy`, `Select`, `Skip`, `Take`) se ejecuta en PostgreSQL. Si conviertes a `IEnumerable`/`List` demasiado pronto, lo que venga después se ejecuta en memoria de tu aplicación, tras traer **todas las filas**.

```csharp
// Mal: trae 20.000 ventas a memoria y filtra después
var mal = (await _context.Ventas.ToListAsync()).Where(v => v.CantidadVenta > 5);

// Bien: el filtro viaja como WHERE
var bien = await _context.Ventas.Where(v => v.CantidadVenta > 5).ToListAsync();
```

Operaciones habituales:

```csharp
var pagina = await _context.Ventas
    .Where(v => v.FechaPago == null)            // WHERE "fechaPago" IS NULL
    .OrderByDescending(v => v.FechaVenta)       // ORDER BY ... DESC
    .Skip(40).Take(20)                          // OFFSET 40 LIMIT 20
    .ToListAsync();
```

- **`Find` / `FindAsync(id)`**: busca por clave primaria y **primero mira el change tracker** (si la entidad ya está cargada, no va a la base de datos). Solo sirve para claves.
- **`FirstOrDefaultAsync(predicado)`**: siempre genera consulta SQL (`LIMIT 1`); sirve para cualquier condición. Devuelve `null` si no hay coincidencia.
- **`AnyAsync(predicado)`**: `SELECT EXISTS(...)`. Es la forma barata de preguntar "¿existe?"; no uses `CountAsync() > 0` para eso.

**Proyecciones con `Select`.** Pide solo las columnas que necesitas y mapea directamente a un DTO: SQL más ligero y sin tracking.

**`Include` vs `Select`.** `Include` carga entidades relacionadas completas (hace `JOIN` y trae todas sus columnas). Con `Select` a un DTO, EF genera solo los joins y columnas que referencias y **ignora los `Include`**: no hace falta combinarlos. Usa `Include` cuando necesitas la entidad completa para modificarla; usa `Select` para lecturas (casi siempre en una API).

**`AsNoTracking()`**: en consultas de solo lectura evita crear el rastreo de cambios; es más rápido y consume menos memoria. Las proyecciones a DTOs (tipos que no son entidades) no se rastrean de todos modos.

> **En VentasBack:** `BuildVentaQuery()` en `VentasBack/Controllers/VentasController.cs` es una proyección: devuelve un `IQueryable<VentaResponseDto>` sin ejecutar nada. Quien lo llama añade `.OrderBy(...)` o `.FirstOrDefaultAsync(...)` y solo entonces se lanza **una** consulta SQL con los `JOIN` necesarios. Fíjate en que el método no es `async` ni devuelve una lista: devolver `IQueryable` permite componer filtros encima. Observa también el `Include` dentro de esa consulta y piensa si aporta algo cuando después hay un `Select`; comprueba tu respuesta mirando el SQL generado.

**Ver el SQL que genera EF.** Nunca des por buena una consulta sin mirarla:

```csharp
var consulta = _context.Ventas.Where(v => v.ConDomicilio);
Console.WriteLine(consulta.ToQueryString());   // el SQL, sin ejecutarla
```

También puedes ver todos los comandos que EF ejecuta, con sus parámetros y duración:

- En desarrollo, activa el log de la categoría `Microsoft.EntityFrameworkCore.Database.Command` en `appsettings.Development.json`:

```json
{
  "Logging": {
    "LogLevel": {
      "Microsoft.EntityFrameworkCore.Database.Command": "Information"
    }
  }
}
```

- O, en el registro del contexto, `options.LogTo(Console.WriteLine, LogLevel.Information)`. Con `EnableSensitiveDataLogging()` verás los valores de los parámetros (solo en desarrollo: son datos reales).

Qué buscar en el SQL: ¿hay un `WHERE`, o trae todo? ¿Cuántos `JOIN`? ¿Cuántas consultas se lanzan por petición? Si ves el mismo `SELECT` repetido decenas de veces, tienes el problema "N+1".

### 8. SQL esencial en PostgreSQL con DataGrip

Esta es la parte que más rendimiento da. Todos los ejemplos son sobre el esquema real de `ventasdb`.

#### Comillas y nombres

PostgreSQL pasa a minúsculas todo identificador **sin comillas**. Las columnas camelCase se crearon con mayúsculas, así que **necesitan comillas dobles**; las snake_case y las que ya son minúsculas, no:

```sql
SELECT "Id", "beneficiarioNombre", "cantidadVenta", "fechaVenta", producto_id
FROM ventas;                        -- ventas, producto_id: sin comillas; el resto, con comillas
```

Las cadenas de texto van con **comillas simples** (`'Pendiente'`). Doble = identificador, simple = valor.

#### SELECT, WHERE, ORDER BY, LIMIT/OFFSET

```sql
SELECT "Id", "beneficiarioNombre", "cantidadVenta", "fechaVenta"
FROM ventas
WHERE "conDomicilio" = true
  AND "fechaVenta" >= now() - interval '30 days'
ORDER BY "fechaVenta" DESC
LIMIT 20 OFFSET 40;                  -- página 3 de tamaño 20
```

Con `LIMIT/OFFSET` pon siempre un `ORDER BY` determinista; sin él, el orden no está garantizado. Para `NULL` se usa `IS NULL` / `IS NOT NULL`, nunca `= NULL`.

#### JOIN: INNER y LEFT

`INNER JOIN` devuelve solo filas con pareja en ambas tablas. `LEFT JOIN` conserva todas las de la izquierda y rellena con `NULL` si no hay pareja.

```sql
-- Ventas con nombre del producto y estado (INNER: solo ventas que tienen ambos)
SELECT v."Id", p.producto, e.nombre AS estado
FROM ventas v
INNER JOIN productos p ON p."Id" = v.producto_id
INNER JOIN estado_ventas e ON e."Id" = v.estado_venta_id;

-- Proveedores SIN productos: LEFT JOIN + IS NULL
SELECT pr."nombreApellidos"
FROM proveedors pr
LEFT JOIN productos p ON p.proveedor_id = pr."Id"
WHERE p."Id" IS NULL;
```

Alternativa equivalente y a menudo más clara: `WHERE NOT EXISTS (SELECT 1 FROM productos p WHERE p.proveedor_id = pr."Id")`.

Cuidado: si pones en el `WHERE` una condición sobre la tabla de la derecha de un `LEFT JOIN` (por ejemplo `p.precio > 10`), eliminas las filas con `NULL` y el `LEFT JOIN` se comporta como `INNER`. Esa condición va en el `ON`.

#### GROUP BY, HAVING y agregados

`GROUP BY` colapsa filas en grupos y los agregados (`COUNT`, `SUM`, `AVG`, `MIN`, `MAX`) se calculan por grupo. `WHERE` filtra filas **antes** de agrupar; `HAVING` filtra grupos **después**.

```sql
SELECT p.producto,
       SUM(v."cantidadVenta")                    AS unidades,
       SUM(v."cantidadVenta" * p."precioVenta")  AS ingresos
FROM ventas v
JOIN productos p ON p."Id" = v.producto_id
GROUP BY p."Id", p.producto
HAVING SUM(v."cantidadVenta") > 100
ORDER BY ingresos DESC;
```

`COUNT(*)` cuenta filas; `COUNT(col)` cuenta las que no son `NULL`; `COUNT(DISTINCT col)` cuenta valores distintos. Toda columna del `SELECT` que no sea un agregado debe estar en el `GROUP BY`.

#### CASE y COALESCE

```sql
SELECT COUNT(*) AS total,
       COUNT(*) FILTER (WHERE "conDomicilio") AS con_domicilio,
       SUM(CASE WHEN "fechaPago" IS NULL THEN 1 ELSE 0 END) AS sin_pagar,
       COALESCE(MAX("fechaPago")::text, 'nunca') AS ultimo_pago
FROM ventas;
```

`CASE WHEN ... THEN ... ELSE ... END` es el `if` de SQL. `COALESCE(a, b, ...)` devuelve el primer valor no nulo. `FILTER (WHERE ...)` es una forma cómoda de PostgreSQL para agregados condicionales. Cuidado con la división de enteros: `1/2` es `0`; usa `1.0 * a / b` o `a::numeric / b`.

#### Subconsultas y CTE (WITH)

Una **CTE** (`WITH nombre AS (...)`) da nombre a una consulta intermedia y hace legibles las consultas largas.

```sql
WITH ventas_por_producto AS (
    SELECT producto_id, SUM("cantidadVenta") AS unidades
    FROM ventas
    GROUP BY producto_id
)
SELECT p.producto, vpp.unidades
FROM ventas_por_producto vpp
JOIN productos p ON p."Id" = vpp.producto_id
WHERE vpp.unidades > (SELECT AVG(unidades) FROM ventas_por_producto)   -- subconsulta escalar
ORDER BY vpp.unidades DESC;
```

#### Funciones de ventana y DISTINCT ON

Una **función de ventana** calcula sobre un conjunto de filas relacionadas **sin colapsarlas**. `ROW_NUMBER() OVER (PARTITION BY x ORDER BY y DESC)` numera dentro de cada grupo; filtrando `= 1` obtienes "el mejor de cada grupo". PostgreSQL también ofrece `DISTINCT ON (x)` como atajo (con su `ORDER BY` empezando por `x`). Ambas técnicas resuelven el patrón "top N por grupo" de E2.1.

#### Fechas y zonas horarias

```sql
SELECT now();                                              -- instante actual (timestamptz)
SELECT date_trunc('month', now());                         -- primer instante del mes (en la zona de la sesión)
SELECT now() - interval '30 days';
SELECT "fechaVenta" AT TIME ZONE 'Europe/Madrid' FROM ventas LIMIT 1;  -- timestamptz -> hora local (timestamp sin zona)
SELECT date_trunc('month', "fechaVenta" AT TIME ZONE 'Europe/Madrid') AS mes, COUNT(*) FROM ventas GROUP BY 1 ORDER BY 1;
```

`AT TIME ZONE` sobre un `timestamptz` lo convierte a la hora de pared de esa zona (resultado `timestamp` sin zona). Si agrupas "por mes" sin fijar zona, `date_trunc` usa la zona de la sesión de DataGrip, que puede no ser la que esperas: **fija la zona explícitamente** para que tus informes sean reproducibles. `GROUP BY 1` agrupa por la primera columna del `SELECT`.

> **En VentasBack:** los ejercicios de la sección Ejercicios (E2.1) se resuelven con exactamente estas piezas. Antes de empezar, abre `ventas`, `productos` y `proveedors` en DataGrip y apunta las columnas con comillas necesarias: un `"beneficiarioNombre"` sin comillas dará `column ... does not exist`.

#### Tips de DataGrip

- **Consola de consultas** (`Ctrl+Shift+F10` abre una consola para la fuente de datos): ejecuta la sentencia bajo el cursor con `Ctrl+Enter`.
- **Diagrama:** clic derecho sobre una tabla → *Diagrams* → *Show Visualization*. Te dibuja las FK; compáralo con las relaciones del `AppDbContext`.
- **Ver el DDL:** clic derecho → *SQL Scripts* → *SQL Generator*, o `Ctrl+B`/F4 sobre una tabla. Verás tipos, `NOT NULL`, `DEFAULT`, índices y `ON DELETE`.
- **`EXPLAIN`:** antepón `EXPLAIN` (plan estimado) o `EXPLAIN ANALYZE` (ejecuta de verdad y mide) a una consulta. Busca `Seq Scan` (lee toda la tabla) frente a `Index Scan`, y compara el coste y las filas estimadas con las reales. Con 20.000 ventas casi todo es rápido; el valor aquí es aprender a leerlo. Cuidado: `EXPLAIN ANALYZE` de un `UPDATE`/`DELETE` lo **ejecuta**.
- **Transacciones manuales:** pon el modo de transacción en *Manual* (barra superior; por defecto es *Auto*). Así nada se confirma hasta pulsar *Commit*. Es tu red de seguridad para sentencias de modificación:

```sql
BEGIN;                       -- o simplemente trabaja con transacción manual
UPDATE productos SET cantidad = 0;     -- ¡ups, sin WHERE!
SELECT COUNT(*) FROM productos WHERE cantidad = 0;   -- compruebas el estropicio
ROLLBACK;                    -- lo deshaces todo
```

Costumbre sana: antes de un `UPDATE`/`DELETE`, escribe primero el `SELECT` con el mismo `WHERE` y mira cuántas filas toca.

### 9. Un aviso sobre el diseño del esquema

Una decisión de modelado que merece discusión (no la arregles en este módulo): `precioVenta` vive en `productos`, y `ventas` **no guarda el precio unitario**. Es decir, el importe de una venta se calcula como `cantidadVenta × precioVenta` con el precio **actual** del producto. Si mañana cambia el precio, todas las ventas históricas cambian de importe. En un sistema real se guarda el precio en la línea de venta en el momento de vender (un "snapshot"). Tenlo en mente al hacer E2.1: tus cifras de ingresos históricos dependen de esa decisión, y debes mencionarlo como limitación en tus conclusiones.

El otro "olor" del esquema es el mix de camelCase y snake_case y la clave `"Id"`: obliga a escribir comillas por todas partes. Se unificará en un módulo posterior.

## Errores típicos

- **Escribir `beneficiarioNombre` sin comillas dobles** en SQL: PostgreSQL lo convierte a `beneficiarionombre` y falla con `column does not exist`. Las columnas camelCase y `"Id"` siempre van con comillas.
- **Confundir comillas simples y dobles:** `"Pendiente"` se interpreta como una columna, `'Pendiente'` como un texto.
- **`= NULL` en vez de `IS NULL`:** `x = NULL` nunca es verdadero. Usa `IS NULL` / `IS NOT NULL`.
- **Filtrar en el `WHERE` una tabla de un `LEFT JOIN`:** convierte el `LEFT` en `INNER`. La condición va en el `ON`.
- **Poner un agregado en `WHERE`:** `WHERE SUM(x) > 5` es inválido; los filtros sobre agregados van en `HAVING`.
- **Olvidar el `ORDER BY` con `LIMIT/OFFSET`:** las páginas pueden repetir o saltarse filas.
- **División de enteros:** `a / b` con dos enteros descarta los decimales. Fuerza a `numeric`.
- **Usar `float`/`double` para dinero:** acumula errores de redondeo. `decimal` en C#, `numeric` en PostgreSQL.
- **Traer todo con `ToListAsync()` y filtrar después en C#:** convierte el `IQueryable` en memoria demasiado pronto. Filtra, ordena y pagina antes de materializar.
- **Usar `CountAsync() > 0` para saber si algo existe:** usa `AnyAsync`.
- **`DateTime.Now` o fechas con `Kind` `Unspecified`/`Local` hacia `timestamptz`:** Npgsql lanza una excepción. Usa UTC.
- **Aplicar una migración sin leerla:** el caso clásico es un renombrado que EF convierte en `DropColumn` + `AddColumn` y destruye datos.
- **Editar una migración ya aplicada o compartida:** crea una nueva en su lugar.
- **Añadir una columna `NOT NULL` sin valor por defecto a una tabla con datos:** la migración falla. Hazlo en pasos (anulable → rellenar → `NOT NULL`).
- **Borrar a mano una migración del disco:** deja el snapshot y `__EFMigrationsHistory` desincronizados. Usa `dotnet ef migrations remove`.
- **Olvidar `migrations add` tras cambiar el modelo:** desde EF Core 9, `database update` lo detecta y falla con el aviso de cambios pendientes. Crea la migración, no silencies el aviso.
- **Ejecutar `UPDATE`/`DELETE` en DataGrip en modo *Auto-commit* sin `WHERE`:** se confirma al instante. Usa transacción manual.
- **Pasar por alto el SQL que genera EF:** una consulta que "funciona" puede estar trayendo toda la tabla.

## Autoevaluación

**1. ¿Qué diferencia hay entre `Find` y `FirstOrDefaultAsync(x => x.Id == id)`?**

<details><summary>Respuesta</summary>

`Find`/`FindAsync` busca por clave primaria y consulta primero el change tracker: si la entidad ya está cargada en ese `DbContext`, la devuelve sin ir a la base de datos. `FirstOrDefaultAsync` siempre lanza una consulta SQL (con `LIMIT 1`) y sirve para cualquier condición, no solo la clave.

</details>

**2. ¿Cuándo se ejecuta realmente el SQL de una consulta LINQ sobre un `DbSet`? ¿Qué pasa si conviertes a `List` antes de un `Where`?**

<details><summary>Respuesta</summary>

Se ejecuta al materializar el resultado (`ToListAsync`, `FirstOrDefaultAsync`, `CountAsync`, `AnyAsync`, un `foreach`…). Hasta entonces es un `IQueryable`: un árbol de expresiones. Si conviertes a `List` antes del `Where`, EF trae todas las filas y el filtro se aplica en memoria de la aplicación, con el coste en red y memoria que eso supone.

</details>

**3. ¿Por qué no se usa `double` para guardar precios? ¿Qué tipo se usa en C# y en PostgreSQL?**

<details><summary>Respuesta</summary>

`double`/`float` son coma flotante binaria y no representan exactamente muchos decimales (como 0.1), de modo que los errores de redondeo se acumulan en sumas y multiplicaciones. Se usa `decimal` en C# y `numeric(p,s)` en PostgreSQL (aquí `numeric(10,2)`).

</details>

**4. Una propiedad `DateTime` con `Kind = Unspecified` se intenta guardar en una columna `timestamp with time zone`. ¿Qué ocurre con Npgsql 6 o superior y por qué?**

<details><summary>Respuesta</summary>

Lanza una excepción. Npgsql exige `Kind = Utc` para escribir en `timestamptz` y ya no convierte en silencio las fechas `Local` o `Unspecified`, porque esa conversión implícita escondía errores de zona horaria. Hay que crear la fecha en UTC (`DateTime.UtcNow`, `DateTime.SpecifyKind`, `ToUniversalTime()`), o usar `DateTimeOffset`.

</details>

**5. ¿Qué hace `dotnet ef migrations add` y qué NO hace? ¿Qué pasa si después de cambiar el modelo ejecutas `database update` sin haber creado la migración (EF Core 9+)?**

<details><summary>Respuesta</summary>

`add` compara el modelo con el `ModelSnapshot` y genera los archivos de migración (y actualiza el snapshot); **no toca la base de datos**. Si tras cambiar el modelo ejecutas `database update` sin migración, EF Core 9+ lanza una excepción por cambios de modelo pendientes (`RelationalEventId.PendingModelChangesWarning`, tratado como error por defecto). Hay que crear la migración que falta.

</details>

**6. Renombras una propiedad en una entidad y generas la migración. Ves `DropColumn` seguido de `AddColumn`. ¿Qué haces y por qué?**

<details><summary>Respuesta</summary>

No la aplicas tal cual: eso borraría los datos de la columna. Editas la migración **todavía no aplicada** y sustituyes ambas operaciones por `migrationBuilder.RenameColumn(...)`. Por eso hay que leer siempre las migraciones generadas.

</details>

**7. Quieres añadir una columna obligatoria y única a una tabla que ya tiene filas. ¿En qué orden se hace en la migración?**

<details><summary>Respuesta</summary>

1) Añadir la columna como anulable. 2) Rellenar los valores de las filas existentes con `migrationBuilder.Sql(...)`. 3) Cambiarla a `NOT NULL`. 4) Crear el índice único. Si se invierte el orden, el `NOT NULL` o el índice único fallan por los valores vacíos o duplicados.

</details>

**8. ¿Qué diferencia hay entre `WHERE` y `HAVING`? ¿Y entre `INNER JOIN` y `LEFT JOIN`?**

<details><summary>Respuesta</summary>

`WHERE` filtra filas antes de agrupar; `HAVING` filtra grupos después de calcular los agregados. `INNER JOIN` devuelve solo filas con coincidencia en ambas tablas; `LEFT JOIN` conserva todas las filas de la izquierda y pone `NULL` en las columnas de la derecha cuando no hay coincidencia (de ahí el patrón `LEFT JOIN ... WHERE derecha.id IS NULL` para "los que no tienen").

</details>

## Ejercicios

Al empezar el módulo crea en GitHub un issue por ejercicio (el ticket de abajo es el cuerpo). Trabaja cada uno en su rama y entrégalo como un PR a `main`.

### E2.1 · Consultas SQL de negocio (DataGrip)
**Tipo:** SQL · **Rama:** `ej/E2.1-consultas-sql` · **Issue:** se crea en GitHub al empezar el módulo

**Ticket** (de Dirección): "Mañana tenemos reunión de resultados y necesitamos números fiables: qué se vende más, cómo evolucionan las ventas, qué stock está parado y qué clientes repiten. Entrega las consultas en un archivo SQL que podamos reejecutar, cada una con la pregunta y un resumen de lo que devuelve."

Entregable: `sql/E2.1-consultas.sql`. Cada consulta va precedida de un comentario con **la pregunta** y **una línea resumen del resultado** (ej. `-- Resultado: el producto X lidera con N unidades`).

**Criterios de aceptación**
- [ ] 1. Top 10 de productos por **unidades** vendidas y top 10 por **ingresos** (`cantidadVenta × precioVenta`).
- [ ] 2. Número de ventas e ingresos **por mes** de los últimos 12 meses.
- [ ] 3. Proveedores **sin productos** y productos **nunca vendidos** (`LEFT JOIN … IS NULL` o `NOT EXISTS`).
- [ ] 4. **Ticket medio** por tipo de pago.
- [ ] 5. **Margen bruto** por categoría: `(precioVenta − precio) × cantidadVenta`.
- [ ] 6. Clientes (`beneficiarioNombre`) con **más de 5 compras** (`HAVING`).
- [ ] 7. Ventas **sin pagar con más de 30 días**, mostrando su estado.
- [ ] 8. **Porcentaje de ventas con domicilio** por mes.
- [ ] 9. ⭐ Para cada categoría, su **producto más vendido** (`ROW_NUMBER` o `DISTINCT ON`).
- [ ] 10. ⭐ Productos cuyo **stock actual es menor** que las unidades vendidas en los últimos 30 días.
- [ ] Decides y **justificas por escrito** (comentario al inicio del archivo) si las ventas canceladas cuentan o no en las cifras de ingresos, y aplicas el criterio de forma coherente en todas las consultas que lo requieran.
- [ ] El archivo se ejecuta entero, de arriba abajo, sin errores sobre `ventasdb`.
- [ ] Al final del archivo, un comentario sobre la limitación del precio: `precioVenta` está en `productos` y `ventas` no guarda precio unitario. Explica con tus palabras qué consecuencias tiene para las cifras históricas y cómo lo modelarías (sin implementarlo).

<details><summary>Pistas</summary>

- Escribe cada consulta en pasos: primero el `SELECT` crudo con los joins, mira unas filas, y solo después agrupa.
- Recuerda las comillas dobles en las columnas camelCase y en `"Id"`.
- Para "últimos 12 meses por mes" necesitas `date_trunc`, un filtro de fecha y decidir qué pasa con los meses sin ventas (¿aparecen o no?). Fija la zona horaria con `AT TIME ZONE`.
- Un porcentaje con enteros te dará 0: fuerza a `numeric`. `COUNT(*) FILTER (WHERE …)` o `AVG(CASE …)` ayudan.
- En la 3, una de las dos formas (`LEFT JOIN … IS NULL` frente a `NOT EXISTS`) te parecerá más legible; elige y, si quieres, compáralas con `EXPLAIN`.
- Las ventas sin pagar tienen `fechaPago` a `NULL`; ¿"sin pagar" depende solo de eso o también del estado? Decide y documenta.
- Para 9: calcula primero las unidades por producto en una CTE; luego numera con `ROW_NUMBER() OVER (PARTITION BY categoría ORDER BY unidades DESC)` y quédate con el 1. Piensa qué haces en caso de empate.
- Para 10: dos agregados distintos (stock actual y ventas de 30 días) que debes combinar sin duplicar filas; una CTE por cada uno suele ser lo más claro.
- Comprueba cada resultado con un caso a mano (un producto concreto, un mes concreto).

</details>

**Qué revisaré:** que las consultas devuelvan lo que la pregunta pide (no solo que ejecuten), uso correcto de `JOIN`/`HAVING`/CTE, manejo de `NULL` y de ceros, coherencia del criterio sobre ventas canceladas, claridad de los comentarios y la reflexión sobre el precio histórico.

### E2.2 · Nueva columna con datos existentes: SKU y stock mínimo
**Tipo:** migración con datos · **Rama:** `ej/E2.2-sku-stock-minimo` · **Issue:** se crea en GitHub al empezar el módulo

**Ticket** (de Almacén): "Necesitamos identificar los productos con un código SKU único y obligatorio, y saber cuándo el stock cae por debajo de un mínimo para reponer. Los productos que ya existen tienen que conservar sus datos y recibir un SKU automáticamente. El front actual no envía el SKU y no puede dejar de funcionar."

**Criterios de aceptación**
- [ ] `Producto` tiene `Sku` (`varchar(30)`, **único**, **obligatorio**) y `StockMinimo` (`int`, valor por defecto 0, nunca negativo).
- [ ] Una **única migración** con nombre descriptivo. Rellena el SKU de las filas existentes (formato tipo `PRD-000123`) **antes** de hacer la columna `NOT NULL` y de crear el índice único, mediante `migrationBuilder.Sql`.
- [ ] La migración se aplica sobre una base de datos **con los ~300 productos ya cargados** sin errores, y ninguno queda con SKU nulo ni repetido (compruébalo con SQL en DataGrip).
- [ ] La API devuelve `sku` y `stockMinimo` en las respuestas de productos.
- [ ] `POST` y `PUT` aceptan un `sku` **opcional**: si no llega, se genera uno; el front Angular actual sigue funcionando sin cambios.
- [ ] Un SKU duplicado devuelve **409 Conflict** con un mensaje claro. Compruebas la duplicidad **antes** de guardar, y dejas anotado (comentario o descripción del PR) que esa comprobación tiene una condición de carrera que habrá que revisar más adelante.
- [ ] `StockMinimo` negativo se rechaza con una respuesta de error clara.
- [ ] `Down()` funciona: vuelves a la migración anterior con `dotnet ef database update <anterior>` y avanzas de nuevo, sin errores.
- [ ] Generas y **lees** `dotnet ef migrations script --idempotent` y entiendes qué SQL se ejecutaría.
- [ ] `dotnet ef migrations has-pending-model-changes` indica que no quedan cambios pendientes.
- [ ] **En la descripción del PR explicas CADA operación que contiene la migración generada y por qué está ahí.** Si hay alguna operación que no esperabas (algo que no tiene que ver con SKU o stock mínimo), debes averiguar a qué se debe **antes de aplicar la migración** y decir qué decidiste hacer.

<details><summary>Pistas</summary>

- Empieza por el modelo y el `OnModelCreating` (longitud, índice único con `HasIndex(...).IsUnique()`, valor por defecto de `StockMinimo`) y genera la migración. **Léela antes de tocar nada más.**
- EF generará la columna `Sku` como `NOT NULL` sin valor por defecto. Aplicada tal cual sobre filas existentes, ¿qué ocurriría? Piensa en el orden en que tendrían que ocurrir las operaciones y cómo reordenar o descomponer `Up()`.
- Para generar el SKU en SQL, mira funciones de texto de PostgreSQL como `lpad` y el operador de concatenación `||`, y convierte el `"Id"` a texto.
- Una restricción de "no negativo" puede ir como `CHECK` en la base de datos (`HasCheckConstraint`) y/o validarse en el controlador; razona qué ofrece cada una.
- Para generar un SKU cuando no llega, necesitas el `Id` o algo único: piensa qué pasa antes del primer `SaveChanges` (aún no hay `Id`). Puedes generarlo con otra estrategia o en dos pasos; elige una y justifícala.
- Para comprobar duplicados usa `AnyAsync`. En `PUT` excluye el propio producto de la comprobación.
- Prueba el `Down()` en una copia o con los datos ya cargados: ¿qué pasa con el SKU al revertir? Está bien que se pierda, pero debes saberlo.
- Si en el SQL del script ves cambios que no corresponden a lo que modelaste, no los ignores: investiga qué diferencia hay entre el modelo y la base de datos y consulta antes de continuar.
- Deja anotadas en el PR las consultas de comprobación que usaste en DataGrip.

</details>

**Qué revisaré:** orden correcto de operaciones en `Up()`, que no se pierdan datos, que `Down()` funcione de verdad, el 409 y los límites de `StockMinimo`, que el front siga funcionando, y sobre todo la explicación operación por operación de la migración (si hay algo en ella que no sabes explicar, lo preguntaré).

---

**Cómo entregar cada ejercicio:** abre un PR a `main` desde su rama con una descripción que incluya **qué** has hecho, **cómo probarlo** (comandos, consultas, peticiones de ejemplo) y las **decisiones** que tomaste (y por qué). Después pídeme: "revisa E2.1" o "revisa E2.2".

## Para profundizar

- [Entity Framework Core (visión general)](https://learn.microsoft.com/ef/core/)
- [Migraciones en EF Core](https://learn.microsoft.com/ef/core/managing-schemas/migrations/)
- [Aplicar migraciones (incluye scripts idempotentes)](https://learn.microsoft.com/ef/core/managing-schemas/migrations/applying)
- [Cambios importantes en EF Core 9 (modelo con cambios pendientes)](https://learn.microsoft.com/ef/core/what-is-new/ef-core-9.0/breaking-changes)
- [Notas de Npgsql 6.0 (regla de `DateTime` y `timestamptz`)](https://www.npgsql.org/efcore/release-notes/6.0.html)
- [Npgsql: proveedor de EF Core para PostgreSQL](https://www.npgsql.org/efcore/)
- [Documentación de PostgreSQL 16](https://www.postgresql.org/docs/16/index.html)
