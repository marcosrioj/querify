# Querify workers

Querify runs two background hosts. Neither exposes an HTTP listener. Each hosted service or consumer calls a feature service that opens telemetry spans and dispatches MediatR commands. The handlers own state changes and retry decisions.

| Host | Trigger | Data boundary |
|---|---|---|
| `Querify.Tenant.Worker.Api` | Enabled Stripe and Planning email queues | `TenantDbContext` |
| `Querify.QnA.Worker.Api` | RabbitMQ source upload completion and scheduled pending upload expiry | Tenant routes and a tenant-scoped `QnADbContext` |

## Tenant worker

The host runs only enabled processors. Both switches default to false for native execution. With both disabled, the process exits before polling. The host has no request-bound tenant. It uses explicit owner IDs from the persisted business records.

| Environment variable | Purpose |
|---|---|
| `TenantWorker__BillingWebhookInbox__Enabled` | Process Stripe billing events |
| `TenantWorker__EmailOutbox__PlanningRemindersEnabled` | Deliver Planning event reminders |
| `SystemEmail__FromAddress` and `SystemEmail__FromName` | Single sender identity for Querify system notifications |
| `SystemEmail__Host` and `SystemEmail__Port` | System SMTP relay address |
| `SystemEmail__Username` and `SystemEmail__Password` | Supply both through the worker's secret store when the relay requires authentication |
| `SystemEmail__EnableSsl` | Use `true` for STARTTLS on remote or authenticated connections |

Each queue supports `BatchSize`, `PollingIntervalSeconds`, `LeaseDurationSeconds`, `FailureBackoffSeconds` and `MaxRetryCount`. Defaults are 25 items, 30 seconds between idle polls, a 120-second lease, a 60-second retry delay and a `MaxRetryCount` of 10 for handled transient failures.

### Stripe

The Tenant Public API validates the webhook signature using `TenantPublic__Billing__Stripe__WebhookSecret` and deduplicates the provider event ID before enqueueing. The worker checks the recorded verification result and matches the payload ID and type against the inbox row. It handles checkout completion, subscription creation, updates and deletion, paid invoices and failed invoice payments.

Existing Stripe customer, subscription, invoice and payment bindings must agree with each other and any tenant supplied in metadata. Conflicts fail before any billing mutation. After applying the event, the worker synchronizes that tenant's entitlements. The worker requires no Stripe API key or webhook secret.

### Planning reminders

Only the Tenant worker reads `SystemEmail`. The relay and sender belong to the Querify installation. Workspace administrators, user settings, integration copies and MCP calls cannot override them. Sending personal messages, replying, forwarding and managing drafts require the user's own Gmail grant. A missing or expired Gmail grant never triggers an SMTP send.

Planning queues a Querify notification for each saved event occurrence with a custom email reminder. The queue entry references the owning tenant membership and has a delivery deadline. Changes to the schedule update or cancel pending reminders. Dispatch accepts only the row ID, membership ID and lease token. The worker checks the lease, expiry, active membership, linked account and current email address immediately before delivery. Pending invitations, removed memberships, inactive tenants, changed addresses and expired reminders prevent delivery.

With reminders enabled, the worker validates the system sender and relay at startup. In Development, the unauthenticated local test sink on port 1025 accepts connections through `127.0.0.1`, `::1`, `localhost` or the Compose service `smtp`. A billing-only worker requires no SMTP settings. Gmail classification uses the [Integrations push workflow](../../integrations/gmail-openai.md) independently of this queue.

The Planning and Tenant databases commit separately. A failure between commits can leave a reminder inconsistent with the event. SMTP delivery is at least once. A crash after the server accepts a message and before the worker records completion can cause a duplicate. Retries reuse the message ID.

### Queue ownership and recovery

The two tables share the same optimistic claim and finalization logic in `ControlPlaneQueue`. A worker claims each due message immediately before dispatch. Interrupted processing becomes eligible again when its lease expires. A unique processing token prevents an earlier attempt from overwriting a newer claim or cancellation. Successful dispatch marks the item completed. Each claim increments `AttemptCount`. A handled transient failure schedules another retry only while the count is below `MaxRetryCount`. Lease recovery has no pre-claim limit, so repeated interruptions can push the count above that threshold. Terminal failures clear the lease and remain available for inspection.

## QnA worker

QnA Portal `upload-complete` publishes a completion event to RabbitMQ and returns 200 with the source ID. The broker event has a separate `EventId`. Verification is still pending at this point. The consumer scopes work to the event tenant. Verification checks the source ID, tenant-specific staging key, size and allowed content type. The worker calculates the digest and scans the same byte stream in a single object read. A matching ETag is required for the read and the subsequent copy. Unsafe files go to quarantine. Verified, failed and quarantined transitions publish a status change for the Portal.

In Development, `SourceUpload__ThreatScanningMode=Noop` skips malware detection. Outside Development, set `SourceUpload__ThreatScanningMode=ClamAV` and `SourceUpload__ClamAvSocketPath` to an absolute path to a reachable clamd Unix socket. Configure the daemon's stream size limit to accept the maximum upload size. A missing socket or invalid verdict fails the attempt and prevents promotion. The worker does not provision a scanner.

Pending upload expiry runs hourly by default. It processes active tenants with a QnA database route in separate service scopes. Use `QnAWorker__PendingSourceUploadExpiry__Enabled` and `QnAWorker__PendingSourceUploadExpiry__PollingIntervalSeconds` to control scheduling.

### Source-to-space generation

The QnA Portal service shared with MCP creates and executes the run synchronously. The HTTP endpoint still returns 202 with the run ID and a `Location` pointing to `/api/qna/source-generation/{runId}`. Read that resource for the result and any created space ID.

Drafts use the source locator and metadata without downloading the source. Generated text includes review instructions. Run list and detail queries return the stable `FailureReason` code `source_generation_failed` for every `Failed` run, including older rows. For all other statuses the field is null. The Portal localizes the message by status.

## Local execution

Initialize the databases with [Seed](../tools/seed-tool.md) first. The Compose `backend` profile includes the QnA worker. The separate `tenant-worker` profile enables billing by default. Use `BILLING_WEBHOOK_INBOX_ENABLED=false` for reminders only.

```bash
PLANNING_EMAIL_REMINDERS_ENABLED=true docker compose -f devops/local/docker/compose.yml --profile tenant-worker --profile smtp up -d --build
```

Inspect local email at [localhost:4590](http://localhost:4590). For native execution set the desired queue switches in the environment and run `dotnet run --project dotnet/Querify.Tenant.Worker.Api`.

Both workers register feature-specific activity sources. Configure `OpenTelemetry__Otlp__Endpoint` for native export or `OTEL_EXPORTER_OTLP_ENDPOINT` in Compose when a collector is available.

## Tests

```bash
dotnet test dotnet/Querify.Tenant.Worker.Test.IntegrationTests
dotnet test dotnet/Querify.QnA.Worker.Test.IntegrationTests
```

These tests use temporary databases and controlled transports. The ClamAV protocol tests use a temporary Unix socket with simulated scanner replies.
