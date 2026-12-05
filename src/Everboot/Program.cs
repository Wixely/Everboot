using System;
using System.Threading;
using System.Threading.Tasks;
using Everboot.Configuration;
using Everboot.Logging;
using Everboot.Services;
using Everboot.Services.Iscsi;
using Everboot.Services.Smb;
using Everboot.Services.Nfs;
using Everboot.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Configuration;

namespace Everboot;

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        IHost? host = null;
        ILogger? lifetimeLogger = null;
        try
        {
            if (args.FirstOrDefault() == "--client") return await Services.Vm.VmClient.RunAsync(args);
            if (args.FirstOrDefault() is "--prepare-win98" or "--prepare-win98-pxe") return Services.Vm.Win98Preparation.Run(args);
            if (args.Contains("--healthcheck", StringComparer.Ordinal))
            {
                var configuration = new ConfigurationBuilder().SetBasePath(AppContext.BaseDirectory)
                    .AddJsonFile("appsettings.json", optional: true).AddEnvironmentVariables().Build();
                int port = configuration.GetValue<int?>("Everboot:Http:Port") ?? 8080;
                string address = configuration["Everboot:Http:BindAddress"] ?? "127.0.0.1";
                if (address is "+" or "*" or "0.0.0.0" or "::") address = "127.0.0.1";
                using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(4) };
                try { return (await probe.GetAsync(new UriBuilder("http", address, port, "/health/ready").Uri)).IsSuccessStatusCode ? 0 : 1; }
                catch (HttpRequestException) { return 1; }
                catch (OperationCanceledException) { return 1; }
            }
            host = BuildHost(args);

            lifetimeLogger = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Everboot");
            HookProcessLevelHandlers(lifetimeLogger);

            lifetimeLogger.LogInformation("Everboot starting (pid {Pid})", Environment.ProcessId);
            await host.StartAsync().ConfigureAwait(false);
            await host.WaitForShutdownAsync().ConfigureAwait(false);
            lifetimeLogger.LogInformation("Everboot stopped cleanly");
            return 0;
        }
        catch (OperationCanceledException)
        {
            return 0;
        }
        catch (Exception ex)
        {
            if (lifetimeLogger is not null)
            {
                try { lifetimeLogger.LogCritical(ex, "Fatal error during startup or run"); }
                catch (ObjectDisposedException) { Console.Error.WriteLine($"FATAL: {ex}"); }
            }
            else
            {
                Console.Error.WriteLine($"FATAL: {ex}");
            }
            return 1;
        }
        finally
        {
            host?.Dispose();
        }
    }

    private static WebApplication BuildHost(string[] args)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            ContentRootPath = AppContext.BaseDirectory,
        });

        builder.Host.UseWindowsService(options => options.ServiceName = "Everboot").UseSystemd();
        LoggingSetup.Configure(builder.Logging, builder.Environment);

        builder.Services.AddOptions<EverbootOptions>()
            .Bind(builder.Configuration.GetSection(EverbootOptions.SectionName))
            .PostConfigure<ILoggerFactory>((options, logs) => ServerAddressResolver.Configure(options, logs.CreateLogger("Everboot.Network")))
            .ValidateDataAnnotations()
            .Validate(o => o.Nfs.IsValid(), "NFS requires a numeric bind address, three distinct ports (1-65535), and 1-256 connections.")
            .ValidateOnStart();

        builder.Services.AddSingleton<IsoInspector>();
        builder.Services.AddSingleton<BootCatalog>();
        builder.Services.AddSingleton<BootConfigGenerator>();
        builder.Services.AddSingleton<IscsiCatalog>();
        builder.Services.AddSingleton<SmbShareCatalog>();
        builder.Services.AddSingleton<NfsStatus>();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<ManagementAccess>();
        builder.Services.AddRazorComponents()
            .AddInteractiveServerComponents();

        builder.Services.AddHostedService<DhcpProxyService>();
        builder.Services.AddHostedService<TftpService>();
        builder.Services.AddSingleton<HttpFileService>();
        builder.Services.AddHostedService(services => services.GetRequiredService<HttpFileService>());
        builder.Services.AddHostedService<IscsiService>();
        builder.Services.AddHostedService<SmbService>();
        builder.Services.AddHostedService<NfsService>();

        var http = builder.Configuration.GetSection(EverbootOptions.SectionName).GetSection("Http").Get<HttpOptions>() ?? new();
        var webHost = http.BindAddress is "+" or "*" ? "0.0.0.0" : http.BindAddress;
        builder.WebHost.UseUrls($"http://{webHost}:{http.Port}");

        var app = builder.Build();
        app.UseStaticFiles();
        app.UseAntiforgery();
        app.MapStaticAssets();
        app.MapGet("/health/live", () => Results.Ok(new { status = "live" }));
        app.MapGet("/health/ready", (BootCatalog catalog) =>
        {
            try
            {
                _ = Directory.EnumerateFiles(catalog.IsoDirectory).Take(1).ToArray();
                _ = Directory.EnumerateFiles(catalog.TftpDirectory).Take(1).ToArray();
                return Results.Ok(new { status = "ready" }) as IResult;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            { return Results.StatusCode(503); }
        });
        static async Task ServePxe(HttpContext context) =>
            await context.RequestServices.GetRequiredService<HttpFileService>().HandleKestrelAsync(context);
        foreach (var pattern in new[] { "/boot.ipxe", "/boot.cfg", "/catalog.json", "/winpe/{**path}", "/isos/{**path}", "/iso/{**path}", "/dos-source/{**path}", "/files/{**path}" })
            app.MapMethods(pattern, ["GET", "HEAD"], ServePxe);
        app.MapRazorComponents<App>()
            .AddInteractiveServerRenderMode();
        return app;
    }

    private static void HookProcessLevelHandlers(ILogger logger)
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            logger.LogCritical(e.ExceptionObject as Exception, "Unhandled AppDomain exception (terminating={Terminating})", e.IsTerminating);
        };

        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            logger.LogError(e.Exception, "Unobserved task exception");
            e.SetObserved();
        };
    }
}
