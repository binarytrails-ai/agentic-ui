# Build context is the repository root (azure.yaml: docker.context ../..), so shared
# build settings (global.json, Directory.*.props), Contracts and ServiceDefaults are available.
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

# Restore first so the package layer is cached until a project file changes.
COPY ["global.json", "Directory.Build.props", "Directory.Packages.props", "./"]
COPY ["src/AgenticUiDemo.Contracts/AgenticUiDemo.Contracts.csproj", "src/AgenticUiDemo.Contracts/"]
COPY ["src/AgenticUiDemo.ServiceDefaults/AgenticUiDemo.ServiceDefaults.csproj", "src/AgenticUiDemo.ServiceDefaults/"]
COPY ["src/AgenticUiDemo.SupportDeskService/AgenticUiDemo.SupportDeskService.csproj", "src/AgenticUiDemo.SupportDeskService/"]
RUN dotnet restore "src/AgenticUiDemo.SupportDeskService/AgenticUiDemo.SupportDeskService.csproj"

COPY ["src/AgenticUiDemo.Contracts/", "src/AgenticUiDemo.Contracts/"]
COPY ["src/AgenticUiDemo.ServiceDefaults/", "src/AgenticUiDemo.ServiceDefaults/"]
COPY ["src/AgenticUiDemo.SupportDeskService/", "src/AgenticUiDemo.SupportDeskService/"]
RUN dotnet publish "src/AgenticUiDemo.SupportDeskService/AgenticUiDemo.SupportDeskService.csproj" -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS runtime
WORKDIR /app
# The .NET image listens on ASPNETCORE_HTTP_PORTS=8080 by default; Container Apps ingress targets it.
EXPOSE 8080
USER $APP_UID
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "AgenticUiDemo.SupportDeskService.dll"]
