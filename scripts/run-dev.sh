#!/usr/bin/env bash
# Starts SQL Server (Docker), the API (http://localhost:5063) and the Agent (http://localhost:5080).
# Secrets come from .env and are passed as environment variables, never written to appsettings.
set -euo pipefail
cd "$(dirname "$0")/.."
[ -f .env ] || { echo "Copy .env.example to .env and set the values first."; exit 1; }
set -a; source .env; set +a

export PATH="$HOME/.dotnet:$HOME/.docker/bin:$PATH"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1

docker compose up -d sql

# API
export ConnectionStrings__Events="Server=localhost,1433;Database=FieldEvents;User Id=sa;Password=$SQL_SA_PASSWORD;TrustServerCertificate=True"
export Jwt__SigningKey="$JWT_SIGNING_KEY"
export Agents__0__Id=agent-1 Agents__0__Secret="$AGENT_SECRET"
export SeedUsers__0__UserName=dispatcher SeedUsers__0__Password="$DISPATCHER_PASSWORD" SeedUsers__0__Role=Dispatcher
export SeedUsers__1__UserName=technician SeedUsers__1__Password="$TECHNICIAN_PASSWORD" SeedUsers__1__Role=Technician

# Agent, with one demo source
export Agent__AgentId=agent-1 Agent__Secret="$AGENT_SECRET" Agent__ServerUrl=http://localhost:5063/
export Agent__Sources__0__Id=sensor-12 Agent__Sources__0__Type=Sensor Agent__Sources__0__Secret="$SOURCE_SECRET"

# SQL Server takes a while on its first start, and the API does not retry: wait until it answers a query.
until docker compose exec -T sql /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -P "$SQL_SA_PASSWORD" -Q "SELECT 1" >/dev/null 2>&1; do sleep 2; done

dotnet run --project src/FieldEvents.Api --no-launch-profile --urls http://localhost:5063 &
dotnet run --project src/FieldEvents.Agent --no-launch-profile --urls http://localhost:5080 &
trap 'kill 0' EXIT
echo "API on :5063, Agent on :5080. Start the client with: cd client && npm start"
wait
