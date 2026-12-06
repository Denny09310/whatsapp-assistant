# Raspberry Pi deployment

This Compose stack builds the assistant image locally as
`whatsapp-assistant-api:local`; it does not push the image to a registry.
The assistant and llama.cpp services target `linux/arm64`.

1. Copy `.env.example` to `.env` and set `Waha__WebhookSecret` to a strong
   secret. If WAHA API key authentication is enabled, set `Waha__ApiKey` too.
   The same secret must be configured on the WAHA session as the
   `X-Webhook-Secret` custom header.
2. Configure the WAHA session webhook URL as
   `http://assistant-api:8080/webhooks/waha` and subscribe to the `message`
   event.
3. Ensure SearXNG's JSON search format is enabled in its configuration.
4. From the repository root, build and start the stack:

   ```sh
   docker compose -f deploy/compose.yaml build assistant-api
   docker compose -f deploy/compose.yaml up -d
   ```

`docker compose build` creates the tagged image in the local Docker engine.
There is no `docker compose push` step. The llama.cpp model is downloaded on
first start and cached in the `llama_models` volume. The 16K context and Q8_0
quantization are configured for the Raspberry Pi deployment.

The llama.cpp server is started with `--jinja`, which is required for LFM3's
XML-style tool calls to be parsed as OpenAI-compatible function calls. If you
run the local development model separately, start its server with `--jinja` as
well (and `--reasoning off` for LFM3-Omni). For example:

```sh
llama serve -hf LiquidAI/LFM3-Omni-2B-GGUF:Q4_K_M --reasoning off --jinja --port 9931
```

Tasks and one-time reminders are stored in the existing Valkey service, so they
survive assistant API restarts. Reminder times default to UTC. To interpret
times in another zone, set `TaskReminder__TimeZoneId` in the Compose
environment (for example, in the `.env` file used by Compose):

```dotenv
TaskReminder__TimeZoneId=Europe/Rome
```

Use a time-zone ID supported by the .NET runtime. Daylight-saving times that
are skipped or occur twice are rejected so a reminder is never silently
scheduled for an unintended instant.

WAHA, SearXNG, and the assistant API are published on randomly assigned host
ports, so they won't require specific ports on the Raspberry Pi. Find the
assigned ports with:

```sh
docker compose -f deploy/compose.yaml port waha 3000
docker compose -f deploy/compose.yaml port searxng 8080
docker compose -f deploy/compose.yaml port assistant-api 8080
```

The assistant API's liveness and readiness endpoints are available at
`/health/live` and `/health/ready` on its assigned host port. Internal
service-to-service URLs continue to use their fixed container ports.
