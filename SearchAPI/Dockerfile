FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy only project files first (better layer caching)
COPY SearchAPI/SearchAPI.csproj SearchAPI/
COPY Shared/Shared.csproj Shared/

# Restore (now it can see both projects)
RUN dotnet restore SearchAPI/SearchAPI.csproj

# Copy everything else
COPY . .

# Publish
RUN dotnet publish SearchAPI/SearchAPI.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "SearchAPI.dll"]