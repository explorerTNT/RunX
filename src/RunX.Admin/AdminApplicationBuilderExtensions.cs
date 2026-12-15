using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace RunX.Admin;

/// <summary>
/// Конвейер панели: заголовки безопасности, HSTS вне разработки, ограничение скорости,
/// встроенные статические файлы, аутентификация, авторизация и antiforgery. Порядок важен:
/// вызывается один раз после <c>Build()</c> и до <see cref="AdminEndpointRouteBuilderExtensions.MapAdmin"/>.
/// </summary>
public static class AdminApplicationBuilderExtensions
{
    /// <summary>Добавляет middleware панели в конвейер в нужном порядке.</summary>
    public static IApplicationBuilder UseAdmin(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var environment = app.ApplicationServices.GetRequiredService<IHostEnvironment>();
        app.UseMiddleware<SecurityHeadersMiddleware>();
        if (!environment.IsDevelopment())
        {
            app.UseHsts();
        }

        app.UseRateLimiter();
        app.UseStaticFiles(new StaticFileOptions
        {
            RequestPath = AdminAssets.RequestPath,
            FileProvider = AdminAssets.CreateFileProvider(),
            OnPrepareResponse = context =>
            {
                context.Context.Response.Headers.CacheControl = "public, max-age=600";
            },
        });
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseAntiforgery();
        return app;
    }
}
