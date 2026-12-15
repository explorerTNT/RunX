# Хост RunX: панель администратора и, позже, остальные службы платформы.
# Образ только исполняющая среда: приложение собирается заранее скриптом
# scripts/publish-host.sh, поэтому на сервере не нужны исходники и SDK.
FROM mcr.microsoft.com/dotnet/aspnet:10.0

WORKDIR /app
COPY publish/ .

# Слушает во внутренней сети проекта runx. Наружу порт не публикуется:
# панель доступна только через обратный прокси по HTTPS.
ENV ASPNETCORE_URLS=http://0.0.0.0:5080

# Каталог ключей защиты данных создаётся заранее с владельцем-приложением:
# именованный том при первом монтировании наследует владельца каталога из образа.
RUN mkdir -p /home/app/.aspnet/DataProtection-Keys \
    && chown -R $APP_UID:$APP_UID /home/app/.aspnet

USER $APP_UID

EXPOSE 5080

ENTRYPOINT ["dotnet", "RunX.Host.dll"]
