using System;
using System.Linq;
using System.Numerics;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Game.ClientState.Keys;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Info;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Enums;
using KamiToolKit.UI.Nodes.Components;
using GameFramework = FFXIVClientStructs.FFXIV.Client.System.Framework.Framework;

namespace ImprovedFriendList;

internal sealed unsafe class FriendSearch : IDisposable
{
    private const string FriendWindowName = "FriendList";
    private const string OuterWindowName = "Social";

    private const string SimpleTweaks = "SimpleTweaksPlugin";
    private const string TurnOffTweak = "/tweaks disable SearchableFriendList";

    private static readonly Vector2 BoxPosition = new(5, 500);
    private static readonly Vector2 BoxSize = new(210, 28);
    private static readonly Vector2 ClearPosition = new(217, 502);
    private static readonly Vector2 ClearSize = new(24, 24);
    private static readonly Vector2 StatusPosition = new(248, 500);
    private static readonly Vector2 StatusSize = new(150, 28);

    private readonly IDalamudPluginInterface _pluginInterface;
    private readonly ICommandManager _commands;
    private readonly IFramework _framework;
    private readonly IAddonLifecycle _windows;
    private readonly IKeyState _keys;
    private readonly IPluginLog _log;

    private TextInputNode? _box;
    private CircleButtonNode? _clear;
    private StatusNode? _statusNode;
    private LoadingStatus _status = new();
    private int? _found;
    private string _search = string.Empty;
    private volatile bool _wanted;
    private volatile bool _checkTweak;
    private bool _on;
    private bool _failed;

    public FriendSearch(IDalamudPluginInterface pluginInterface, ICommandManager commands, IFramework framework, IAddonLifecycle windows, IKeyState keys, IPluginLog log)
    {
        _pluginInterface = pluginInterface;
        _commands = commands;
        _framework = framework;
        _windows = windows;
        _keys = keys;
        _log = log;
        _framework.Update += OnUpdate;
        _pluginInterface.ActivePluginsChanged += OnPluginsChanged;
    }

    public string? Problem { get; private set; }

    public Func<(int Loaded, int? Total)?>? Progress { get; set; }

    public void Set(bool on) => _wanted = on;

    public void Dispose()
    {
        _pluginInterface.ActivePluginsChanged -= OnPluginsChanged;
        _framework.Update -= OnUpdate;
        TurnOff();
    }

    public void Arrange()
    {
        if (!_on || _search.Length == 0)
            return;
        Safely(() =>
        {
            if (ListWatcher.FindList() is not { } list)
                return;
            RowSearch.Arrange(list, _search);
            _found = list.GroupCount;
        });
    }

    private void OnPluginsChanged(IActivePluginsChangedEventArgs args) => _checkTweak = true;

    private void OnUpdate(IFramework framework)
    {
        var wanted = _wanted && !_failed;
        if (wanted && !_on)
            Safely(TurnOn);
        else if (!wanted && _on)
            TurnOff();

        if (!_on)
            return;

        if (_checkTweak)
        {
            _checkTweak = false;
            Safely(TurnOffSimpleTweaks);
        }

        if (_box is not null && _keys[VirtualKey.CONTROL] && _keys[VirtualKey.F])
            Safely(FocusBox);
        if (_statusNode is not null)
            Safely(() => UpdateStatus((float)framework.UpdateDelta.TotalSeconds));
    }

    private void UpdateStatus(float seconds)
    {
        _status.Update(Progress?.Invoke(), ListWatcher.FindList()?.Count ?? 0, _search.Length == 0 ? null : _found, seconds);
        _statusNode?.Show(_status);
    }

    private void TurnOn()
    {
        var game = GameFramework.Instance();
        if (game == null || InfoProxyFriendList.Instance() == null)
            return;
        if (game->GameVersionString != ListWatcher.CheckedGameVersion)
        {
            _failed = true;
            Problem = "Not checked for this game update yet.";
            return;
        }

        _on = true;
        _checkTweak = true;
        _windows.RegisterListener(AddonEvent.PostSetup, FriendWindowName, OnOpened);
        _windows.RegisterListener(AddonEvent.PreFinalize, FriendWindowName, OnClosing);
        _windows.RegisterListener(AddonEvent.PreRequestedUpdate, FriendWindowName, OnRedraw);

        var window = Find(FriendWindowName);
        if (window != null && window->IsReady)
            AddBox(window);
    }

    private void TurnOff()
    {
        if (!_on)
            return;
        _on = false;
        _windows.UnregisterListener(OnOpened);
        _windows.UnregisterListener(OnClosing);
        _windows.UnregisterListener(OnRedraw);
        try
        {
            RemoveBox();
        }
        catch (Exception ex)
        {
            _log.Error(ex, "Could not take the search box away.");
        }
    }

    private void OnOpened(AddonEvent type, AddonArgs args) => Safely(() =>
    {
        _checkTweak = true;
        AddBox((AtkUnitBase*)args.Addon.Address);
    });

    private void OnClosing(AddonEvent type, AddonArgs args) => Safely(RemoveBox);

    private void OnRedraw(AddonEvent type, AddonArgs args)
    {
        if (_search.Length == 0)
            return;
        Safely(() =>
        {
            if (ListWatcher.FindList() is not { } list)
                return;

            var changed = list.Changed;
            if (RowSearch.Arrange(list, _search))
                list.Changed = changed;
            _found = list.GroupCount;
        });
    }

    private void AddBox(AtkUnitBase* window)
    {
        if (_box is not null)
            return;
        _search = string.Empty;
        _box = new TextInputNode
        {
            Position = BoxPosition,
            Size = BoxSize,
            IsVisible = true,
            MaxCharacters = 60,
            PlaceholderString = "Find a friend...",
            OnInputReceived = text => Safely(() => Search(text.ExtractText())),
        };
        _box.AttachNode(window);

        _clear = new CircleButtonNode
        {
            Position = ClearPosition,
            Size = ClearSize,
            Icon = CircleButtonIcon.Cross,
            IsVisible = false,
            TextTooltip = "Clear the search",
            OnClick = () => Safely(ClearSearch),
        };
        _clear.AttachNode(window);

        _status = new LoadingStatus();
        _statusNode = new StatusNode { Position = StatusPosition, Size = StatusSize, IsVisible = false };
        _statusNode.AttachNode(window);
    }

    private void ClearSearch()
    {
        _box?.SetValueSilent(string.Empty);
        Search(string.Empty);
    }

    private void RemoveBox()
    {
        var (box, clear, status) = (_box, _clear, _statusNode);
        _box = null;
        _clear = null;
        _statusNode = null;
        if (box is not null)
            box.OnInputReceived = null;
        status?.Dispose();
        clear?.Dispose();
        box?.Dispose();
        Search(string.Empty);
    }

    private void Search(string text)
    {
        text = text.Trim();
        if (text == _search)
            return;
        _search = text;
        if (text.Length == 0)
            _found = null;
        if (_clear is not null)
            _clear.IsVisible = text.Length > 0;
        Refresh();
    }

    private static void Refresh()
    {
        if (ListWatcher.FindList() is not { } list)
            return;

        var friends = InfoProxyFriendList.Instance();
        var group = friends->FilterGroup;
        if (group != InfoProxyCommonList.DisplayGroup.All)
        {
            friends->FilterGroup = InfoProxyCommonList.DisplayGroup.All;
            friends->ApplyFilters();
            friends->FilterGroup = group;
        }

        friends->ApplyFilters();
        list.Changed = (1, 1);
    }

    private void FocusBox()
    {
        if (!HasFocus(FriendWindowName) && !HasFocus(OuterWindowName))
            return;
        _keys[VirtualKey.F] = false;
        _box?.SetFocus();
    }

    private void TurnOffSimpleTweaks()
    {
        if (_pluginInterface.InstalledPlugins.Any(plugin => plugin.InternalName == SimpleTweaks && plugin.IsLoaded))
            _commands.ProcessCommand(TurnOffTweak);
    }

    private static bool HasFocus(string name)
    {
        var window = Find(name);
        if (window == null)
            return false;
        foreach (var focused in RaptureAtkUnitManager.Instance()->FocusedUnitsList.Entries)
        {
            if (focused.Value == window)
                return true;
        }

        return false;
    }

    private static AtkUnitBase* Find(string name)
    {
        var units = RaptureAtkUnitManager.Instance();
        return units == null ? null : units->GetAddonByName(name);
    }

    private void Safely(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            _failed = true;
            Problem = "The search bar stopped after an error.";
            _log.Error(ex, "The search bar stopped.");
        }
    }
}
