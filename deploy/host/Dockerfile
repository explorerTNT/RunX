# Хост RunX: панель администратора и, позже, остальные службы платформы.
# Образ только исполняющая среда: приложение собирается заранее скриптом
# scripts/publish-host.sh, поэтому на сервере не нужны исходники и SDK.
FROM mcr.microsoft.com/dotnet/aspnet:10.0

WORKDIR /app
COPY publish/ .

# Панель и службы консоли слушают во внутренней сети проекта runx. Наружу порт не публикуется:
# панель доступна только через обратный прокси по HTTPS. Сервер NPLN слушает порты 5081 и 5082
# по HTTP/2 (задаются переменными окружения Kestrel__Endpoints__…), измерение задержки: 3478/udp.
ENV ASPNETCORE_URLS=http://0.0.0.0:5080

# Каталоги ключей (защита данных панели и подпись токенов для консоли) создаются заранее
# с владельцем-приложением: именованный том при первом монтировании наследует владельца каталога из образа.
RUN mkdir -p /home/app/.aspnet/DataProtection-Keys /var/lib/runx/console-services \
    && chown -R $APP_UID:$APP_UID /home/app/.aspnet /var/lib/runx

USER $APP_UID

EXPOSE 5080 5081 5082 3478/udp

ENTRYPOINT ["dotnet", "RunX.Host.dll"]
