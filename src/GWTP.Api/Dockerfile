FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["src/GWTP.Api/GWTP.Api.csproj", "src/GWTP.Api/"]
COPY ["Directory.Packages.props", "."]
RUN dotnet restore "src/GWTP.Api/GWTP.Api.csproj"
COPY . .
WORKDIR "/src/src/GWTP.Api"
RUN dotnet build "GWTP.Api.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "GWTP.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
RUN mkdir -p /app/logs
ENTRYPOINT ["dotnet", "GWTP.Api.dll"]
