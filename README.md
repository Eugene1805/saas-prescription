# saas-prescription

Microservicio **Prescription** del proyecto academico **SaaS Vital (Plataforma SaaS Gestion Hospitalaria)**.

> Proyecto academico multitenant de dos desarrolladores y ocho semanas, exclusivamente con datos sinteticos. No es un sistema hospitalario completo ni un producto certificado de prescripcion medica real.

## Proposito y estado actual (`PRESCRIPTION-02`)

Prescription es propietario del ciclo de vida formal de prescripciones farmacologicas (`CU-07`), su contenido, autoria, fechas en `GMT-6`, emision con snapshot historico inmutable, anulacion con motivo obligatorio, operacion atomica e idempotente **Anular y duplicar**, conservacion historica y plantilla HTML formal.

- **Arquitectura Vertical Slice + dominio explicito:** [ADR-0001](docs/adr/ADR-0001-prescription-architecture.md)
  - `Prescription.Domain`: agregado `Prescription`, entidad `PrescriptionItem`, bitacora `PrescriptionAuditEvent`, maquina de estados cerrada (`BORRADOR -> EMITIDA -> ANULADA`), reloj estricto `GMT-6` y politicas puras `CU-07`/`CU-10`/`CU-14` sin dependencias externas.
  - `Prescription.Application`: slices por operacion dentro de `Features/` (`CreateDraft`, `UpdateDraft`, `Issue`, `GetById`, `List`, `Cancel`, `CancelAndDuplicate`, `RenderHtml`) y puertos *fail-closed* sin MediatR ni paquetes de infraestructura.
  - `Prescription.Infrastructure`: persistencia privada **PostgreSQL 17** (`ADR-0002` Alternativa B, esquema `prescription`, resolver multitenant + CNPG, secuencia `prescription_folio_seq` e indice unico por `Idempotency-Key`), autenticacion **JWT RS256** (`IDENTITY-SEC-01`, clave publica unicamente) y renderizado HTML.
  - `Prescription.Api`: Minimal APIs en `/v1/prescriptions`, sondas `/health`, `/health/live`, `/health/ready`, CORS, OpenAPI v1 y Scalar (desarrollo).

## Contratos HTTP principales (`/v1/prescriptions`)

| Ruta | Metodo | Rol autorizado | Descripcion |
|---|---|---|---|
| `/v1/prescriptions` | `GET` | `ESPECIALISTA` | Lista recetas emitidas/anuladas autorizadas y borradores propios (`?recordId=&patientId=&encounterId=&status=`). |
| `/v1/prescriptions/{prescriptionId}` | `GET` | `ESPECIALISTA` | Consulta detalle y bitacora; bloquea borradores privados ajenos (`403 FORBIDDEN_PRIVATE_DRAFT`). |
| `/v1/prescriptions/{prescriptionId}/html` | `GET` | `ESPECIALISTA` | Plantilla HTML formal (`text/html`) con aviso visible si `ANULADA`, sin depender de `saas-documents`. |
| `/v1/prescriptions` | `POST` | `ESPECIALISTA` | Crea borrador (`BORRADOR`) validando paciente/expediente/atencion. |
| `/v1/prescriptions/{prescriptionId}` | `PUT` | `ESPECIALISTA` autor | Edita borrador propio; bloquea recetas `EMITIDA`/`ANULADA` (`409 RX_IMMUTABLE`). |
| `/v1/prescriptions/{prescriptionId}/issue` | `POST` | `ESPECIALISTA` autor | Exige permiso `canPrescribe`, atribucion registrada e items completos (`200 EMITIDA`). |
| `/v1/prescriptions/{prescriptionId}/cancel` | `POST` | `ESPECIALISTA` autor | Anula receta `EMITIDA` con motivo obligatorio preservando contenido e historial (`200 ANULADA`). |
| `/v1/prescriptions/{prescriptionId}/cancel-and-duplicate` | `POST` | `ESPECIALISTA` autor | Anula original y crea nuevo `BORRADOR` independiente en transaccion ACID idempotente (`Idempotency-Key`). |

## Arranque local con Docker Compose multitenant

Puerto de API reservado en host: **`127.0.0.1:8086`** (bases PostgreSQL 17 en `5448`, `5449` y `5450`).

```bash
cp .env.example .env
# Configurar passwords locales y JWT_PUBLIC_KEY_PEM (clave publica RSA >= 2048 bits de saas-identity)
docker compose up -d --build
```

## Compilacion y pruebas

```bash
dotnet restore Saas.Prescription.sln
dotnet build Saas.Prescription.sln --configuration Release --no-restore
dotnet test tests/Prescription.UnitTests/Prescription.UnitTests.csproj --configuration Release --no-build --verbosity normal
dotnet test tests/Prescription.IntegrationTests/Prescription.IntegrationTests.csproj --configuration Release --no-build --verbosity normal
```

## CI/CD

Ver [`docs/engineering/GIT-CI-CD.md`](docs/engineering/GIT-CI-CD.md). En PRs (`develop` / `main`) ejecuta compilacion, unitarias, pruebas reales con 2 instancias PostgreSQL 17, build Docker no-root y coleccion Postman/Newman con RS256 efimero; la publicacion en GHCR se restringe exclusivamente a `push` en `main` por `${GITHUB_SHA}`.
