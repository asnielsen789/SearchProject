FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Indexer.Storage/Indexer.Storage.csproj Indexer.Storage/
COPY Shared/Shared.csproj Shared/

RUN dotnet restore Indexer.Storage/Indexer.Storage.csproj

COPY . .

RUN dotnet publish Indexer.Storage/Indexer.Storage.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/runtime:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .

ENTRYPOINT ["dotnet", "Indexer.Storage.dll"]
