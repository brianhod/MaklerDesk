# MaklerDesk versioned REST API

Base URL for local development: https://localhost:7180. First configure Firebird and the three JWT secrets and run the app as described in README. The app is loopback-only; do not use confidential data or publish it to the internet.

## Authenticate

The two local demo client IDs are **reader** (read) and **broker** (read/write). Token issuance is enabled only in Development and only from a loopback connection. This credential exchange is not OAuth/OIDC and is not a production authentication server.

In the same PowerShell session that generated the secrets (or set $writerSecret securely from your saved user secrets):

```powershell
$base = "https://localhost:7180"
$credentials = @{ clientId = "broker"; clientSecret = $writerSecret } | ConvertTo-Json
$session = Invoke-RestMethod -Method Post -Uri "$base/api/v2/auth/token" -ContentType "application/json" -Body $credentials
$headers = @{ Authorization = "Bearer $($session.accessToken)" }
```

Response (illustrative, not a valid token):

```json
{
  "accessToken": "<JWT omitted>",
  "tokenType": "Bearer",
  "expiresIn": 900
}
```

Do not print or store the token in source files; it expires in 15 minutes by default. Repeat the credential request after expiry. Invalid/missing token = 401; a valid reader token on a write endpoint = 403.

## Version 1 (existing list shapes)

```powershell
Invoke-RestMethod "$base/api/v1/customers" -Headers $headers
Invoke-RestMethod "$base/api/v1/policies" -Headers $headers
Invoke-RestMethod "$base/api/v1/claims" -Headers $headers
Invoke-RestMethod "$base/api/v1/tasks" -Headers $headers
```

Returns the original lightweight arrays. V1 does not support POST/PUT business mutations.

## Version 2

```powershell
Invoke-RestMethod "$base/api/v2/customers?page=1&pageSize=10" -Headers $headers
```

Response envelope: `items`, `page`, `pageSize`, `total`. Page size 1–100 inclusive. V2 adds record `revision` and business details. Relational lists are paginated in Firebird using SQL; documents use their local archive index. The endpoint delegates reads to query handlers and writes to command handlers (see CQRS.md).

Create customer:

```powershell
$customer = @{
    number = "K-API-001"
    name = "Beispielkunde"
    type = "Privatkunde"
    status = "Aktiv"
    email = "demo@example.invalid"
}
$created = Invoke-RestMethod -Method Post -Uri "$base/api/v2/customers" -Headers $headers -ContentType "application/json" -Body ($customer | ConvertTo-Json)
```

Retrieve by GUID, then update:

```powershell
$current = Invoke-RestMethod "$base/api/v2/customers/$($created.id)" -Headers $headers
$customer.name = "Beispielkunde aktualisiert"
$customer.revision = $current.revision
$updated = Invoke-RestMethod -Method Put -Uri "$base/api/v2/customers/$($created.id)" -Headers $headers -ContentType "application/json" -Body ($customer | ConvertTo-Json)
```

PUT is full replacement, not PATCH. For an existing customer include any optional contact details/notes you want to retain. The customer's original creation date is preserved by the server. New number must be unique; a stale revision returns 409 and must be reloaded before editing again.

### V2 input shapes

Use actual customer/policy GUIDs from the API.

Policy:

```json
{
  "number": "VS-API-001",
  "customerId": "00000000-0000-0000-0000-000000000000",
  "insurer": "Demo Versicherer",
  "product": "Haftpflicht",
  "startDate": "2026-12-16T00:00:00",
  "renewalDate": "2027-12-16T00:00:00",
  "annualPremium": 120,
  "commissionRate": 12.5,
  "status": "Aktiv"
}
```

Claim:

```json
{
  "number": "S-API-001",
  "policyId": "00000000-0000-0000-0000-000000000000",
  "title": "Beispielschaden",
  "lossDate": "2026-12-10T00:00:00",
  "reportedDate": "2026-12-12T00:00:00",
  "estimatedLoss": 400,
  "paidAmount": 0,
  "status": "Gemeldet"
}
```

Task:

```json
{
  "customerId": "00000000-0000-0000-0000-000000000000",
  "title": "Rückruf",
  "assignee": "Demo-Makler",
  "dueDate": "2026-12-21T00:00:00",
  "priority": "Normal",
  "status": "Offen"
}
```

For PUT include `revision` and all required fields. All create DTOs accept optional `notes`. Customer DTO also accepts `email`, `phone` and `address`. Status/category values are defined in MaklerDesk.Domain/Models/BrokerModels.cs.

### Document APIs

```powershell
$docs = Invoke-RestMethod "$base/api/v2/documents" -Headers $headers
$doc = $docs.items[0]
Invoke-WebRequest "$base/api/v2/documents/$($doc.id)/versions/$($doc.version)/download" -Headers $headers -OutFile $doc.fileName
```

Association: PUT /api/v2/documents/{id}/association, with customerId and optional policyId/claimId. The LinkDocument command handler and write repository validate that relationships are consistent. Returns 204. Browser UI downloads use the local Blazor circuit; there is no anonymous HTTP download endpoint.

## HTTP response codes

| Code | Meaning |
|---|---|
| 200 | Read/update/token succeeded |
| 201 | Record created (Location header) |
| 204 | Association updated |
| 400 | Invalid or incomplete input, unsupported method/version combination |
| 401 | Missing/invalid/expired token or incorrect local credentials |
| 403 | Insufficient permission or non-loopback request |
| 404 | Unknown record, path or URL version |
| 409 | Duplicate/record revision conflict |
| 429 | Local token endpoint rate limit |

Responses report supported API versions in the `api-supported-versions` header. The API accepts URL segment versions; there is no implicit default.

## Live integration test

A Python 3 standard-library smoke suite is included in tests/api_smoke.py. Run it against a disposable Firebird database only. It creates customer, policy, claim and task test records and changes a sample document association. Make sure the development server is running first, and trust its local certificate. Use the same values configured in user secrets:

```powershell
$env:MAKLERDESK_API_BASE = "https://localhost:7180"
$env:JWT_READER_SECRET = $readerSecret
$env:JWT_WRITER_SECRET = $writerSecret
$env:JWT_SIGNING_KEY = $signingKey
python tests/api_smoke.py
Remove-Item Env:JWT_READER_SECRET, Env:JWT_WRITER_SECRET, Env:JWT_SIGNING_KEY
```

The test signing key is used only to construct deliberately expired, not-yet-valid, incorrectly scoped and wrong-issuer/audience tokens in the disposable environment. Do not disclose a signing key to any real API client. The test does not log secrets.

This demo is not ready for deployment or real customer data. A production API should accept access tokens from a trusted identity provider (OIDC/OAuth flows), enforce per-user/per-resource authorization, refresh/revocation policy and protected secret management.
