using System.Threading;
using System.Threading.Tasks;
using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using KamiToolKit;
using PluginStyle;

namespace ImprovedFriendList;

public sealed class Plugin : IAsyncDalamudPlugin
{
    private const string Command = "/ifl";

    private readonly IDalamudPluginInterface _pluginInterface;
    private readonly ICommandManager _commands;
    private readonly IFramework _framework;
    private readonly IGameInteropProvider _interop;
    private readonly IAddonLifecycle _windows;
    private readonly IKeyState _keys;
    private readonly IPluginLog _log;
    private readonly WindowSystem _windowSystem = new("ImprovedFriendList");
    private StyleFonts? _fonts;
    private MainWindow? _window;
    private ListWatcher? _watcher;
    private FriendSearch? _search;
    private bool _toolKit;

    public Plugin(IDalamudPluginInterface pluginInterface, ICommandManager commands, IFramework framework, IGameInteropProvider interop, IAddonLifecycle windows, IKeyState keys, IPluginLog log)
    {
        _pluginInterface = pluginInterface;
        _commands = commands;
        _framework = framework;
        _interop = interop;
        _windows = windows;
        _keys = keys;
        _log = log;
    }

    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        _toolKit = true;
        await KamiToolKitLibrary.InitializeAsync(_pluginInterface, "Improved Friend List");
        cancellationToken.ThrowIfCancellationRequested();

        var config = _pluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        _search = new FriendSearch(_pluginInterface, _commands, _framework, _windows, _keys, _log);
        _search.Set(config.SearchBar);
        _watcher = new ListWatcher(_pluginInterface.ConfigDirectory.FullName, _framework, _interop, _log) { Loaded = _search.Arrange };
        _watcher.Set(config.KeepVisible, config.Remember);
        _search.Progress = () => _watcher.Progress;
        _fonts = new StyleFonts(_pluginInterface.UiBuilder, config.SizeOverride, MainWindow.Icons);
        _window = new MainWindow(config, () => _pluginInterface.SavePluginConfig(config), _watcher, _search, _fonts);
        _windowSystem.AddWindow(_window);

        _commands.AddHandler(Command, new CommandInfo((_, _) => _window.Toggle())
        {
            HelpMessage = "Open the Improved Friend List window.",
        });

        _pluginInterface.UiBuilder.Draw += _windowSystem.Draw;
        _pluginInterface.UiBuilder.OpenMainUi += _window.Toggle;
        _pluginInterface.UiBuilder.OpenConfigUi += _window.Toggle;
    }

    public async ValueTask DisposeAsync()
    {
        _pluginInterface.UiBuilder.Draw -= _windowSystem.Draw;
        if (_window is not null)
        {
            _pluginInterface.UiBuilder.OpenMainUi -= _window.Toggle;
            _pluginInterface.UiBuilder.OpenConfigUi -= _window.Toggle;
            _commands.RemoveHandler(Command);
        }

        _windowSystem.RemoveAllWindows();
        _fonts?.Dispose();
        if (_search is not null)
            await _framework.Run(_search.Dispose);
        _watcher?.Dispose();
        if (_toolKit)
            await KamiToolKitLibrary.DisposeAsync();
    }
}
