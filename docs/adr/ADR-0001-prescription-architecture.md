# ADR-0001 - Arquitectura interna de `saas-prescription` (PRESCRIPTION-00)

- **Fecha:** 2026-11-28
- **Estado:** aprobada (`PRESCRIPTION-00`, lista para `PRESCRIPTION-01`)
- **Ambito:** arquitectura interna de `saas-prescription`, invariantes de negocio de `CU-07`, fronteras de servicio y restricciones operativas iniciales

## Contexto

Prescription pertenece a **SaaS Vital (Plataforma SaaS Gestion Hospitalaria)**, proyecto academico multitenant para clinicas de dos desarrolladores, con datos exclusivamente sinteticos y backend en **.NET 10 / ASP.NET Core**. Gestiona el ciclo de vida formal de recetas farmacologicas (`CU-07`) manteniendo autonomia respecto a `Clinical`, `Identity`, `Platform` y `Document`, evolucionando de forma incremental sin sobreingenieria.

## Decision arquitectonica

Adoptar **Clean Architecture ligera**, organizacion de casos de uso por funcionalidad (**Vertical Slices** dentro de `Prescription.Application/Features/`) y **modelo de dominio explicito** en `Prescription.Domain`, reflejados en cuatro proyectos ligeros alineados con `saas-clinical`:

- **`Prescription.Domain`:** agregado `Prescription`, entidad hija `PrescriptionItem`, maquina de estados cerrada (`BORRADOR -> EMITIDA -> ANULADA`), snapshot historico inmutable, invariantes de autoria/emision/anulacion y errores de dominio. Sin dependencias a otros proyectos ni a ASP.NET Core, EF Core, Npgsql, Kubernetes, JWT o clientes externos.
- **`Prescription.Application`:** slices por operacion dentro de `Features/` (`CreateDraft`, `UpdateDraft`, `Issue`, `GetById`, `List`, `Cancel`, `CancelAndDuplicate`), coordinacion de autorizacion *fail-closed*, idempotencia y puertos explicitos (`ITenantAccessStatePort`, `IPrescriberAuthorityPort`, `IClinicalPrescriptionAccessPort`). Depende unicamente de `Prescription.Domain`.
- **`Prescription.Infrastructure`:** persistencia privada EF Core 10 + PostgreSQL 17, migraciones, resolver multitenant y adaptadores de integracion. Depende de `Prescription.Application` y `Prescription.Domain`.
- **`Prescription.Api`:** transporte HTTP Minimal API, validacion de entrada, autenticacion JWT `RS256`, probes tecnicos y raiz de composicion. Referencia `Prescription.Application` y `Prescription.Infrastructure`.

## Reglas ratificadas en PRESCRIPTION-00 (CU-07 / CU-10 / CU-14)

1. **Maquina de estados cerrada:** solo existen `BORRADOR`, `EMITIDA` y `ANULADA` con transiciones explicitas (`CreateDraft -> BORRADOR`, `UpdateDraft -> BORRADOR`, `Issue: BORRADOR -> EMITIDA`, `Cancel: EMITIDA -> ANULADA`). Nunca se expone un endpoint generico de cambio arbitrario de estado.
2. **Autoria exclusiva en edicion, emision y anulacion ordinaria:** solo el **especialista autor** puede crear, editar borradores, emitir (requiriendo cuenta activa, acceso clinico vigente, facultad `canPrescribe` y atribucion profesional ficticia registrada) y anular sus propias recetas emitidas. Otros especialistas autorizados en el expediente pueden consultar recetas `EMITIDA` y `ANULADA` en modo solo lectura; los borradores son privados para su autor; `ADMIN_CLINICA`, `AUXILIAR` y `SUPER_ADMIN` quedan bloqueados sobre el contenido de recetas (`CU-10`).
3. **Inmutabilidad y snapshot historico:** al emitir se congelan los datos de identificacion profesional (`authorName`, `authorSpecialty`, `authorLicenseCode`, `authorTitle`) y contexto clinico minimo en `Prescription` para que cambios futuros en el directorio o paciente no alteren retrospectivamente recetas emitidas o anuladas.
4. **Anular y duplicar como nuevo borrador (transaccional e idempotente):** requiere motivo obligatorio, cancela la receta original conservando su contenido/fecha/autor de anulacion (`GMT-6`), crea en la misma transaccion ACID un nuevo `BORRADOR` independiente referenciando `DuplicatedFromPrescriptionId` y se protege contra reintentos mediante `Idempotency-Key` e indice unico por tenant.
5. **Campos minimos ratificados (conciliados con `Vital`):** `folio`, `patientId`, `recordId`, `encounterId`, `items[]` (`medication`, `dose`, `frequency`, `duration`, `notes?`), `generalInstructions`, timestamps en `GMT-6` (`createdAtGmt6`, `updatedAtGmt6`, `issuedAtGmt6`, `cancelledAtGmt6`), `cancelledByName`, `cancellationReason` y `duplicatedFromPrescriptionId`.

## Fronteras, contratos y brechas registradas

- **Autonomia frente a `Clinical` y `Document`:** `saas-prescription` es propietario unico de sus tablas, migraciones, ciclos de estado y plantilla HTML de representacion de receta. No depende en absoluto de `saas-documents` (la generacion PDF queda condicionada a disponibilidad futura) ni accede a tablas privadas de otros servicios.
- **Seguridad `IDENTITY-SEC-01`:** consumira `RS256` exclusivamente con clave publica RSA (`>= 2048` bits, `iss=saas-identity`, `aud=vital-saas`, `ClockSkew=30s`, `sub=accountId`, `role`, `tenant_id` obligatorio en roles clinicos y ausente en `SUPER_ADMIN`).
- **Brechas documentadas para `PRESCRIPTION-02` / `PRESCRIPTION-03`:** el JWT emitido actualmente por `saas-identity` (`JwtTokenIssuerAdapter.cs`) contiene `sub`, `email`, `jti`, `iat`, `role`, `full_name` y `tenant_id`, pero no transporta `canPrescribe` ni `professionalAttribution`; asimismo `saas-clinical` (`CLINICAL-01A`) aun no expone endpoints gRPC. Por ello la aplicacion define puertos explicitos (`IPrescriberAuthorityPort`, `IClinicalPrescriptionAccessPort`, `ITenantAccessStatePort`) con politica *fail-closed* y puerto local HTTP reservado `8086` para Docker Compose en incrementos posteriores.
- **Persistencia multitenant `ADR-0002`:** instancia PostgreSQL 17 dedicada por clinica con esquema privado `prescription`, compatible con archivos `{tenantId:D}.connection` (CNPG) y `SslMode=Require`, sin credenciales administrativas globales ni migraciones indiscriminadas desde todos los pods.

## Exclusiones explicitas

Se excluyen por diseno: MediatR, repositorios genericos, Unit of Work sobre EF Core, CQRS con bases separadas, Event Sourcing, Saga/Outbox distribuidas, RabbitMQ, Redis, plantillas diferenciadas por especialidad, editor visual, generacion PDF obligatoria, firmas electronicas certificadas, catalogo farmacologico nacional y validaciones automaticas de dosis o interacciones.
