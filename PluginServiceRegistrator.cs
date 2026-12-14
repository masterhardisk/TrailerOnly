using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.TrailerOnly;

public sealed class PluginServiceRegistrator : IPluginServiceRegistrator
{
    public void RegisterServices(IServiceCollection services, IServerApplicationHost applicationHost)
    {
        services.AddSingleton<LibraryAvailability>();
        services.AddScoped<RecentItemsFilter>();
        services.Configure<MvcOptions>(options => options.Filters.AddService<RecentItemsFilter>());
    }
}
