# Cirrova Webhook Integration

Cirrova can deliver real-time event notifications to any HTTPS endpoint you control. Each webhook endpoint is configured per tenancy and can subscribe to one or more event types.

---

## Delivery

All webhook deliveries are `POST` requests with a JSON body and `Content-Type: application/json`.

### Request headers

| Header | Description |
|---|---|
| `X-Cirrova-Event-Id` | Unique identifier for this delivery attempt (UUID). Stable across retries of the same event. |
| `X-Cirrova-Event-Type` | The event type (e.g. `anomalyDetected`). Matches the `eventType` field in the body. |
| `X-Cirrova-Timestamp` | Unix timestamp (seconds) at the time of delivery. Used in signature verification. |
| `X-Cirrova-Signature` | HMAC-SHA256 signature of the payload (see [Signature verification](#signature-verification)). |

Any custom headers you configure on the endpoint are also included.

---

## Signature verification

Each request is signed using HMAC-SHA256. To verify a request is genuine:

1. Read `X-Cirrova-Timestamp` from the headers.
2. Concatenate the timestamp and raw request body with a `.` separator: `{timestamp}.{body}`
3. Compute `HMAC-SHA256` of that string using your signing key (UTF-8 encoded).
4. Hex-encode the result (lowercase).
5. Compare with the value in `X-Cirrova-Signature`, which is prefixed `sha256=`.

**Example (pseudocode)**

```
expected = "sha256=" + hex(HMAC-SHA256(signingKey, timestamp + "." + rawBody))
if expected != request.headers["X-Cirrova-Signature"]:
    reject request
```

> **Replay protection:** You should also reject requests where `X-Cirrova-Timestamp` differs from the current time by more than a few minutes.

Your signing key is shown in the Cirrova portal when you create or rotate a webhook endpoint. Keep it secret — it is the only way to verify payload authenticity.

---

## Retry schedule

If your endpoint does not return a `2xx` response, Cirrova will retry the delivery on the following schedule:

| Attempt | Delay after previous attempt |
|---|---|
| 2 | 60 seconds |
| 3 | 5 minutes |
| 4 | 15 minutes |
| 5 | 30 minutes |
| 6 | 60 minutes |
| 7 | 120 minutes |

After 7 total attempts with no success the delivery is permanently marked as failed and will not be retried. To avoid duplicate processing, your endpoint should respond `2xx` as quickly as possible and handle any work asynchronously.

---

## Payload structure

All events share a common envelope:

```json
{
  "eventType":  "<string>",
  "eventId":    "<uuid>",
  "occurredAt": "<ISO 8601 datetime>",
  "tenancyId":  "<uuid>",
  "data": { ... }
}
```

| Field | Type | Description |
|---|---|---|
| `eventType` | string | Identifies the event (see event types below). |
| `eventId` | string (UUID) | Unique identifier for this event. Stable across retry attempts. |
| `occurredAt` | string (ISO 8601) | UTC timestamp when the event was raised. |
| `tenancyId` | string (UUID) | The tenancy this event relates to. |
| `data` | object | Event-specific payload (see below). |

---

## Event types

### `anomalyDetected`

Fired when a new cost anomaly is detected for a resource.

```json
{
  "eventType":  "anomalyDetected",
  "eventId":    "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "occurredAt": "2026-04-29T10:23:00.000Z",
  "tenancyId":  "a1b2c3d4-...",
  "data": {
    "anomalyId":             "7c9e6679-...",
    "resourceName":          "my-storage-account",
    "resourceType":          "Storage account",
    "resourceGroup":         "my-resource-group",
    "subscriptionName":      "Production",
    "severity":              "High",
    "baselineDailyAverage":  12.50,
    "anomalyDailyAverage":   47.30,
    "currency":              "USD",
    "detail":                "Daily cost increased from 12.50 to 47.30 USD (278% increase over the 21-day baseline average).",
    "detectedAt":            "2026-04-29T10:23:00.000Z"
  }
}
```

| Field | Type | Description |
|---|---|---|
| `anomalyId` | string (UUID) | Unique identifier for the anomaly record. |
| `resourceName` | string | Display name of the affected resource. |
| `resourceType` | string | Human-readable resource type. |
| `resourceGroup` | string | Azure resource group containing the resource. |
| `subscriptionName` | string | Name of the Azure subscription. |
| `severity` | string | `Low`, `Medium`, or `High`. |
| `baselineDailyAverage` | number | Average daily cost over the baseline window (21 days). |
| `anomalyDailyAverage` | number | Average daily cost over the anomaly detection window (7 days). |
| `currency` | string | ISO 4217 currency code (e.g. `USD`, `AUD`). |
| `detail` | string | Human-readable description of the anomaly. |
| `detectedAt` | string (ISO 8601) | UTC timestamp when the anomaly was first detected. |

---

### `anomalyResolved`

Fired when a previously detected anomaly resolves — i.e. the resource's costs return to within normal bounds.

```json
{
  "eventType":  "anomalyResolved",
  "eventId":    "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "occurredAt": "2026-04-29T10:23:00.000Z",
  "tenancyId":  "a1b2c3d4-...",
  "data": {
    "anomalyId":        "7c9e6679-...",
    "resourceName":     "my-storage-account",
    "resourceType":     "Storage account",
    "resourceGroup":    "my-resource-group",
    "subscriptionName": "Production",
    "severity":         "High",
    "resolvedAt":       "2026-04-29T10:23:00.000Z"
  }
}
```

| Field | Type | Description |
|---|---|---|
| `anomalyId` | string (UUID) | Identifier of the anomaly that has resolved. Matches the `anomalyId` from the original `anomalyDetected` event. |
| `resourceName` | string | Display name of the resource. |
| `resourceType` | string | Human-readable resource type. |
| `resourceGroup` | string | Azure resource group. |
| `subscriptionName` | string | Name of the Azure subscription. |
| `severity` | string | Severity of the anomaly at resolution time. |
| `resolvedAt` | string (ISO 8601) | UTC timestamp when the anomaly was resolved. |

---

### `budgetBreached`

Fired when a budget crosses a configured alert threshold.

```json
{
  "eventType":  "budgetBreached",
  "eventId":    "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "occurredAt": "2026-04-29T10:23:00.000Z",
  "tenancyId":  "a1b2c3d4-...",
  "data": {
    "budgetId":     "9b1deb4d-...",
    "budgetName":   "Production monthly budget",
    "scope":        "Tenancy",
    "threshold":    80,
    "currentSpend": 823.45,
    "budgetAmount": 1000.00,
    "currency":     "USD",
    "period":       "Monthly"
  }
}
```

| Field | Type | Description |
|---|---|---|
| `budgetId` | string (UUID) | Unique identifier for the budget. |
| `budgetName` | string | Display name of the budget. |
| `scope` | string | `Tenancy`, `Subscription`, `ResourceGroup`, or `TagCollection`. |
| `threshold` | number | The percentage threshold that was crossed (e.g. `80` for 80%). |
| `currentSpend` | number | Current spend in the billing period at the time of the alert. |
| `budgetAmount` | number | Total budget amount. |
| `currency` | string | ISO 4217 currency code. |
| `period` | string | `Monthly`, `Quarterly`, or `Annual`. |

> Each threshold is fired at most once per billing period. If a budget has thresholds at 50%, 80%, and 100%, you will receive up to three `budgetBreached` events per period.

---

### `snapshotFailed`

Fired when a data collection run fails during post-processing.

```json
{
  "eventType":  "snapshotFailed",
  "eventId":    "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "occurredAt": "2026-04-29T10:23:00.000Z",
  "tenancyId":  "a1b2c3d4-...",
  "data": {
    "runId":        "d290f1ee-...",
    "errorMessage": "Post-processing exceeded the 30-minute timeout and was cancelled."
  }
}
```

| Field | Type | Description |
|---|---|---|
| `runId` | string (UUID) | Identifier of the failed collection run. |
| `errorMessage` | string | Description of the failure. |

---

### `test`

Sent when you click **Send test** in the portal. Use this to verify your endpoint is reachable and your signature verification logic is correct.

```json
{
  "eventType":  "test",
  "eventId":    "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "occurredAt": "2026-04-29T10:23:00.000Z",
  "tenancyId":  "a1b2c3d4-...",
  "tenancyName": "My Tenancy",
  "data": {
    "message": "This is a test webhook from Cirrova."
  }
}
```

> Test deliveries are not retried on failure.

---

## Responding to webhooks

Your endpoint must return an HTTP `2xx` status code to acknowledge receipt. Any other status code is treated as a failure and triggers the retry schedule. The response body is ignored.

Cirrova enforces a **30-second timeout** per delivery attempt. If your endpoint does not respond within 30 seconds the attempt is treated as a failure.

---

## IP allowlisting

If your endpoint is behind a firewall, contact your Cirrova administrator for the IP ranges used by the webhook delivery service.
