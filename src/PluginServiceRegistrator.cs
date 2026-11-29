using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Jellyfin.Plugin.WatchTools;

public class PluginServiceRegistrator : IPluginServiceRegistrator
{
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        AddRegistrar(serviceCollection, Registrations.FileTransformation);
        AddRegistrar(serviceCollection, Registrations.PluginPages);
        AddRegistrar(serviceCollection, Registrations.HomeScreenSections);
        serviceCollection.AddHostedService<SimilarItemsHook>();
        serviceCollection.AddHostedService<WatchlistCleaner>();
        serviceCollection.Configure<MvcOptions>(options => options.Filters.Add<HiddenResultFilter>());
    }

    // AddHostedService<T> adds a type only once, so each registrar is added with a factory.
    private static void AddRegistrar(IServiceCollection services, RegistrarSpec spec) =>
        services.AddSingleton<IHostedService>(provider =>
            ActivatorUtilities.CreateInstance<PluginRegistrar>(provider, spec));
}
