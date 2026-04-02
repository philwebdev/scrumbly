# Build Scrumbly.Api and dependencies (context: repository root = Scrumbly/)
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

COPY Scrumbly.Api/Scrumbly.Api.csproj Scrumbly.Api/
COPY Scrumbly.Infrastructure/Scrumbly.Infrastructure.csproj Scrumbly.Infrastructure/
COPY Scrumbly.Modules.Identity/Scrumbly.Modules.Identity.csproj Scrumbly.Modules.Identity/
COPY Scrumbly.Modules.PlanningPoker/Scrumbly.Modules.PlanningPoker.csproj Scrumbly.Modules.PlanningPoker/
COPY Scrumbly.Modules.Stories/Scrumbly.Modules.Stories.csproj Scrumbly.Modules.Stories/
COPY Scrumbly.Modules.Teams/Scrumbly.Modules.Teams.csproj Scrumbly.Modules.Teams/
COPY Scrumbly.Modules.Workspaces/Scrumbly.Modules.Workspaces.csproj Scrumbly.Modules.Workspaces/

RUN dotnet restore Scrumbly.Api/Scrumbly.Api.csproj

COPY Scrumbly.Api/ Scrumbly.Api/
COPY Scrumbly.Infrastructure/ Scrumbly.Infrastructure/
COPY Scrumbly.Modules.Identity/ Scrumbly.Modules.Identity/
COPY Scrumbly.Modules.PlanningPoker/ Scrumbly.Modules.PlanningPoker/
COPY Scrumbly.Modules.Stories/ Scrumbly.Modules.Stories/
COPY Scrumbly.Modules.Teams/ Scrumbly.Modules.Teams/
COPY Scrumbly.Modules.Workspaces/ Scrumbly.Modules.Workspaces/

WORKDIR /src/Scrumbly.Api
RUN dotnet publish -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Development

EXPOSE 8080
ENTRYPOINT ["dotnet", "Scrumbly.Api.dll"]
