# Сборка образа для Render. Собирать из корня репозитория:
#   docker build -f src/BarberPro.Admin/Dockerfile -t barberpro-admin .

# 1) сборка на полном SDK
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# сначала только файлы проектов: пока они не менялись, Docker берёт restore из кэша
COPY src/BarberPro.Shared/BarberPro.Shared.csproj src/BarberPro.Shared/
COPY src/BarberPro.Admin/BarberPro.Admin.csproj src/BarberPro.Admin/
RUN dotnet restore src/BarberPro.Admin/BarberPro.Admin.csproj

COPY src/BarberPro.Shared/ src/BarberPro.Shared/
COPY src/BarberPro.Admin/ src/BarberPro.Admin/
RUN dotnet publish src/BarberPro.Admin/BarberPro.Admin.csproj -c Release -o /app --no-restore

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
ENTRYPOINT ["dotnet", "BarberPro.Admin.dll"]
