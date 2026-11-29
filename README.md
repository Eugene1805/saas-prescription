# saas-prescription

Microservicio **Prescription** del proyecto academico **SaaS Vital (Plataforma SaaS Gestion Hospitalaria)**.

> Proyecto academico multitenant de dos desarrolladores y ocho semanas, exclusivamente con datos sinteticos. No es un sistema hospitalario completo ni un producto certificado de prescripcion medica real.

## Proposito y estado actual

Prescription es propietario del ciclo de vida formal de prescripciones farmacologicas (`CU-07`), su contenido, autoria, fechas de emision/anulacion, motivos de anulacion, conservacion historica y representacion HTML de la receta emitida.

- **Estado actual (`PRESCRIPTION-01`):** base tecnica verificable en **.NET 10 / ASP.NET Core**, compilable en `Release` con advertencias tratadas como errores, endpoints tecnicos `/health/live` y `/health/ready` (`scope: "process-only"`), pruebas HTTP reales en memoria, verificacion automatizada de fronteras entre proyectos, `Dockerfile` multietapa no root y pipeline completo en [`.github/workflows/ci.yml`](.github/workflows/ci.yml).
- **Sin logica de negocio todavia:** la base tecnica no incluye aun entidades de prescripcion, persistencia EF Core, migraciones, autenticacion JWT ni gRPC (`PRESCRIPTION-02` y `PRESCRIPTION-03`).

## Arquitectura interna

Direccion aprobada en **PRESCRIPTION-00** (ver [`ADR-0001`](docs/adr/ADR-0001-prescription-architecture.md)): **Clean Architecture ligera**, operaciones organizadas por funcionalidad (**Vertical Slices** dentro de `Prescription.Application/Features/` cuando se implemente `CU-07`) y **modelo de dominio explicito** en `Prescription.Domain`:

```text
Saas.Prescription.sln
src/
  Prescription.Domain/          # Dominio puro (sin dependencias de otros proyectos ni frameworks)
  Prescription.Application/     # Vertical Slices (Features/) y puertos (depende unicamente de Domain)
  Prescription.Infrastructure/  # Persistencia EF Core, CNPG e integraciones (Application + Domain)
  Prescription.Api/             # Minimal APIs HTTP y raiz de composicion (Application + Infrastructure)
tests/
  Prescription.IntegrationTests/
```

- **Decision sobre `Prescription.UnitTests`:** se pospone la creacion del proyecto unitario hasta `PRESCRIPTION-02` cuando existan reglas de dominio reales, evitando clases o pruebas artificiales en la base tecnica.

## Requisitos tecnicos

- **.NET 10 SDK** (`10.0.100` o superior en la banda `10.0.x`, fijado mediante [`global.json`](global.json)).
- **Docker** (opcional localmente si se cuenta con .NET 10 SDK, obligatorio para construir y validar la imagen runtime no root).

## Compilacion y pruebas

```bash
dotnet restore Saas.Prescription.sln
dotnet build Saas.Prescription.sln --configuration Release --no-restore
dotnet test Saas.Prescription.sln --configuration Release --no-build --verbosity normal
```

Endpoints tecnicos en ejecucion local (`http://localhost:8080`):

| Ruta | Metodo | Respuesta | Alcance |
|---|---|---|---|
| `/health/live` | `GET` | `200 OK` (`application/json`) | `scope: "process-only"` - proceso en ejecucion. |
| `/health/ready` | `GET` | `200 OK` (`application/json`) | `scope: "process-only"` - disponibilidad basica de la API tecnica. |

Un estado `Healthy` en `PRESCRIPTION-01` **unicamente** demuestra que el proceso y su API tecnica responden; **no** implica conectividad a PostgreSQL ni aprovisionamiento de tenants.

## Ejecucion mediante Docker

Imagen multietapa (`mcr.microsoft.com/dotnet/sdk:10.0` -> `mcr.microsoft.com/dotnet/aspnet:10.0`), puerto no privilegiado `8080` y usuario no root (`$APP_UID`):

```bash
docker build --file Dockerfile --tag saas-prescription:local .
docker run --rm -p 8080:8080 saas-prescription:local
```

## CI/CD, alcance y exclusiones

El workflow [`.github/workflows/ci.yml`](.github/workflows/ci.yml) separa estrictamente validacion y publicacion:

- En PR (`develop` / `main`) y `push` a `develop`: ejecuta `Build and test (.NET 10)` y `Docker build verification` con permisos `contents: read` (sin publicar imagenes).
- En `push` a `main`: ejecuta ademas `Publish image to GHCR` (`packages: write`) cargando la misma imagen validada, etiquetada con `${GITHUB_SHA}` (sin `latest`) y registrando su digest inmutable en `GITHUB_STEP_SUMMARY`.
- La promocion declarativa hacia K3s/Argo CD pertenece exclusivamente a `saas-infra` (ver [`docs/engineering/GIT-CI-CD.md`](docs/engineering/GIT-CI-CD.md)).

En `PRESCRIPTION-01` quedan excluidos intencionalmente: entidades de dominio de recetas, EF Core/Npgsql/DbContext/migraciones, autenticacion JWT `RS256`, integraciones HTTP/gRPC con Identity/Clinical/Platform, MediatR, CQRS distribuido, Event Sourcing, RabbitMQ, Redis y manifiestos Kubernetes/Argo CD.
