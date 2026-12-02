FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY Shared.Contracts/Shared.Contracts.csproj Shared.Contracts/
COPY Shared.Messaging/Shared.Messaging.csproj Shared.Messaging/
COPY Shared.Persistence/Shared.Persistence.csproj Shared.Persistence/
COPY Client.Web/Client.Web.csproj Client.Web/
RUN dotnet restore Client.Web/Client.Web.csproj

COPY Shared.Contracts/ Shared.Contracts/
COPY Shared.Messaging/ Shared.Messaging/
COPY Shared.Persistence/ Shared.Persistence/
COPY Client.Web/ Client.Web/
RUN dotnet publish Client.Web/Client.Web.csproj -c Release --no-restore -o /app/publish -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*
RUN mkdir -p /home/app/.aspnet/DataProtection-Keys && chown -R $APP_UID /home/app/.aspnet
COPY --from=build /app/publish .
USER $APP_UID
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "Client.Web.dll"]
