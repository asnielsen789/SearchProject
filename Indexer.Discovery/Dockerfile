FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Indexer.Discovery/Indexer.Discovery.csproj Indexer.Discovery/
COPY Shared/Shared.csproj Shared/

RUN dotnet restore Indexer.Discovery/Indexer.Discovery.csproj

COPY . .

RUN dotnet publish Indexer.Discovery/Indexer.Discovery.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/runtime:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .

ENTRYPOINT ["dotnet", "Indexer.Discovery.dll"]
