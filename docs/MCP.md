# MCP server

Endpoint: `http://localhost:5180/mcp` or `https://localhost:7180/mcp` (Streamable HTTP, stateless). Loopback only.

## Tools

| Tool | Permission |
|---|---|
| search_customers, get_customer_overview, list_policies, list_claims, list_tasks, search_documents | broker.read |
| create_task, set_task_status, set_claim_status | broker.write |

A `reader` token does not see the write tools. File contents are never returned. Lists are capped at 50 items and report the total.

## Connect

Start the app, request a token, then register the server (PowerShell, Claude Code shown):

```powershell
$body = @{ clientId = "reader"; clientSecret = $readerSecret } | ConvertTo-Json
$token = (Invoke-RestMethod -Method Post -Uri "https://localhost:7180/api/v2/auth/token" -ContentType "application/json" -Body $body).accessToken
claude mcp add --transport http maklerdesk http://localhost:5180/mcp --header "Authorization: Bearer $token"
```

Use `clientId = "broker"` with `$writerSecret` for write access.

Tokens expire after 15 minutes. For longer sessions set `Jwt:AccessTokenMinutes` (maximum 60), then re-run `claude mcp remove maklerdesk` and the commands above.

To test without an AI client, run `npx @modelcontextprotocol/inspector`, choose Streamable HTTP, enter the URL and the Authorization header.

## Privacy and safety

Tool results are sent to the model provider of whichever client connects. Use demo data only. Records contain free-text fields (notes, titles) that a model may read, so treat them as untrusted input and keep write-tool confirmation enabled in the client. This token exchange is a local demo, not the OAuth flow a deployed MCP server needs.
