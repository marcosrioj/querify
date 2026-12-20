# Local subdomains

Use the optional Nginx proxy for HTTPS and same-origin Portal requests. It forwards to the same loopback ports used by native and containerized applications. Start the [backend](../../backend/tools/local-development.md) and [Portal](portal-runtime.md) separately.

## Prerequisites

- Docker Compose v2 and host networking enabled for Linux containers. Enable host networking in Docker Desktop when applicable.
- Local ports 80 and 443 available on `127.0.0.1`.
- Permission to update the system hosts file. The Bash helper uses `sudo` for that write when needed. On Windows run PowerShell as Administrator.
- OpenSSL with `req -addext` support for certificate generation, or an existing local key and certificate for every name in `devops/local/simulatedev/hosts`.

## Configuration

Set the following browser settings before starting Vite.

```dotenv
VITE_PORTAL_TENANT_API_URL=https://dev.portal.querify.net
VITE_PORTAL_QNA_API_URL=https://dev.portal.querify.net
VITE_PORTAL_SYSTEM_S3_URL=https://dev.portal.querify.net/s3
```

Set `Integrations__PortalOrigin=https://dev.portal.querify.net` on the server. Register the same origin and the `/login` callback and logout URLs in Auth0. Register the [Gmail callback](../../integrations/gmail-openai.md) separately when testing that integration. The proxy is accessible only on this computer.

## Start and stop

Run the appropriate helper at the repository root. Replace `up` with `down` when finished.

```bash
./devops/local/simulatedev/subdomains.sh up
```

```powershell
.\devops\local\simulatedev\subdomains.ps1 up
```

The helper manages the marked Querify block in the hosts file and saves a copy before editing under `devops/local/simulatedev/runtime/hosts-backups`. It stops on malformed markers. It manages only the `querify-proxy` Compose project.

The first run generates a one-year self-signed certificate and private key in `devops/local/simulatedev/runtime/certs/local.crt` and `local.key`. Trust the certificate locally after checking it, or supply a locally trusted pair at these paths. Keep the private key local. To renew, move both files out of that directory and run `up` again. The runtime directory is excluded from Git.

## Routing

Open `https://dev.portal.querify.net`. HTTP requests to this name redirect to HTTPS.

| Portal path | Upstream | Port override |
|---|---|---|
| `/api/integrations/mail/push/` | Tenant Public API on 5004 | `TENANT_PUBLIC_PORT` |
| `/api/tenant/`, `/api/user/`, `/api/planning/` and other `/api/integrations/` paths | Tenant Portal API on 5002 | `TENANT_PORTAL_PORT` |
| `/api/qna/`, including the SignalR hub | QnA Portal API on 5010 | `QNA_PORTAL_PORT` |
| `/s3/` | MinIO on 5900 | `MINIO_PORT` |
| Other paths | Vite on 5500 | `PORTAL_APP_PORT` |

The proxy preserves the Gmail push route and the Google bearer token. Local DNS and the self-signed certificate work only on your machine. For [live Pub/Sub](../../integrations/gmail-openai.md#enable-incoming-mail), route a publicly reachable HTTPS address to Tenant Public.

The S3 proxy strips the prefix and sends the signed host `localhost:5900`. Keep the port aligned with the public endpoint used for presigning.

The following names expose the API roots separately over HTTP and HTTPS.

| Name | Default port | Override |
|---|---|---|
| `dev.tenant.backoffice.querify.net` | 5000 | `TENANT_BACKOFFICE_PORT` |
| `dev.tenant.portal.querify.net` | 5002 | `TENANT_PORTAL_PORT` |
| `dev.tenant.public.querify.net` | 5004 | `TENANT_PUBLIC_PORT` |
| `dev.qna.portal.querify.net` | 5010 | `QNA_PORTAL_PORT` |
| `dev.qna.public.querify.net` | 5020 | `QNA_PUBLIC_PORT` |

Override variables change the proxy destination. Match them to the ports on which the corresponding services listen and run `up` again.
