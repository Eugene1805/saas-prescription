# Convenciones Git y CI/CD - Prescription

## Flujo de ramas adoptado

`saas-prescription` adopta las mismas convenciones de equipo verificadas en `saas-platform` y `saas-clinical`:

- `main`: version promovida y candidata a publicacion en GHCR y despliegue declarativo.
- `develop`: rama de integracion y validacion continua.
- `feature/*`: ramas de trabajo creadas desde `develop`.

Flujo previsto:

`feature/*` -> PR -> `develop` -> validacion -> PR -> `main` -> GHCR -> actualizacion declarativa por digest en `saas-infra` -> Argo CD -> K3s.

- **Sincronizacion posterior a promociones (`main` -> `develop`):** tras promover `develop` -> `main` mediante *merge commit*, sincronizar `develop` incorporando `origin/main` mediante **merge commit** (no `squash`) para preservar la ascendencia y evitar divergencias.
- **Convencion de commits:** `feat:`, `fix:`, `docs:`, `test:`, `ci:`, `chore:`, `refactor:`.
- **Prohibiciones:** sin `push` directo a ramas protegidas, `force push`, borrado de ramas protegidas, mezcla no autorizada ni modificacion de otros repositorios desde este flujo.

## Pipeline CI/CD definido en `.github/workflows/ci.yml`

El workflow [`.github/workflows/ci.yml`](../../.github/workflows/ci.yml) define disparadores `pull_request` (`develop`, `main`) y `push` (`develop`, `main`), con concurrencia por rama/workflow (`cancel-in-progress` unicamente en PR):

| Job | Nombre de check | Condicion | Permisos | Alcance |
|---|---|---|---|---|
| `build-and-test` | `Build and test (.NET 10)` | Siempre | `contents: read` | Verifica compatibilidad del SDK con `global.json` (`dotnet --version`), restaura, compila en `Release` y ejecuta pruebas sobre `Saas.Prescription.sln`. |
| `docker-build` | `Docker build verification` | `needs: build-and-test` | `contents: read` | Construye `ghcr.io/eugene1805/saas-prescription:${GITHUB_SHA}` con metadatos OCI, valida `/health/live`, `/health/ready` y usuario no root; en `push` a `main` guarda la imagen como artefacto temporal (`retention-days: 1`). |
| `publish-ghcr` | `Publish image to GHCR` | `needs: [build-and-test, docker-build]` y `push` a `refs/heads/main` | `packages: write` | Descarga y carga la **misma** imagen validada (sin reconstruir), inicia sesion en `ghcr.io` con `GITHUB_TOKEN`, publica `:${GITHUB_SHA}` (sin `latest`), registra referencia, SHA y digest inmutable en `GITHUB_STEP_SUMMARY` y cierra sesion. |

Principios de seguridad y compatibilidad GitOps (`saas-infra`):

- Acciones oficiales fijadas por SHA completo (`actions/checkout`, `actions/setup-dotnet`, `actions/upload-artifact`, `actions/download-artifact`) con `persist-credentials: false`.
- Permisos minimos (`contents: read` en validacion; `packages: write` aislado al job `publish-ghcr` en `main`).
- Sin `pull_request_target`, sin secretos en PR, sin PAT, sin `kubeconfig` ni tokens de Argo CD.
- Imagen compatible con el patron GitOps (`runAsNonRoot`, puerto `8080`, sondas `/health/live` y `/health/ready`, despliegue por digest `@sha256:...`).

## Diferenciacion de estado (`PRESCRIPTION-01`)

| Elemento | Estado actual | Observaciones |
|---|---|---|
| ADR arquitectonico (`PRESCRIPTION-00`), `.editorconfig`, `.gitattributes`, `.gitignore` y `.github/workflows/ci.yml` | **Configurado en el repositorio** | Incluye los 3 jobs (`Build and test (.NET 10)`, `Docker build verification`, `Publish image to GHCR`). |
| CI remoto en PR hacia `develop` (`build-and-test`, `docker-build`, `publish-ghcr` omitido) | **Verificable en GitHub Actions al abrir el PR** | La evidencia real de ejecucion remota se consulta tras publicar ramas y abrir el PR hacia `develop`. |
| Publicacion en GHCR (`Publish image to GHCR`) | **Configurada, no ejecutada todavia** | Solo se ejecuta tras promover e integrar en `main`; nunca en ramas `feature/*` ni `develop`. |
| Rulesets / proteccion de ramas en GitHub (`develop` y `main`) | **Pendiente de configuracion remota** | Se configuraran tras crear el repositorio remoto, enlazando los checks reales de CI. |
| Integracion PostgreSQL 17 / EF Core / RS256 (`CU-07`) | **Planificado para `PRESCRIPTION-02` / `03`** | Se incorporara sobre la estructura `Features/` y `Prescription.Domain` definida en [`ADR-0001`](../adr/ADR-0001-prescription-architecture.md). |
