using System;
using System.Collections.Generic;

namespace ImprovedFriendList;

public static class RowSearch
{
    public static bool Arrange(GameList list, string search)
    {
        search = search.Trim();
        if (search.Length == 0)
            return false;

        var order = new List<int>();
        var others = new List<int>();
        for (var row = 0; row < list.Count; row++)
            (Matches(list, row, search) ? order : others).Add(row);

        var matches = order.Count;
        var inOrder = matches == 0 || order[^1] == matches - 1;
        if (inOrder && list.GroupCount == matches)
            return false;

        order.AddRange(others);
        list.Write(list.Read().Arrange(order, matches));
        return true;
    }

    private static bool Matches(GameList list, int row, string search)
        => (list.Filter < 0 || list.Group(row) == list.Filter) && list.Name(row).Contains(search, StringComparison.InvariantCultureIgnoreCase);
}
