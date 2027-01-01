using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using PluginStyle;

namespace ImprovedFriendList;

internal sealed class MainWindow : StyledWindow
{
    public static readonly char[] Icons = [Icon.UserBolt, Icon.Settings];

    private readonly Configuration _config;
    private readonly Action _save;
    private readonly ListWatcher _watcher;

    public MainWindow(Configuration config, Action save, ListWatcher watcher, StyleFonts fonts)
        : base("Improved Friend List", "ImprovedFriendList", Icon.UserBolt, Accent.Gold, fonts)
    {
        _config = config;
        _save = save;
        _watcher = watcher;
        Size = new Vector2(300, 130);
        SizeCondition = ImGuiCond.FirstUseEver;
        MinimumSize = new Vector2(260, 110);
    }

    protected override void DrawContents()
    {
        using (var content = Ui.Content("content"))
        {
            if (content)
                DrawSwitches();
        }

        DrawStatus();
    }

    private void DrawSwitches()
    {
        var keep = _config.KeepVisible;
        if (DrawSwitch("keep", "Keep friends visible", ref keep, "Everyone stays in the list while it loads, and their status updates as the answers come in."))
        {
            _config.KeepVisible = keep;
            Changed();
        }

        ImGui.SameLine();
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X - ImGui.GetFrameHeight());
        if (Ui.IconButton("settings", Icon.Settings, "Settings"))
            ImGui.OpenPopup("settings-popup");
        Ui.Popup("settings-popup", DrawSettings);

        using (ImRaii.Disabled(!_config.KeepVisible))
        {
            var remember = _config.Remember;
            if (DrawSwitch("remember", "Remember between logins", ref remember, "Saves your friends on this PC, so they show up right after logging in. Turning it off deletes the saved lists."))
            {
                _config.Remember = remember;
                Changed();
                if (!remember)
                    _watcher.Forget();
            }
        }
    }

    private bool DrawSwitch(string id, string label, ref bool on, string tooltip)
    {
        var changed = Ui.Switch(id, ref on);
        Ui.Tooltip(tooltip);
        ImGui.SameLine();
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(label);
        return changed;
    }

    private void Changed()
    {
        _save();
        _watcher.Set(_config.KeepVisible, _config.Remember);
    }

    private void DrawSettings()
    {
        Ui.Label("Size", 32);
        var size = _config.SizeOverride;
        if (Ui.SizeSlider("##size", ref size))
        {
            _config.SizeOverride = size;
            _save();
        }
    }

    private void DrawStatus()
    {
        Ui.BeginStatusBar();
        var (text, color) = _watcher.Problem is { } problem ? (problem, Palette.Error)
            : !_config.KeepVisible ? ("Turned off.", Palette.TextMuted)
            : ("Turned on.", Palette.Success);

        Ui.StatusDot(color, false);
        ImGui.SameLine();
        Ui.SmallText(Ui.Shorten(text, ImGui.GetContentRegionAvail().X), _watcher.Problem is null ? Palette.TextMuted : color);
        Ui.Tooltip(text);
    }
}
