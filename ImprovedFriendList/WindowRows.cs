namespace ImprovedFriendList;

public static unsafe class WindowRows
{
    private const int Rows = 0x248;
    private const int EmptyText = 0x250;
    private const int NumbersPlace = 0x360;
    private const int TextsPlace = 0x364;
    private const int EmptyTextRow = 0x370;
    private const int RowCount = 0x37C;

    private const int RowSize = 0x50;
    private const int RowNumbers = 12;
    private const int RowTexts = 5;

    public static int Count(nint window, int numbersPlace, int textsPlace)
    {
        var start = (byte*)window;
        var count = *(int*)(start + RowCount);
        return *(nint*)(start + Rows) != 0
            && *(int*)(start + NumbersPlace) == numbersPlace
            && *(int*)(start + TextsPlace) == textsPlace
            && *(int*)(start + EmptyTextRow) == GameList.MaxFriends
            && count is >= 0 and <= GameList.MaxFriends
                ? count
                : -1;
    }

    public static void Load(nint window, int* numbers, nint* texts)
    {
        var start = (byte*)window;
        var count = *(int*)(start + RowCount);
        var row = *(byte**)(start + Rows);
        for (var i = 0; i < count; i++, row += RowSize, numbers += RowNumbers)
        {
            for (var text = 0; text < RowTexts; text++)
                ((nint*)row)[text] = texts[(i * RowTexts) + text];

            var flags = numbers[7];
            *(int*)(row + 0x28) = numbers[0];
            *(int*)(row + 0x2C) = flags;
            *(int*)(row + 0x30) = numbers[1];
            *(int*)(row + 0x34) = numbers[2];
            *(int*)(row + 0x38) = numbers[3];
            *(int*)(row + 0x3C) = numbers[4];
            row[0x40] = (byte)numbers[5];
            row[0x41] = (byte)numbers[6];
            row[0x42] = (byte)((flags >> 5) & 1);
            row[0x43] = (byte)(~(flags >> 7) & 1);
            row[0x44] = 0;
            row[0x45] = (byte)((flags >> 8) & 1);
            row[0x46] = (byte)((flags >> 9) & 1);
            row[0x47] = 0;
            row[0x48] = (byte)(flags & 1);
            row[0x49] = (byte)((flags >> 13) & 1);
        }

        *(nint*)(start + EmptyText) = texts[GameList.MaxFriends * RowTexts];
    }
}
