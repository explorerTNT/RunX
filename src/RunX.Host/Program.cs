using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using RunX.Admin;
using RunX.Admin.Adapters.Security;
using RunX.ConsoleServices;
using RunX.ConsoleServices.Adapters;
using RunX.Host;
using RunX.Npln;
using RunX.Npln.Adapters;
using RunX.Npln.Adapters.Content;
using RunX.Npln.Adapters.Sessions;

// Команда генерации хеша пароля администратора работает без запуска веб-сервера:
// dotnet run --project src/RunX.Host -- hash-password
if (args.Length > 0 && AdminPasswordTool.IsHashCommand(args[0]))
{
    return AdminPasswordTool.Run(args[1..], new HiddenConsoleReader(), Console.Out, new Pbkdf2PasswordHasher());
}

var builder = WebApplication.CreateBuilder(args);

// Заголовок Server раскрывает сервер без пользы для администратора.
// Консоль присылает тело запроса медленно: заголовки уходят сразу, тело через несколько секунд
// (проверка 18 декабря 2026: второй запрос входа BaaS оборвался на пятой секунде, прокси отдал 408,
// консоль показала 2124-7962). Стандартный предел Kestrel обрывает чтение тела через 5 секунд,
// поэтому отсрочка увеличена: тело всё равно обязано идти не медленнее 240 байт в секунду.
builder.WebHost.ConfigureKestrel(kestrel =>
{
    kestrel.AddServerHeader = false;
    kestrel.Limits.MinRequestBodyDataRate = new MinDataRate(bytesPerSecond: 240, gracePeriod: TimeSpan.FromSeconds(30));
});

// За обратным прокси (Caddy) приложение видит обычный HTTP и адрес прокси. Переменная
// ASPNETCORE_FORWARDEDHEADERS_ENABLED=true включает обработку X-Forwarded-For и
// X-Forwarded-Proto: cookie получает Secure, а лимиты и аудит видят адрес клиента.
// Включать только когда приложение доступно исключительно через прокси.
if (builder.Configuration.GetValue<bool>("ASPNETCORE_FORWARDEDHEADERS_ENABLED"))
{
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();
    });
}

var adminOptions = builder.Services.AddAdmin(builder.Configuration);
// Службы системного слоя для консоли: подтверждение устройства, токены приложений, лицензии.
// Их маршруты выбираются по пути запроса, поэтому конвейер панели они не затрагивают.
builder.Services.AddConsoleServices(builder.Configuration);
// Публичные маршруты для сайта проекта: статус «кто онлайн» и регистрация аккаунта RunX.
// Вызываются после панели: ограничитель скорости у них общий, публичные политики добавляются к нему;
// регистрация идёт через Identity, который регистрируют службы консоли выше.
builder.Services.AddPublicApi(builder.Configuration);
// Потоки NPLN держатся открытыми минутами: при остановке хоста они завершаются по сигналу службы,
// а долгие соединения не должны задерживать перезапуск. Десяти секунд хватает на корректное завершение.
builder.Services.Configure<HostOptions>(options => options.ShutdownTimeout = TimeSpan.FromSeconds(10));

// Сервер NPLN для Splatoon 3: вход в тенант, расписание и остальные службы игры.
builder.Services.AddNpln(builder.Configuration);
builder.Services.AddScheduleNpln(builder.Configuration);
builder.Services.AddContentNpln(builder.Configuration);
builder.Services.AddSocialNpln(builder.Configuration);
// Итог матча уходит в таблицы лидеров и счётчики расписания: приёмник регистрируется раньше службы сессий.
builder.Services.AddSingleton<RunX.Npln.Ports.Sessions.INplnMatchResultSink, MatchResultVerdicts>();
builder.Services.AddSessionsNpln(builder.Configuration);

// Панель показывает настоящие данные, а не собственные временные хранилища: аккаунты RunX из Identity,
// профили консолей из служб консоли, комнаты и заявки NPLN из состояния сессий. Адаптеры модулей
// регистрируются после AddAdmin и заменяют его заглушки. В демо-режиме остаются вымышленные данные.
if (!adminOptions.DemoMode)
{
    builder.Services.AddSingleton<RunX.Admin.Ports.IConsoleProfileSource, BaasConsoleProfileSource>();
    builder.Services.AddSingleton<RunX.Admin.Ports.IGameActivity, NplnGameActivity>();
    builder.Services.AddAdminLiveStores();
}

var app = builder.Build();

app.UseForwardedHeaders();
// Мост входа в браузере консоли: страница открыта по другому адресу, чем сервер RunX.
app.UseConsoleServices();
// Публичные маршруты для сайта: страница открыта на другом источнике, обработка CORS до
// маршрутов и раньше ограничения скорости (предварительные запросы не расходуют лимит).
app.UsePublicApi();
app.UseAdmin();
app.MapAdmin();
app.MapConsoleServices();
app.MapPublicApi();
// Службы NPLN слушают только HTTP/2: порты заданы конфигурацией Kestrel (deploy/compose.yaml).
var npln = app.Services.GetRequiredService<NplnOptions>();
app.UseNplnRequestLog();
app.MapNpln(npln.Port);
app.MapScheduleNpln(npln.Port);
app.MapContentNpln(npln.Port);
app.MapSocialNpln(npln.Port);
app.MapSessionsNpln(npln.Port);
// Вне среды разработки за обратным прокси нужна обработка пересланных заголовков: иначе cookie входа
// уходит без флага Secure, а лимиты и аудит видят адрес прокси. Прямая работа по HTTPS предупреждения не требует.
if (!app.Environment.IsDevelopment() && !app.Configuration.GetValue<bool>("ASPNETCORE_FORWARDEDHEADERS_ENABLED"))
{
    app.Logger.LogWarning("Админ-панель запущена вне среды разработки без обработки пересланных заголовков. Убедитесь, что она доступна только по HTTPS, или включите ASPNETCORE_FORWARDEDHEADERS_ENABLED за обратным прокси.");
}

await app.RunAsync();
return 0;
