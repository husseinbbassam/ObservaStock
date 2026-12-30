# ObservaStock

[![CI](https://github.com/husseinbbassam/ObservaStock/actions/workflows/ci.yml/badge.svg)](https://github.com/husseinbbassam/ObservaStock/actions/workflows/ci.yml)

A small example of observability in .NET 10. Two services simulate stock trades and send their traces, metrics and logs
through OpenTelemetry. You can follow one request across both services in Jaeger and see the numbers in Grafana.

The trading part is only there to produce telemetry. Prices are invented, and trades are not stored.

```
 POST /api/trades
       │
┌──────▼──────┐   HTTP   ┌──────────────┐
│ TradingApi  ├─────────►│ PriceService │
│ port 5000   │          │ port 5001    │
└──────┬──────┘          └──────┬───────┘
       └────────── OTLP ────────┘
                    │
        ┌───────────▼────────────┐
        │ OpenTelemetry Collector│──► logs: collector output
        └─────┬────────────┬─────┘
           traces       metrics
              │            │
          ┌───▼────┐  ┌────▼───────┐   ┌─────────┐
          │ Jaeger │  │ Prometheus ├──►│ Grafana │
          └────────┘  └────────────┘   └─────────┘
```

## Run it

You need the .NET 10 SDK and Docker.

```bash
# 1. Collector, Jaeger, Prometheus and Grafana
docker compose -f infrastructure/docker-compose.yml up -d

# 2. Each service in its own terminal
dotnet run --project src/ObservaStock.PriceService
dotnet run --project src/ObservaStock.TradingApi

# 3. Place a trade
curl -X POST http://localhost:5000/api/trades \
  -H "Content-Type: application/json" \
  -d '{"symbol": "AAPL", "action": "Buy", "quantity": 10}'
```

| What | Where |
|---|---|
| Grafana, with the ObservaStock dashboard already loaded | http://localhost:3000 (admin / admin) |
| Jaeger: choose `ObservaStock.TradingApi`, then "Find Traces" | http://localhost:16686 |
| Prometheus | http://localhost:9090 |
| Health dashboard of the trading API | http://localhost:5000/health-ui |
| Logs | `docker compose -f infrastructure/docker-compose.yml logs otel-collector` |

The charts need about a minute of traffic. The price service waits 50 to 500 ms before it answers, so that the latency
chart has something to show. Stop the price service to see its health check drop to 0 and trades return 503.

Known symbols: AAPL, AMZN, GOOGL, MSFT, NVDA and TSLA. Unknown symbols return 404, invalid trades return 400.

Stop everything with `docker compose -f infrastructure/docker-compose.yml down -v`.

## Metrics of this project

ASP.NET Core, HttpClient, runtime and process metrics are collected as well.

| Name in Prometheus | Type | Labels |
|---|---|---|
| `observastock_trades_placed_total` | Counter | `symbol`, `action` |
| `observastock_trade_value_USD` | Histogram | `symbol`, `action` |
| `observastock_http_request_payload_size_bytes` | Histogram | `http_method`, `http_route` |
| `observastock_health_status` | Gauge: 1 healthy, 0 unhealthy, -1 degraded | `check_name` |

Two details that are easy to get wrong, and were wrong here at first:

- **Status is a value, not a label.** With a `status` label, a failed check exported `Healthy = 1` and `Unhealthy = 0`
  at the same time, because the old series never goes away.
- **Labels have a limited set of values.** The request size uses the route template instead of the path, and symbols come
  from a fixed list. Otherwise any caller could create an unlimited number of series.

## Tests

```bash
dotnet test
```

The tests run both services in memory and need neither Docker nor a network. They cover trade validation, an unavailable
price service, the metrics above and the health dashboard. The dashboard queries and the Docker setup are not covered by
automated tests; they were checked by hand.

## Limits

- Logs carry trace IDs, but there is no log store such as Loki. They are only printed by the collector.
- There is no sampling: every request is traced.
- There are no alerts.
- The services have no authentication. The Docker ports are only open on your own machine, and Grafana uses the default
  password. This is a setup for learning, not for production.
- The Docker images are pinned to versions from early 2024.

## License

[MIT](LICENSE)
