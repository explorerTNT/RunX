# Хост RunX: панель администратора и, позже, остальные службы платформы.
# Образ только исполняющая среда: приложение собирается заранее скриптом
# scripts/publish-host.sh, поэтому на сервере не нужны исходники и SDK.
FROM mcr.microsoft.com/dotnet/aspnet:10.0

WORKDIR /app
COPY publish/ .

# Слушает во внутренней сети проекта runx. Наружу порт не публикуется:
# панель доступна только через обратный прокси по HTTPS.
ENV ASPNETCORE_URLS=http://0.0.0.0:5080

USER $APP_UID

EXPOSE 5080

ENTRYPOINT ["dotnet", "RunX.Host.dll"]
