# BIM Pulse

Sistema de vigilancia tecnológica para la intersección entre **BIM** (Building Information Modeling) e **Inteligencia Artificial (IA)**, orientado a ingenieros y arquitectos.

BIM Pulse rastrea noticias, papers, lanzamientos de software, changelogs y normativas relevantes; los convierte en **señales verificables**; elimina duplicados (incluso entre fuentes distintas que cubren el mismo evento); prioriza lo que es genuinamente nuevo frente a lo que ya se conoce; y genera una guía práctica de acción para decidir qué vale la pena probar.

## Los 3 modos

| Modo | Ruta | Qué hace |
|---|---|---|
| **Lector** | `/` | Feed diario de señales verificadas, agrupadas por fecha, con resumen, evidencia (link a la fuente original) y guía de acción ("¿vale la pena probarlo?") |
| **Operador** | `/operador` | Administración de fuentes (alta, activar/desactivar), historial de corridas de ingesta y logs con nivel de severidad (info/warning/error) |
| **LinkedIn** | `/linkedin` | Selección de señales verificadas, generación de un borrador de post con IA, y registro del doc resultante en ClickUp Docs |

## Arquitectura

Solución .NET de 3 proyectos:

```
BimPulse.slnx
└── src/
    ├── BimPulse.Web             Blazor Web App (UI + composición/DI)
    ├── BimPulse.Core            Modelos de dominio + interfaces de servicios (sin dependencias externas)
    └── BimPulse.Infrastructure  Implementaciones: EF Core, scraping RSS, IA, ClickUp, deduplicación
```

`BimPulse.Core` no depende de nada fuera de .NET base — define el vocabulario del dominio (`Signal`, `Source`, `IngestionRun`) y los contratos (`IFeedFetcher`, `IAiEngine`, `IClickUpClient`, `IDeduplicationService`) que `BimPulse.Infrastructure` implementa. `BimPulse.Web` solo conoce las interfaces vía inyección de dependencias.

### Modelo de dominio

- **`Signal`**: una noticia, paper, release, changelog o patente ya procesada. Incluye tipo (`SignalType`), categoría, estado de verificación (`Unverified` / `Verified` / `Duplicate` / `Rejected`), hash de contenido para deduplicación, puntaje de novedad (0-100), resumen y guía de acción generados por IA, y referencias a la tarea y al documento de ClickUp asociados.
- **`Source`**: una fuente RSS/Atom con su categoría y tipo de señal por defecto.
- **`IngestionRun`** / **`IngestionLogEntry`**: registro de cada corrida del job de ingesta (fuentes procesadas, señales encontradas/nuevas/duplicadas) y su log detallado — es lo que alimenta el Modo Operador.

### Pipeline de ingesta

Un `BackgroundService` (`FeedSyncService`) corre cada 6 horas:

1. Por cada fuente activa, descarga su feed RSS/Atom (`RssFeedFetcher`, usando `System.ServiceModel.Syndication`)
2. Descarta URLs ya vistas de esa misma fuente
3. Para cada señal nueva, busca un **duplicado probable** entre fuentes distintas (`DeduplicationService`: similitud de Jaccard sobre el título, ventana de ±3 días) — si lo encuentra, la marca `Duplicate` y no la procesa más
4. Si es genuinamente nueva, la envía a Claude (`ClaudeAiEngine`) para resumen, clasificación y **puntaje de novedad relativo**: el prompt incluye las señales verificadas de los últimos 30 días en la misma categoría, para que la IA compare contra lo que el sistema ya sabe en vez de juzgar en el vacío
5. Crea una tarea de revisión en ClickUp (`ClickUpClient`) para el flujo editorial
6. Cualquier falla en un paso (feed roto, IA sin credenciales, ClickUp sin credenciales) se registra como log y **no aborta la corrida** — el resto de las fuentes/señales se sigue procesando. Si hubo errores, se crea una tarea de alerta en ClickUp.

## Stack tecnológico

| Capa | Tecnología | Uso |
|---|---|---|
| Runtime | **.NET 10** (LTS, nov. 2025) | Elegido por ser la versión LTS vigente (3 años de soporte) |
| UI | **Blazor Web App**, render mode *Interactive Server* | Toda la lógica corre en el servidor; evita duplicar código cliente/servidor y simplifica las llamadas a APIs externas (IA, ClickUp) |
| Persistencia | **Entity Framework Core 10** + **SQLite** | Base de datos local en archivo (`bimpulse.db`), migraciones versionadas en el repo |
| Ingesta | `System.ServiceModel.Syndication` | Parseo de feeds RSS 2.0 y Atom (incluye queries de la API de arXiv) |
| Scraping | `HtmlAgilityPack` | Reservado para fuentes sin feed RSS (aún no usado activamente) |
| IA | **API de Claude** (Anthropic) vía `HttpClient` directo | Resumen, clasificación, puntaje de novedad y redacción de posts de LinkedIn |
| Gestión editorial | **API de ClickUp** (v2 tareas / v3 docs) | Tareas de revisión por señal, alertas de corridas fallidas, registro de documentos generados en ClickUp Docs |

No se usan SDKs de terceros para Claude ni ClickUp — son llamadas HTTP directas a sus APIs REST, lo que mantiene las dependencias mínimas y explícitas.

## Fuentes configuradas

| Fuente | Tipo | Categoría por defecto |
|---|---|---|
| AEC Magazine | Noticias | Software |
| Architosh | Noticias | Software |
| BIM+ (pbctoday) | Noticias | Software |
| BIM Ireland | Noticias | Software |
| Construction Dive | Noticias | Metodología |
| NIMA (organismo de normativas BIM del Reino Unido) | Noticias | Normativas |
| viAct (IA + construcción) | Noticias | Inteligencia Artificial |
| arXiv — query dirigida "BIM + IA" | Papers | Inteligencia Artificial |

La categoría por defecto es solo un *fallback*: una vez que la IA enriquece la señal, la reclasifica según el contenido real.

## Cómo correr el proyecto

**Requisitos**: .NET 10 SDK.

```bash
dotnet restore
dotnet build
```

### Configurar credenciales (no van en el repo)

```bash
cd src/BimPulse.Web
dotnet user-secrets set Claude:ApiKey <tu-api-key>
dotnet user-secrets set ClickUp:ApiToken <tu-token>
dotnet user-secrets set ClickUp:WorkspaceId <id>
dotnet user-secrets set ClickUp:SignalsListId <id>
dotnet user-secrets set ClickUp:AlertsListId <id>
```

Sin estas credenciales la app funciona igual (ingesta, dedup y logs), pero las señales quedan `Unverified` (no se enriquecen ni se listan en Modo Lector) y no se crean tareas/docs en ClickUp — los errores quedan visibles en Modo Operador con un mensaje explicando qué falta configurar.

### Ejecutar

```bash
dotnet run --project src/BimPulse.Web
```

La primera vez que arranca, aplica las migraciones de EF Core automáticamente y siembra las fuentes iniciales (`SeedData.cs`) si la base está vacía.

> **Nota**: si el proyecto vive dentro de una carpeta sincronizada por Google Drive/OneDrive, `BimPulse.Web.csproj` tiene `UseAppHost=false` para evitar que el build falle por locks de archivo del sincronizador.

## Estado del proyecto

- ✅ Pipeline de ingesta, deduplicación y modelo de dominio completos
- ✅ Los 3 modos (Lector/Operador/LinkedIn) funcionales
- ✅ Integración con Claude y ClickUp implementadas (requieren credenciales propias para activarse)
- ✅ 8 fuentes reales verificadas y cargadas
- ⏳ Pendiente: credenciales de producción para Claude y ClickUp, scoring de novedad con más historial real, fuentes adicionales de normativas locales (Brasil/LatAm)
