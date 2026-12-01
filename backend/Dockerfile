# Alvos de desenvolvimento: fonte, migrador. Alvos de produção (publicados no GHCR pelo deploy.yml): api, migrator.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS fonte
WORKDIR /src
COPY . .
RUN dotnet tool restore && dotnet restore Clinica.slnx

# Aplica as migrations com o papel dono do banco (a API nunca aplica migrations ao iniciar).
FROM fonte AS migrador
ENTRYPOINT ["dotnet", "ef", "database", "update", "--project", "src/Clinica.Infrastructure"]

FROM fonte AS publicacao
RUN dotnet publish src/Clinica.Api/Clinica.Api.csproj -c Release -o /app --no-restore

# Migrations bundle (DT-36): executável autocontido que aplica as migrations com a connection string recebida na execução.
FROM fonte AS bundle
RUN dotnet ef migrations bundle --self-contained -r linux-x64     --project src/Clinica.Infrastructure --startup-project src/Clinica.Api -o /efbundle

FROM mcr.microsoft.com/dotnet/runtime-deps:10.0 AS migrator
WORKDIR /app
COPY --from=bundle /efbundle .
USER app
ENTRYPOINT ["./efbundle"]

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS api
WORKDIR /app
COPY --from=publicacao /app .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
# Usuário não-root da imagem aspnet; a porta 8080 não exige privilégio.
USER app
ENTRYPOINT ["dotnet", "Clinica.Api.dll"]
