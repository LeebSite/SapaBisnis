# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props global.json ./
COPY src/SapaBisnis.Domain/SapaBisnis.Domain.csproj src/SapaBisnis.Domain/
COPY src/SapaBisnis.Application/SapaBisnis.Application.csproj src/SapaBisnis.Application/
COPY src/SapaBisnis.Infrastructure/SapaBisnis.Infrastructure.csproj src/SapaBisnis.Infrastructure/
COPY src/SapaBisnis.Api/SapaBisnis.Api.csproj src/SapaBisnis.Api/
# Restore hanya project Api (beserta dependensinya), bukan solution:
# project tests tidak ikut disalin ke image sehingga restore solution
# gagal MSB3202. Directory.Build.props wajib ikut karena
# TargetFramework hanya didefinisikan di sana.
RUN dotnet restore src/SapaBisnis.Api/SapaBisnis.Api.csproj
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
