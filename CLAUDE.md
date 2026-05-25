# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Development Workflow

This project uses **Superpowers TDD** — write the failing test first, watch it fail, then write the minimal implementation. The full Red-Green-Refactor cycle is enforced: no production code without a failing test first.

Skills in use every session:
- `superpowers:brainstorming` — before any new feature or behavior change
- `superpowers:test-driven-development` — before writing any implementation code
- `superpowers:systematic-debugging` — before proposing any fix
- `superpowers:verification-before-completion` — before claiming work is done

**First-time setup for new devs:** The Superpowers plugin and marketplace are declared in `.claude/settings.json` (committed to this repo). Claude Code will prompt you to install the plugin from `obra/superpowers-marketplace` on first open — accept it. No manual config needed beyond that.

## Build & Run

```bash
# Restore and build entire solution (requires .NET 10 SDK + Aspire workload)
dotnet workload install aspire
dotnet restore GrandNode.sln
dotnet build GrandNode.sln

# Run the main web application
dotnet run --project src/Web/Grand.Web

# Run via .NET Aspire (auto-starts MongoDB in Docker)
dotnet run --project src/Aspire/Aspire.AppHost
```

## Testing

Tests hit a **real MongoDB** instance — start one before running tests:
```bash
docker run -d -p 27017:27017 mongo
```

Override MongoDB connection with the `MONGO_URI` environment variable (defaults to `mongodb://localhost`).

```bash
# Run all tests
dotnet test GrandNode.sln

# Run a single test project
dotnet test src/Tests/Grand.Business.Catalog.Tests/Grand.Business.Catalog.Tests.csproj

# Run a specific test class (MSTest filter syntax)
dotnet test src/Tests/Grand.Business.Catalog.Tests/Grand.Business.Catalog.Tests.csproj --filter "ClassName=Grand.Business.Catalog.Tests.Services.Products.ProductServiceTests"
```

Tests use **MSTest** (`[TestClass]`, `[TestInitialize]`, `[TestMethod]`) with **Moq** for mocks. Repository tests use `MongoDBRepositoryTest<T>` which connects to the real MongoDB and drops/recreates collections per test class.

## Vue Admin Frontend

Located in `src/Web/Grand.Web/vueapp/` (Vue 2 + Bootstrap Vue):
```bash
cd src/Web/Grand.Web/vueapp
npm install
npm run build      # production build
npm run serve      # dev server with hot reload
npm run lint
```

## Architecture Overview

### Layer Structure

```
src/
├── Core/
│   ├── Grand.Domain/          # Entity models (MongoDB documents), no business logic
│   ├── Grand.Data/            # IRepository<T> abstraction + MongoDB & LiteDB implementations
│   ├── Grand.Infrastructure/  # DI wiring, plugin/module loading, AutoMapper init, MediatR setup
│   ├── Grand.SharedKernel/    # Shared primitives, extensions, base types
│   └── Grand.Mapping/        # AutoMapper profile base class
├── Business/
│   ├── Grand.Business.Core/   # All service interfaces (IProductService, IOrderService, etc.)
│   └── Grand.Business.*/      # Service implementations grouped by domain
├── Modules/                   # Optional feature modules loaded at runtime
│   ├── Grand.Module.Api/      # REST API (OpenAPI/Scalar, JWT auth)
│   ├── Grand.Module.Installer/
│   ├── Grand.Module.Migration/
│   └── Grand.Module.ScheduledTasks/
├── Plugins/                   # Payment, shipping, tax, auth, widget plugins
└── Web/
    ├── Grand.Web/             # Main entry point (Program.cs, appsettings, static assets)
    ├── Grand.Web.Admin/       # Admin panel controllers/views (area: "Admin")
    ├── Grand.Web.Store/       # Per-store management controllers/views (area: "Store")
    ├── Grand.Web.Vendor/      # Vendor panel (area: "Vendor")
    └── Grand.Web.Common/      # Shared middleware, filters, view components, startup helpers
```

### Key Patterns

**Startup Registration** — Every assembly that needs to register services or middleware implements `IStartupApplication`. `StartupBase` discovers all implementations via `ITypeSearcher` (assembly scanning with Scrutor). Register services in `ConfigureServices`, configure the pipeline in `Configure`. Set `BeforeConfigure = true` to run before the main registration pass.

**CQRS with MediatR** — Business logic flows through MediatR commands and queries. Command/query models live in `Commands/Models/` or `Queries/` subdirectories; their handlers live in parallel `Commands/Handler/` or `Queries/Handlers/` directories. Use `IMediator.Send()` to dispatch.

**Data Access** — Inject `IRepository<T>` where `T : BaseEntity`. The underlying store is MongoDB (primary) or LiteDB (for lightweight/embedded use). Repository implementations are registered by `Grand.Data`'s startup class depending on `DbProvider` setting.

**AutoMapper** — Implement `IAutoMapperProfile` (which extends `Grand.Mapping.Profile`) to register mappings. `StartupBase` collects all implementations at startup.

**Plugin System** — Plugins are compiled into `src/Web/Grand.Web/Plugins/<PluginName>/` at build time and loaded dynamically at runtime. Enable/disable via the admin UI (stored in `App_Data/InstalledPlugins.json`).

**Module System** — Modules (like the API module) are loaded based on `FeatureManagement` section in `appsettings.json`. Each module outputs its DLL to `src/Web/Grand.Web/Modules/<ModuleName>/`.

### Dependency Direction

`Web → Business.Core (interfaces) ← Business.* (implementations)`  
`Business.* → Domain → SharedKernel`  
`Grand.Data → Domain`  
`Infrastructure → Data, Domain, Mapping`

All service interfaces live in `Grand.Business.Core/Interfaces/`. Never reference implementation projects directly from Web layer — depend only on interfaces.

### Multi-Portal Setup

`Grand.Web` hosts three MVC areas in one process:
- `Admin` area — handled by `Grand.Web.Admin` assembly
- `Store` area — handled by `Grand.Web.Store` assembly  
- `Vendor` area — handled by `Grand.Web.Vendor` assembly

Each area has its own `IStartupApplication`, controllers, Razor views, and view components.
