# Coleccion Postman / Newman - saas-prescription (RS256 IDENTITY-SEC-01)

Pruebas automatizadas de `saas-prescription` (`CU-07`, `CU-10`, `CU-14`, `CU-15`, aislamiento físico multi-PostgreSQL `ADR-0002`, plantilla HTML formal e idempotencia en `Anular y duplicar`).

## Requisitos previos

En conformidad con **IDENTITY-SEC-01**, este repositorio **no incluye claves privadas ni tokens pre-firmados**. Genera tokens efimeros con tu clave privada local emitida para desarrollo o pruebas:

```bash
node tests/postman/mint-rs256-tokens.mjs \
  --private-key <ruta-private.pem> \
  --base-url http://127.0.0.1:8086 \
  --out tests/postman/.tmp-prescription-env.json
```

Ejecucion con Newman:

```bash
npx newman run tests/postman/Vital.Prescription.postman_collection.json \
  -e tests/postman/.tmp-prescription-env.json
```
