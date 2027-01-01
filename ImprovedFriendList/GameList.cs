using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace ImprovedFriendList;

public sealed class ListState
{
    public int Count { get; init; }
    public byte[] Entries { get; init; } = [];
    public int[] Numbers { get; init; } = [];

    public byte[]?[] Texts { get; init; } = [];

    public nint[] Notes { get; init; } = [];

    public int[] Times { get; init; } = [];

    public int GroupCount { get; init; }
    public byte[]? GroupText { get; init; }

    public ulong Id(int row) => BitConverter.ToUInt64(Entries, row * GameList.EntrySize);

    public int Find(ulong id)
    {
        for (var row = 0; row < Count; row++)
        {
            if (Id(row) == id)
                return row;
        }

        return -1;
    }

    public ListState Arrange(IReadOnlyList<int> order, int shown) => new()
    {
        Count = Count,
        Entries = Pick(Entries, order, GameList.EntrySize),
        Numbers = Pick(Numbers, order, GameList.RowNumbers),
        Texts = Pick(Texts, order, GameList.CopiedTexts.Length),
        Notes = Pick(Notes, order, 1),
        Times = Times,
        GroupCount = shown,
        GroupText = GroupText,
    };

    private static T[] Pick<T>(T[] from, IReadOnlyList<int> order, int size)
        => [.. order.SelectMany(row => new ArraySegment<T>(from, row * size, size))];

    private int Number(int row) => BitConverter.ToUInt16(Entries, (row * GameList.EntrySize) + GameList.EntryNumber);

    public void Update(int row, ListState from, int fromRow)
    {
        var number = Number(row);
        Array.Copy(from.Entries, fromRow * GameList.EntrySize, Entries, row * GameList.EntrySize, GameList.EntrySize);
        BitConverter.TryWriteBytes(Entries.AsSpan((row * GameList.EntrySize) + GameList.EntryNumber), (ushort)number);
        Array.Copy(from.Numbers, fromRow * GameList.RowNumbers, Numbers, row * GameList.RowNumbers, GameList.RowNumbers);
        Array.Copy(from.Texts, fromRow * GameList.CopiedTexts.Length, Texts, row * GameList.CopiedTexts.Length, GameList.CopiedTexts.Length);
        Notes[row] = from.Notes[fromRow];
        var fromNumber = from.Number(fromRow);
        if (number < Times.Length && fromNumber < from.Times.Length)
            Times[number] = from.Times[fromNumber];
    }
}

public sealed unsafe class GameList(nint list, nint numbers, nint texts, Action<int, nint> setText, Action<int, nint> writeName, Action<nint, int> addFriends)
{
    public const int MaxFriends = 200;
    public const int EntrySize = 0x70;
    public const int EntryNumber = 0x24;
    public const int RowNumbers = 12;

    private const int EntryGroup = 0x22;
    private const int EntryName = 0x32;
    private const int NameSize = 0x20;
    private const int RowTexts = 5;
    private const int NoteText = 3;
    private const int TotalNumber = 2400;
    private const int GroupNumber = 2401;
    private const int GroupText = 1001;

    private const int ListCount = 0x10;
    private const int ListEntries = 0xB0;
    private const int ListFilter = 0xC0;
    private const int ListComplete = 0xC8;
    private const int ListLooksUpAccounts = 0xC9;
    private const int ListTimes = 0x37B0;

    private const int DataSize = 0x08;
    private const int DataChanged = 0x1F;
    private const int DataValues = 0x28;

    private readonly byte* _list = (byte*)list;

    public static ReadOnlySpan<int> CopiedTexts => [1, 2, 4];

    public int Count => *(int*)(_list + ListCount);

    public bool Complete => _list[ListComplete] != 0;

    public int GroupCount => Numbers[GroupNumber];

    public int Filter => (sbyte)_list[ListFilter];

    public int Group(int row) => Entries[(row * EntrySize) + EntryGroup];

    public string Name(int row)
    {
        var name = new ReadOnlySpan<byte>(Entries + (row * EntrySize) + EntryName, NameSize);
        var end = name.IndexOf((byte)0);
        return Encoding.UTF8.GetString(end < 0 ? name : name[..end]);
    }

    public (byte Numbers, byte Texts) Changed
    {
        get => (*(byte*)(numbers + DataChanged), *(byte*)(texts + DataChanged));
        set => (*(byte*)(numbers + DataChanged), *(byte*)(texts + DataChanged)) = value;
    }

    private byte* Entries => *(byte**)(_list + ListEntries);
    private int* Numbers => *(int**)(numbers + DataValues);
    private nint* Texts => *(nint**)(texts + DataValues);

    public bool IsExpected
        => list != 0 && numbers != 0 && texts != 0
        && *(ushort*)(_list + 0xA2) == MaxFriends
        && *(ushort*)(_list + 0xA6) == TotalNumber
        && *(ushort*)(_list + 0xA8) == GroupNumber
        && *(ushort*)(_list + 0xAA) == GroupText
        && _list[ListLooksUpAccounts] == 0
        && *(int*)(numbers + DataSize) > GroupNumber
        && *(int*)(texts + DataSize) > GroupText
        && Entries != null && Numbers != null && Texts != null
        && Count is >= 0 and <= MaxFriends;

    public void SetCount(int count)
    {
        *(int*)(_list + ListCount) = count;
        SetNumber(TotalNumber, count);
    }

    public void Add(byte[] friends)
    {
        fixed (byte* pointer = friends)
            addFriends((nint)pointer, friends.Length / SavedFriends.EntrySize);
    }

    public ListState Read()
    {
        var count = Count;
        var copied = new byte[]?[count * CopiedTexts.Length];
        var notes = new nint[count];
        for (var row = 0; row < count; row++)
        {
            for (var i = 0; i < CopiedTexts.Length; i++)
                copied[(row * CopiedTexts.Length) + i] = Copy(Texts[(row * RowTexts) + CopiedTexts[i]]);
            notes[row] = Texts[(row * RowTexts) + NoteText];
        }

        return new ListState
        {
            Count = count,
            Entries = new ReadOnlySpan<byte>(Entries, count * EntrySize).ToArray(),
            Numbers = new ReadOnlySpan<int>(Numbers, count * RowNumbers).ToArray(),
            Texts = copied,
            Notes = notes,
            Times = new ReadOnlySpan<int>(_list + ListTimes, MaxFriends).ToArray(),
            GroupCount = Numbers[GroupNumber],
            GroupText = Copy(Texts[GroupText]),
        };
    }

    public void Write(ListState state)
    {
        state.Entries.CopyTo(new Span<byte>(Entries, MaxFriends * EntrySize));
        state.Times.CopyTo(new Span<int>(_list + ListTimes, MaxFriends));
        for (var i = 0; i < state.Numbers.Length; i++)
            SetNumber(i, state.Numbers[i]);

        for (var row = 0; row < state.Count; row++)
        {
            writeName(row * RowTexts, (nint)(Entries + (row * EntrySize)));
            for (var i = 0; i < CopiedTexts.Length; i++)
                SetText((row * RowTexts) + CopiedTexts[i], state.Texts[(row * CopiedTexts.Length) + i]);

            var note = &Texts[(row * RowTexts) + NoteText];
            if (*note == state.Notes[row])
                continue;
            *note = state.Notes[row];
            *(byte*)(texts + DataChanged) = 1;
        }

        SetNumber(GroupNumber, state.GroupCount);
        SetText(GroupText, state.GroupText);
        SetCount(state.Count);
    }

    private static byte[]? Copy(nint text)
        => text == 0 ? null : [.. MemoryMarshal.CreateReadOnlySpanFromNullTerminated((byte*)text), 0];

    private void SetNumber(int index, int value)
    {
        if (Numbers[index] == value)
            return;
        Numbers[index] = value;
        *(byte*)(numbers + DataChanged) = 1;
    }

    private void SetText(int index, byte[]? text)
    {
        fixed (byte* pointer = text)
            setText(index, (nint)pointer);
    }
}
