namespace ImprovedFriendList;

public interface IFriendWindow
{
    bool Dragging { get; }

    bool Shows(int total, int inGroup);

    void Reload();
}
