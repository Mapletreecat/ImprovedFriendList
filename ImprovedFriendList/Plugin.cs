using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using PluginStyle;

namespace ImprovedFriendList;

public sealed class Plugin : IDalamudPlugin
{
    private const string Command = "/ifl";

    private readonly IDalamudPluginInterface _pluginInterface;
    private readonly ICommandManager _commands;
    private readonly WindowSystem _windowSystem = new("ImprovedFriendList");
    private readonly StyleFonts _fonts;
    private readonly MainWindow _window;
    private readonly ListWatcher _watcher;

    public Plugin(IDalamudPluginInterface pluginInterface, ICommandManager commands, IFramework framework, IGameInteropProvider interop, IPluginLog log)
    {
        _pluginInterface = pluginInterface;
        _commands = commands;

        var config = pluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        _watcher = new ListWatcher(pluginInterface.ConfigDirectory.FullName, framework, interop, log);
        _watcher.Set(config.KeepVisible, config.Remember);
        _fonts = new StyleFonts(pluginInterface.UiBuilder, config.SizeOverride, MainWindow.Icons);
        _window = new MainWindow(config, () => pluginInterface.SavePluginConfig(config), _watcher, _fonts);
        _windowSystem.AddWindow(_window);

        _commands.AddHandler(Command, new CommandInfo((_, _) => _window.Toggle())
        {
            HelpMessage = "Open the Improved Friend List window.",
        });

        _pluginInterface.UiBuilder.Draw += _windowSystem.Draw;
        _pluginInterface.UiBuilder.OpenMainUi += _window.Toggle;
        _pluginInterface.UiBuilder.OpenConfigUi += _window.Toggle;
    }

    public void Dispose()
    {
        _pluginInterface.UiBuilder.Draw -= _windowSystem.Draw;
        _pluginInterface.UiBuilder.OpenMainUi -= _window.Toggle;
        _pluginInterface.UiBuilder.OpenConfigUi -= _window.Toggle;
        _commands.RemoveHandler(Command);
        _windowSystem.RemoveAllWindows();
        _fonts.Dispose();
        _watcher.Dispose();
    }
}
