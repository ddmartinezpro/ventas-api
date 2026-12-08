# Curso práctico de backend con .NET y PostgreSQL

Curso hecho sobre este mismo proyecto: la API de **Ventas** que usa la demo del portfolio. Cada módulo tiene un **resumen** (la teoría, siempre aplicada a este código) y unos **ejercicios** escritos como tickets de un trabajo real. Tú los haces, Claude los revisa y la nota y los comentarios quedan aquí.

El objetivo es empezar desde cero, consolidar lo básico y llegar a lo que se pide en un puesto de backend: APIs y CRUDs bien hechos, consultas y JOINs eficientes, archivos, seguridad, pruebas, despliegue y, sobre todo, **resolver problemas después del desarrollo**: depurar, diagnosticar lentitud, arreglar datos y restaurar backups.

- **Repo:** https://github.com/ddmartinezpro/ventas-api
- **Cómo arrancar el proyecto:** [Módulo 0 · Puesta a punto](00-puesta-a-punto.md)
- **Stack:** .NET 10 (LTS) · ASP.NET Core (controladores) · EF Core 10 · PostgreSQL 16 · Rider · DataGrip

---

## Cómo trabajamos

1. **Lee el resumen** del módulo y responde la autoevaluación (las respuestas están plegadas).
2. Al empezar un módulo, Claude crea en GitHub **un issue por ejercicio**.
3. Para cada ejercicio crea una **rama** desde `main`: `ej/E1.1-slug`. Haz commits pequeños con mensajes claros.
4. Abre un **PR a `main`** (la plantilla te pide qué has hecho, cómo probarlo y qué decisiones tomaste).
5. Pide a Claude **"revisa E1.1"**. La revisión queda en `docs/curso/revisiones/E1.1.md` con nota, cambios obligatorios y sugerencias.
6. Corrige lo obligatorio (si hace falta, segunda revisión) y **haz tú el merge**. El ejercicio se marca en [Progreso](#progreso).

**Reglas del juego**

- Escribe el código de los ejercicios **sin autocompletado de IA** (Copilot, asistente de Rider…). Documentación, buscadores y Stack Overflow sí.
- Si te atascas, pide **una pista**: Claude te da pistas graduales, no la solución.
- **CRUDs repetidos:** cuando un ejercicio es el "modelo" de un tipo de CRUD (por ejemplo E3.1 con TipoPagos), Claude replica el patrón en el resto en un PR aparte. Revisarlo tú también es práctica: en un trabajo real lees más código del que escribes.
- **No rompas el front:** la demo del portfolio consume esta API. Cualquier cambio de contrato (rutas, campos, códigos de estado) tiene que ser compatible o acordado.

## Rúbrica de revisión

Cada criterio se marca ✅ bien · ⚠️ mejorable · ❌ falta, y el ejercicio recibe una nota de 0 a 10.

| Criterio | Qué miro |
|---|---|
| **Funciona** | Cumple los criterios de aceptación, incluidos los casos de error. |
| **Diseño y claridad** | Responsabilidades bien repartidas, nombres, duplicación, la solución más simple que funciona. |
| **Datos y rendimiento** | Consultas correctas y eficientes, índices, transacciones, sin N+1. |
| **Seguridad** | Validación de entrada, secretos, datos expuestos, autorización. |
| **Errores y contrato** | Códigos HTTP y mensajes correctos, compatibilidad con el front. |
| **Pruebas** | Cómo lo has probado: `.http` y, desde el Módulo 8, tests automáticos. |
| **Git y PR** | Commits, descripción del PR, alcance (solo lo que pide el ticket). |

**Nota:** 8 o más, listo para merge · de 6 a 7,9, merge después de los cambios obligatorios · menos de 6, rehacer partes.

---

## Plan

Los resúmenes del nivel básico ya están escritos. Los de los niveles avanzado y experto se escriben **al llegar a cada módulo**, para adaptarlos a cómo haya quedado el código y a lo que haya costado más en las revisiones. La lista de ejercicios puede ajustarse por la misma razón.

### Nivel 0 · Puesta a punto (hecho por Claude)

[Módulo 0](00-puesta-a-punto.md): repo y `.gitignore`, contraseña fuera del código (user-secrets), migración de .NET 8 a .NET 10, OpenAPI con Scalar en lugar de Swashbuckle, `dotnet-ef` como herramienta local, limpieza de la plantilla, peticiones `.http` reales y **datos de prueba realistas** con Bogus (unas 20.000 ventas).

### Nivel básico

| Módulo | Contenido | Ejercicios |
|---|---|---|
| [1 · Fundamentos de una Web API](01-fundamentos-web-api.md) | HTTP y REST, pipeline de middleware, routing y model binding, inyección de dependencias y ciclos de vida, configuración y entornos, patrón Options, async y CancellationToken, logging | **E1.1** Diagnóstico: endpoint de información y middleware de tiempos · **E1.2** Investigación: ciclos de vida de DI · **E1.3** CORS configurable por entorno |
| [2 · EF Core y PostgreSQL](02-ef-core-postgresql.md) | DbContext y change tracker, Fluent API, relaciones, tipos de PostgreSQL, migraciones (también con datos), LINQ y el SQL que genera, SQL esencial en DataGrip | **E2.1** Consultas SQL de negocio (JOINs, GROUP BY, ventanas) · **E2.2** Nueva columna con datos existentes: SKU y stock mínimo |
| [3 · CRUD profesional](03-crud-profesional.md) | DTOs y mapeo, validación con FluentValidation, ProblemDetails y manejo global de errores, códigos de estado, contrato con el front, documentación OpenAPI | **E3.1** Catálogo modelo: TipoPagos · **E3.2** Manejo global de errores · *Réplica de Claude: EstadoVentas, CategoriaProductos y Proveedores* |

### Nivel avanzado

| Módulo | Contenido | Ejercicios |
|---|---|---|
| 4 · Consultas y rendimiento | Filtros, búsqueda, orden y paginación; proyecciones, N+1, `AsNoTracking`, índices (incluidos trigram para búsquedas de texto), `EXPLAIN ANALYZE` | **E4.1** Listado de ventas con filtros, orden y paginación sin romper el front · **E4.2** Informes: ventas mensuales, top productos y margen por categoría, con índices medidos antes y después · *Réplica: filtros de Productos* |
| 5 · Lógica de negocio y transacciones | Capa de servicios, transacciones, concurrencia (UPDATE atómico, bloqueos, concurrencia optimista con `xmin`), idempotencia | **E5.1** Ventas que mueven el stock (crear, editar, cancelar y borrar) · **E5.2** Dos ventas a la vez de la última unidad |
| 6 · Archivos | Subida segura (tamaño, firma real del archivo), descarga, almacenamiento abstraído (disco → nube), importación y exportación masiva | **E6.1** Revisión de código del controlador de Usuarios · **E6.2** Imagen de producto · **E6.3** Importar productos desde CSV y exportar ventas a Excel · *Réplica: comprobante de pago en ventas* |
| 7 · Seguridad | Autenticación JWT con refresh tokens, hash de contraseñas, roles y políticas, OWASP API Top 10 (IDOR, inyección, mass assignment), rate limiting | **E7.1** Login con JWT (Usuario pasa a ser el usuario del sistema) · **E7.2** Roles y permisos: un vendedor solo edita sus ventas · **E7.3** Auditoría OWASP de tu propia API |

### Nivel experto

| Módulo | Contenido | Ejercicios |
|---|---|---|
| 8 · Testing | xUnit, tests unitarios de reglas de negocio, tests de integración con `WebApplicationFactory` y Testcontainers (PostgreSQL real) | **E8.1** Tests unitarios de las reglas de stock · **E8.2** Tests de integración de Ventas |
| 9 · Observabilidad y depuración | Logging estructurado con Serilog, correlation id, health checks, introducción a OpenTelemetry, depuración avanzada en Rider | **E9.1** Serilog y correlation id · **E9.2** Health checks con comprobación de la BD |
| 10 · Despliegue | Docker multi-stage, docker-compose, CI con GitHub Actions, hosting gratuito (Render o Azure + Neon), migraciones al desplegar | **E10.1** Dockerfile y docker-compose · **E10.2** CI con build y tests · **E10.3** Despliegue y conexión con el front publicado (Claude hace la parte del front) |
| 11 · Arquitectura y escalado | Capas frente a vertical slices, caché (HybridCache, output cache), tareas en segundo plano, versionado de API | **E11.1** Caché de catálogos e informes con invalidación · **E11.2** Reinicio diario de los datos de la demo y rate limiting público · **E11.3** ⭐ API v2: ventas con varias líneas (maestro-detalle) sin romper v1 |
| 12 · Base de datos avanzada | Normalización, constraints, vistas y vistas materializadas, funciones y triggers, niveles de aislamiento y bloqueos, backups, convención de nombres | **E12.1** Constraints y nombres en snake_case sin perder datos · **E12.2** Vistas materializadas para informes · **E12.3** Aislamiento, bloqueos y un deadlock provocado · **E12.4** Backup y restauración |

### Incidencias (después del desarrollo)

Tickets como los que llegan en producción: solo el síntoma, sin la causa. Hay que **reproducir, encontrar la causa raíz, arreglar, evitar que vuelva** (test o validación) y escribir un **postmortem** corto. Claude los publica como issues con la etiqueta `incidencia` cuando llegas al módulo indicado. Algunos son bugs que **ya existen** en el código; otros los introduce Claude, como haría un compañero con un PR desafortunado.

| Ticket | Síntoma | Se abre tras |
|---|---|---|
| INC-01 | Crear una venta desde la demo del portfolio da "error del servidor". | Módulo 3 |
| INC-02 | La lista de usuarios da 500 en cuanto alguien sube un documento. | Módulo 3 |
| INC-03 | La pantalla de ventas tarda muchísimo en cargar. | Inicio del Módulo 4 |
| INC-04 | El informe mensual no cuadra con contabilidad: hay ventas que caen en el mes siguiente. | Módulo 4 |
| INC-05 | Error 500 intermitente en producción; solo tienes los logs. | Módulo 9 |
| INC-06 | "The connection pool has been exhausted" cuando hay carga. | Módulo 8 |
| INC-07 | Un vendedor ha modificado ventas de otro vendedor. | Módulo 7 |
| INC-08 | Tras desplegar, la API no arranca. | Módulo 10 |
| INC-09 | Aviso de seguridad: un paquete tiene una vulnerabilidad conocida. | Módulo 10 |
| INC-10 | Un cambio en la API ha roto la demo del portfolio. | Módulo 11 |
| INC-11 | Se han borrado datos en producción. | Módulo 12 |

---

## Progreso

| Ejercicio | Estado | Nota | Revisión |
|---|---|---|---|
| Nivel 0 · Puesta a punto | ✅ Hecho por Claude | — | — |
| [E1.1](https://github.com/ddmartinezpro/ventas-api/issues/1) · Endpoint de información y middleware de tiempos | ⬜ Pendiente | | |
| [E1.2](https://github.com/ddmartinezpro/ventas-api/issues/2) · Ciclos de vida de DI | ⬜ Pendiente | | |
| [E1.3](https://github.com/ddmartinezpro/ventas-api/issues/3) · CORS configurable por entorno | ⬜ Pendiente | | |
| E2.1 · Consultas SQL de negocio | ⬜ Pendiente | | |
| E2.2 · SKU y stock mínimo | ⬜ Pendiente | | |
| E3.1 · Catálogo modelo: TipoPagos | ⬜ Pendiente | | |
| E3.2 · Manejo global de errores | ⬜ Pendiente | | |

Estados: ⬜ pendiente · 🔄 en curso · 👀 en revisión · ✅ hecho. La tabla crece con cada módulo.

## Relación con el plan del portfolio

El curso cubre la Fase 7 del plan del portfolio (`docs/plan-implementacion.md` en el repo del front): al terminarlo, la demo de Ventas tiene una API pública.

| Tarea del portfolio | Dónde se hace |
|---|---|
| F7.1 Contrato de la API | E3.1, E3.2 y réplicas |
| F7.2 Reglas de negocio | E5.1, E5.2 |
| F7.3 CORS | E1.3 |
| F7.4 Configuración por entorno | Módulo 0 y E1.3 |
| F7.5 Dockerfile y `/health` | E9.2, E10.1 |
| F7.6 Hosting | E10.3 |
| F7.7 Datos de la demo pública | E11.2 |
| F7.8 Conectar el front publicado | E10.3 |
| F7.9 Documentación de la API | Módulo 0 (Scalar) y E10.3 |
| F7.10 Convención de nombres en la BD | E12.1 |

## Decisiones del curso

| Fecha | Decisión |
|---|---|
| 2026-12-08 | Repo público `ddmartinezpro/ventas-api` (la misma cuenta que el portfolio). |
| 2026-12-08 | .NET 10 LTS: .NET 8 se quedó sin soporte el 2026-11-10 y .NET 11 es STS. |
| 2026-12-08 | OpenAPI con `Microsoft.AspNetCore.OpenApi` y Scalar en lugar de Swashbuckle, como las plantillas actuales. |
| 2026-12-08 | `dotnet-ef` como herramienta local (`dotnet-tools.json`) para que todos usen la misma versión. |
| 2026-12-08 | `Usuario` pasará a ser el usuario que inicia sesión (Módulo 7). Los archivos irán a la imagen de producto y al comprobante de pago. |
| 2026-12-08 | Ejercicios sin autocompletado de IA; revisión de Claude en `docs/curso/revisiones/`. |
| 2026-12-08 | Los resúmenes de los niveles avanzado y experto se escriben al llegar a cada módulo. |
