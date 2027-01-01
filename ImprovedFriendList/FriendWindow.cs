using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Info;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace ImprovedFriendList;

internal sealed unsafe class FriendWindow : IFriendWindow
{
    private const int RefreshRowsFunction = 22;

    public bool Dragging
    {
        get
        {
            var addon = Find();
            return addon != null && addon->FriendList->ScrollBarComponent != null && addon->FriendList->IsScrollBarBeingDragged();
        }
    }

    public bool Shows(int total, int inGroup)
    {
        var addon = Find();
        if (addon == null)
            return false;
        var rows = addon->FriendList->ListLength;
        return rows > 0 && rows == Rows(addon) && (rows == total || rows == inGroup);
    }

    public void Reload()
    {
        var addon = Find();
        if (addon == null || !TryGetData(out var numbers, out var texts) || Rows(addon) < 0)
            return;

        WindowRows.Load((nint)addon, numbers->IntArray, (nint*)texts->StringArray);
        var rows = addon->FriendList;
        ((delegate* unmanaged<void*, void>)(*(nint**)rows)[RefreshRowsFunction])(rows);
    }

    private static int Rows(AddonFriendList* addon)
    {
        var list = InfoProxyFriendList.Instance();
        return list == null ? -1 : WindowRows.Count((nint)addon, list->NumberArrayIndex, list->StringArrayIndex);
    }

    private static bool TryGetData(out NumberArrayData* numbers, out StringArrayData* texts)
    {
        var list = InfoProxyFriendList.Instance();
        var atk = RaptureAtkModule.Instance();
        numbers = list == null || atk == null ? null : atk->GetNumberArrayData(list->NumberArrayIndex);
        texts = list == null || atk == null ? null : atk->GetStringArrayData(list->StringArrayIndex);
        return numbers != null && texts != null;
    }

    private static AddonFriendList* Find()
    {
        var units = RaptureAtkUnitManager.Instance();
        if (units == null)
            return null;
        var addon = (AddonFriendList*)units->GetAddonByName("FriendList");
        return addon != null && addon->IsReady && addon->IsVisible && addon->FriendList != null ? addon : null;
    }
}
