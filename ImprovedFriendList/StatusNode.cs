using System.Numerics;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;

namespace ImprovedFriendList;

internal sealed class StatusNode : ResNode
{
    private const float TextTop = 2;
    private const float TextTopAlone = 7;

    private static readonly Vector4 Gold = new(1f, 0.82f, 0.4f, 1f);
    private static readonly Vector4 Outline = new(0.2f, 0.12f, 0f, 1f);

    private readonly TextNode _text;
    private readonly ProgressBarNode _bar;
    private string _shown = string.Empty;

    public StatusNode()
    {
        _text = new TextNode
        {
            Size = new Vector2(150, 14),
            FontSize = 12,
            TextColor = Gold,
            TextOutlineColor = Outline,
            TextFlags = TextFlags.Edge,
            AlignmentType = AlignmentType.Left,
            IsVisible = true,
        };
        _text.AttachNode(this);

        _bar = new ProgressBarNode
        {
            Position = new Vector2(0, 15),
            Size = new Vector2(130, 12),
            IsVisible = false,
        };
        _bar.AttachNode(this);
    }

    public void Show(LoadingStatus status)
    {
        IsVisible = status.Alpha > 0;
        if (status.Alpha <= 0)
            return;

        Alpha = status.Alpha;
        if (_shown != status.Text)
            _text.String = _shown = status.Text;

        _text.Position = new Vector2(0, status.Progress is null ? TextTopAlone : TextTop);
        _bar.IsVisible = status.Progress is not null;
        if (status.Progress is { } progress)
            _bar.Progress = progress;
    }
}
