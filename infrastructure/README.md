# Infrastructure

`docker-compose.yml` starts the four tools that receive and show the telemetry. The [main README](../README.md) explains
how to run the whole example.

| File | Purpose |
|---|---|
| `otel-collector-config.yaml` | Receives everything on port 4317 (gRPC) or 4318 (HTTP). Sends traces to Jaeger, offers metrics to Prometheus on port 8889, and prints logs. |
| `prometheus.yml` | Reads the metrics from the collector every 15 seconds. |
| `grafana/provisioning` | Adds the data sources and the dashboard when Grafana starts. |

## If something is missing

- **No traces or metrics:** check that the collector runs (`docker compose ps`) and read its output
  (`docker compose logs otel-collector`).
- **No metrics in Grafana:** http://localhost:8889/metrics shows what the collector offers, and
  http://localhost:9090/targets shows whether Prometheus can read it.
- **A service runs on another machine or in a container:** set `OpenTelemetry__OtlpEndpoint` to the collector's address.
