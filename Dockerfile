# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY SapaBisnis.sln ./
COPY src/SapaBisnis.Domain/SapaBisnis.Domain.csproj src/SapaBisnis.Domain/
COPY src/SapaBisnis.Application/SapaBisnis.Application.csproj src/SapaBisnis.Application/
COPY src/SapaBisnis.Infrastructure/SapaBisnis.Infrastructure.csproj src/SapaBisnis.Infrastructure/
COPY src/SapaBisnis.Api/SapaBisnis.Api.csproj src/SapaBisnis.Api/
RUN dotnet restore
COPY . .
WORKDIR /src/src/SapaBisnis.Api
RUN dotnet publish -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build --chown=app:app /app/publish .
RUN mkdir -p logs && chown app:app logs
USER app
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "SapaBisnis.Api.dll"]
