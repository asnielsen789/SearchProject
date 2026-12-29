# SearchProject

A distributed search engine PoC built with .NET, Kubernetes, and Blazor WASM.

Built as coursework on top of a starter project by [oleeriksen](https://github.com/oleeriksen).

The system indexes text files into a PostgreSQL database via a 3-stage pipeline and exposes a search API behind an API gateway with Redis caching.

## Architecture

- **SearchApp** - Blazor WASM frontend
- **ApiGateway** - Single entry point, caches search results in Redis, forwards to SearchAPI
- **SearchAPI** - Queries PostgreSQL for search results (x-scaled with multiple replicas)
- **PostgreSQL** - 1 primary + 2 read replicas via Bitnami Helm chart (x-scaled)
- **Redis** - Result cache for ApiGateway
- **Indexer Pipeline** (y-scaled via RabbitMQ):
  - **Indexer.Discovery** - Walks the archive, publishes file paths (K8s Job)
  - **Indexer.Extraction** - Reads files, extracts words (K8s Deployment, 2 replicas)
  - **Indexer.Storage** - Stores documents and words in PostgreSQL (K8s Deployment)
- **RabbitMQ** - Message broker connecting pipeline stages
- **Prometheus + Grafana + Loki** - Monitoring, dashboards, and log aggregation

## Prerequisites

- [Docker Desktop](https://www.docker.com/products/docker-desktop)
- [Minikube](https://minikube.sigs.k8s.io/docs/start/)
- [Tilt](https://tilt.dev/)
- [Helm](https://helm.sh/)
- [k6](https://k6.io/) (for load testing)
- .NET 10 SDK

## Start the cluster

```bash
minikube start
tilt up
```

Tilt builds all images, deploys manifests, sets up port-forwards, and installs Prometheus + Grafana via Helm.

## Access services

| Service              | URL                                |
|----------------------|------------------------------------|
| SearchApp            | http://localhost:30090              |
| ApiGateway           | http://localhost:30080/api/search   |
| SearchAPI            | http://localhost:5080/api/search    |
| RabbitMQ Management  | http://localhost:15672              |
| Grafana              | http://localhost:3001               |
| Prometheus           | http://localhost:9090               |
| Postgres (primary)   | localhost:5433                      |
| Postgres (read)      | localhost:5434                      |

Grafana default credentials: `admin` / `prom-operator`
RabbitMQ default credentials: `guest` / `guest`

## Indexing data

The indexer is split into 3 independent applications connected via RabbitMQ:

1. **Indexer.Discovery** - scans the archive directory, publishes file paths to the `files.discovered` queue
2. **Indexer.Extraction** - consumes file paths, extracts unique words, publishes to the `files.extracted` queue
3. **Indexer.Storage** - consumes extracted data, stores documents, words, and occurrences in PostgreSQL

### 1. Mount the data archive

The archive must be accessible inside minikube. Keep this terminal open:

```bash
minikube mount ../seData/large://data/archive
```

### 2. Reset data (optional, if re-indexing)

```bash
kubectl exec postgres-postgresql-primary-0 -- env PGPASSWORD=qwer1234 psql -U postgres -d SearchDB -c "DROP TABLE IF EXISTS occ, document, word CASCADE;"
```

### 3. Start the pipeline

Extraction and Storage are already running via Tilt as long-running consumers. Trigger Discovery:

```bash
kubectl delete job indexer-discovery --ignore-not-found
kubectl apply -f SearchEnv/indexer-job.yaml
```

### 4. Monitor each stage

```bash
kubectl logs -f job/indexer-discovery
kubectl logs -f deploy/indexer-extraction
kubectl logs -f deploy/indexer-storage
```

Discovery will finish and exit while Extraction and Storage continue processing — this is the async decoupling in action.

Open Grafana at http://localhost:3001 to see the indexer latency panels update in real time.

### 5. Verify indexed data

```bash
kubectl exec postgres-postgresql-primary-0 -- env PGPASSWORD=qwer1234 psql -U postgres -d SearchDB -c "SELECT COUNT(*) FROM document;"
```

## Load testing

### k6

```bash
k6 run LoadTests/search-load-test.js
```

Runs a 2.5-minute test with steady load (10 VUs) followed by a spike (up to 50 VUs). Results show up in Grafana.

### Manual search request

```bash
curl -X POST http://localhost:30080/api/search \
  -H "Content-Type: application/json" \
  -d '{"query":["jensen"],"maxResults":10,"isCaseSensitive":false}'
```

## Monitoring

Grafana dashboard ("load metrics") is auto-provisioned and includes:

- **Search Latency** - p95/p99 response times
- **Zero Result Rate %** - percentage of searches returning no hits
- **DB Bottleneck %** - database time as percentage of total request time
- **Cache Hit Rate %** - Redis cache hit rate at the API gateway
- **Discovery Publish Latency** - time to queue each file
- **Extraction Per-File Latency** - time to extract words from each file
- **Storage Per-Document Latency** - time to store each document in Postgres

## Project structure

```
SearchProject/
  SearchAPI/              Search API (x-scaled, reads from Postgres replicas)
  SearchApp/              Blazor WASM frontend
  ApiGateway/             Entry point, result caching, metrics
  Shared/                 Shared models, RabbitMQ helpers, pipeline messages, metrics
  Indexer.Discovery/      Scans archive, publishes file paths (K8s Job)
  Indexer.Extraction/     Extracts words from files (K8s Deployment, 2 replicas)
  Indexer.Storage/        Stores documents in PostgreSQL (K8s Deployment)
  LoadTests/              k6 load tests
  SearchEnv/              Kubernetes manifests and Helm values
  SearchAPI.Tests/        Integration and unit tests
```
