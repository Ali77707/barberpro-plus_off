# Сборка образа для Render. Собирать из корня репозитория:
#   docker build -f src/BarberPro.Stats/Dockerfile -t barberpro-stats .

# 1) сборка на полном SDK
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# сначала только файлы проектов: пока они не менялись, Docker берёт restore из кэша
COPY src/BarberPro.Shared/BarberPro.Shared.csproj src/BarberPro.Shared/
COPY src/BarberPro.Stats/BarberPro.Stats.csproj src/BarberPro.Stats/
RUN dotnet restore src/BarberPro.Stats/BarberPro.Stats.csproj

COPY src/BarberPro.Shared/ src/BarberPro.Shared/
COPY src/BarberPro.Stats/ src/BarberPro.Stats/
RUN dotnet publish src/BarberPro.Stats/BarberPro.Stats.csproj -c Release -o /app --no-restore

# 2) запуск на лёгком образе без SDK
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .

ENV ASPNETCORE_ENVIRONMENT=Production
# порт задаёт Render через PORT (его читает Program.cs), 8080 — для запуска у себя
ENV PORT=8080
EXPOSE 8080

# не root: в образе .NET уже есть пользователь app
USER $APP_UID
ENTRYPOINT ["dotnet", "BarberPro.Stats.dll"]
