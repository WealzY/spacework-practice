FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["СпейсВорк/SpaceWork.csproj", "СпейсВорк/"]
COPY ["СпейсВорк/Core/SpaceWork.Core.csproj", "СпейсВорк/Core/"]
RUN dotnet restore "СпейсВорк/SpaceWork.csproj"

COPY ["База данных/", "База данных/"]
COPY ["СпейсВорк/", "СпейсВорк/"]
RUN dotnet publish "СпейсВорк/SpaceWork.csproj" -c Release --no-restore -o /publish -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /publish/ ./
RUN mkdir -p /app/data && chown app:app /app/data
ENV ASPNETCORE_HTTP_PORTS=8080
ENV SPACEWORK_DB=/app/data/spacework.db
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "SpaceWork.dll"]
