using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;

namespace Jellyfin.Plugin.TrailerOnly;

public sealed class Plugin(IApplicationPaths paths, IXmlSerializer serializer)
    : BasePlugin<BasePluginConfiguration>(paths, serializer)
{
    public override string Name => "TrailerOnly";
    public override Guid Id => new("fd10e9b9-7490-4b13-bb4b-cd7612cb9457");
    public override string Description => "Creates movie entries for folders containing only local trailers.";
}
