using System.Numerics;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Simplified;

namespace ImprovedFriendList;

internal sealed class StatusNode : ResNode
{
    private const float Inset = 6;

    private static readonly Vector4 White = new(1f, 1f, 1f, 1f);
    private static readonly Vector4 Outline = new(0.15f, 0.1f, 0f, 1f);
    private static readonly Vector4 Gold = new(0.78f, 0.56f, 0.16f, 1f);

    private readonly SimpleNineGridNode _frame;
    private readonly SimpleNineGridNode _fill;
    private readonly TextNode _text;
    private readonly float _fullWidth;
    private string _shown = string.Empty;

    public StatusNode(Vector2 size)
    {
        Size = size;
        _fullWidth = size.X - (Inset * 2);

        _frame = new SimpleNineGridNode
        {
            TexturePath = "ui/uld/TextInputA.tex",
            TextureCoordinates = new Vector2(24, 0),
            TextureSize = new Vector2(24, 24),
            Offsets = new Vector4(10),
            Size = size,
        };
        _frame.AttachNode(this);

        _fill = new SimpleNineGridNode
        {
            TexturePath = "ui/uld/ToDoList.tex",
            TextureCoordinates = new Vector2(124, 2),
            TextureSize = new Vector2(16, 4),
            Position = new Vector2(Inset),
            Size = new Vector2(_fullWidth, size.Y - (Inset * 2)),
            Color = Gold,
        };
        _fill.AttachNode(this);

        _text = new TextNode
        {
            Position = new Vector2(8, 2),
            Size = size - new Vector2(16, 2),
            TextColor = White,
            TextOutlineColor = Outline,
            TextFlags = TextFlags.Edge,
            AlignmentType = AlignmentType.Center,
            IsVisible = true,
        };
        _text.AttachNode(this);
    }

    public void Show(LoadingStatus status)
    {
        IsVisible = status.Alpha > 0;
        if (status.Alpha <= 0)
            return;

        Alpha = status.Alpha;
        if (_shown != status.Text)
            _text.String = _shown = status.Text;

        var loading = status.IsLoading;
        _text.AlignmentType = loading ? AlignmentType.Center : AlignmentType.Left;
        _frame.IsVisible = loading;
        var width = float.Round(_fullWidth * (status.Progress ?? 0));
        _fill.IsVisible = loading && width > 0;
        if (width > 0)
            _fill.Width = width;
    }
}
