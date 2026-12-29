FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Indexer.Extraction/Indexer.Extraction.csproj Indexer.Extraction/
COPY Shared/Shared.csproj Shared/

RUN dotnet restore Indexer.Extraction/Indexer.Extraction.csproj

COPY . .

RUN dotnet publish Indexer.Extraction/Indexer.Extraction.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/runtime:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .

ENTRYPOINT ["dotnet", "Indexer.Extraction.dll"]
