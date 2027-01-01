using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace ImprovedFriendList;

public static class SavedFriends
{
    public const int EntrySize = 0x70;

    private const int Unknown = 0x10;
    private const int Account = 0x18;
    private const int Group = 0x22;
    private const int Location = 0x24;
    private const int Status = 0x30;
    private const int Job = 0x38;
    private const int Level = 0x3A;
    private const int Name = 0x44;
    private const int NameSize = 0x20;
    private const int Company = 0x64;
    private const int CompanySize = 7;

    private const int LastGroup = 7;
    private static readonly byte[] Mark = "IFL1"u8.ToArray();

    public static ulong Id(ReadOnlySpan<byte> friend) => BitConverter.ToUInt64(friend);

    public static byte[] Offline(ReadOnlySpan<byte> friend)
    {
        var copy = friend[..EntrySize].ToArray();
        copy.AsSpan(Unknown, 8).Clear();
        copy.AsSpan(Account, 8).Clear();
        copy.AsSpan(Location, 2).Clear();
        copy.AsSpan(Status, 8).Clear();
        copy[Job] = 0;
        copy.AsSpan(Level, 2).Clear();
        return copy;
    }

    public static byte[] Write(string gameVersion, ulong character, byte[] friends)
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.UTF8, true))
        {
            writer.Write(Mark);
            writer.Write(gameVersion);
            writer.Write(character);
            writer.Write(friends.Length / EntrySize);
            writer.Write(friends);
        }

        return [.. stream.ToArray(), .. SHA256.HashData(stream.ToArray())];
    }

    public static byte[]? Read(byte[] file, string gameVersion, ulong character)
    {
        if (file.Length <= SHA256.HashSizeInBytes)
            return null;
        var contents = file.AsSpan(0, file.Length - SHA256.HashSizeInBytes);
        if (!SHA256.HashData(contents).AsSpan().SequenceEqual(file.AsSpan(contents.Length)))
            return null;

        try
        {
            using var reader = new BinaryReader(new MemoryStream(contents.ToArray()), Encoding.UTF8);
            if (!reader.ReadBytes(Mark.Length).AsSpan().SequenceEqual(Mark) || reader.ReadString() != gameVersion || reader.ReadUInt64() != character)
                return null;
            var count = reader.ReadInt32();
            if (count is < 1 or > GameList.MaxFriends)
                return null;
            var friends = reader.ReadBytes(count * EntrySize);
            return friends.Length == count * EntrySize && reader.PeekChar() == -1 && IsValid(friends) ? friends : null;
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or FormatException)
        {
            return null;
        }
    }

    public static bool IsValid(ReadOnlySpan<byte> friends)
    {
        if (friends.Length == 0 || friends.Length % EntrySize != 0 || friends.Length > GameList.MaxFriends * EntrySize)
            return false;

        var ids = new HashSet<ulong>();
        for (var start = 0; start < friends.Length; start += EntrySize)
        {
            var friend = friends.Slice(start, EntrySize);
            if (Id(friend) == 0 || !ids.Add(Id(friend))
                || friend[Group] > LastGroup
                || !friend.Slice(Name, NameSize).Contains((byte)0)
                || !friend.Slice(Company, CompanySize).Contains((byte)0))
                return false;
        }

        return true;
    }
}
