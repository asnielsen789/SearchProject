FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY SearchApp/SearchApp.csproj SearchApp/
RUN dotnet restore SearchApp/SearchApp.csproj

COPY SearchApp/ SearchApp/
RUN dotnet publish SearchApp/SearchApp.csproj -c Release -o /app/publish

FROM nginx:alpine AS runtime
COPY --from=build /app/publish/wwwroot /usr/share/nginx/html
EXPOSE 80
