# Only allow running against minikube to avoid accidental deploys
allow_k8s_contexts('minikube')

# --- Build images ---
# Context is the SearchProject root so Dockerfiles can reach Shared/
docker_build('searchapi:local',     '.', dockerfile='SearchAPI/Dockerfile')
docker_build('apigateway:local',    '.', dockerfile='ApiGateway/Dockerfile')
docker_build('searchapp:local',     '.', dockerfile='SearchApp/Dockerfile')
docker_build('indexer-discovery:local',  '.', dockerfile='Indexer.Discovery/Dockerfile')
docker_build('indexer-extraction:local', '.', dockerfile='Indexer.Extraction/Dockerfile')
docker_build('indexer-storage:local',    '.', dockerfile='Indexer.Storage/Dockerfile')

# --- Apply manifests ---
k8s_yaml([
    'SearchEnv/archive-pvc.yaml',
    'SearchEnv/redis.yaml',
    'SearchEnv/rabbitmq.yaml',
    'SearchEnv/searchapi.yaml',
    'SearchEnv/apigateway.yaml',
    'SearchEnv/searchapp.yaml',
    'SearchEnv/indexer-monitors.yaml',
])

# --- PostgreSQL via Bitnami Helm chart (1 primary + 2 read replicas) ---
local_resource(
    'postgres',
    cmd='helm repo add bitnami https://charts.bitnami.com/bitnami && helm repo update && helm upgrade --install postgres bitnami/postgresql --values SearchEnv/postgres-values.yaml',
    deps=['SearchEnv/postgres-values.yaml'],
)

# --- Port forwards ---
local_resource('postgres-primary-forward', serve_cmd='kubectl port-forward svc/postgres-postgresql-primary 5433:5432', resource_deps=['postgres'])
local_resource('postgres-read-forward', serve_cmd='kubectl port-forward svc/postgres-postgresql-read 5434:5432', resource_deps=['postgres'])
k8s_resource('rabbitmq',     port_forwards='15672:15672')
k8s_resource('searchapi',    port_forwards='5080:8080')
k8s_resource('apigateway',   port_forwards='30080:8080')
k8s_resource('searchapp',    port_forwards='30090:80')

# --- Loki + Grafana via Helm ---
local_resource(
    'loki-stack',
    cmd='helm upgrade --install --values SearchEnv/loki-values.yaml loki grafana/loki-stack -n monitoring --create-namespace',
    deps=['SearchEnv/loki-values.yaml'],
)

# --- Grafana dashboard ConfigMap ---
# Provisioned via the Grafana sidecar — survives pod restarts
local_resource(
    'grafana-dashboards',
    cmd='kubectl create namespace monitoring --dry-run=client -o yaml | kubectl apply -f - && kubectl create configmap grafana-dashboards --from-file=search-api.json=SearchEnv/grafana-dashboard.json -n monitoring --dry-run=client -o yaml | kubectl apply -f - && kubectl label configmap grafana-dashboards grafana_dashboard=1 -n monitoring --overwrite',
    deps=['SearchEnv/grafana-dashboard.json'],
)

# --- Prometheus + Alertmanager + Grafana via Helm ---
# Loki is added as an additional datasource in prometheus-values.yaml
local_resource(
    'prometheus',
    cmd='helm repo add prometheus-community https://prometheus-community.github.io/helm-charts && helm repo update && helm upgrade --install --values SearchEnv/prometheus-values.yaml prometheus prometheus-community/kube-prometheus-stack -n monitoring --create-namespace',
    deps=['SearchEnv/prometheus-values.yaml'],
    resource_deps=['grafana-dashboards'],
)

local_resource(
    'prometheus-forward',
    serve_cmd='kubectl port-forward svc/prometheus-kube-prometheus-prometheus 9090:9090 -n monitoring',
    resource_deps=['prometheus'],
)

local_resource(
    'grafana-forward',
    serve_cmd='kubectl port-forward svc/prometheus-grafana 3001:80 -n monitoring',
    resource_deps=['prometheus'],
)
