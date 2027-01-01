using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;

namespace ImprovedFriendList;

public sealed class FriendMemory(string folder, string gameVersion)
{
    private const string Extension = ".friends";
    private const int MaxFileSize = 1024 * 1024;

    private readonly Dictionary<ulong, byte[]> _arrived = [];
    private ulong _character;
    private byte[]? _saved;

    public void Arrived(ulong character, bool first, ReadOnlySpan<byte> friends)
    {
        if (first)
        {
            _arrived.Clear();
            _character = character;
        }

        for (var start = 0; start + SavedFriends.EntrySize <= friends.Length; start += SavedFriends.EntrySize)
        {
            var friend = friends.Slice(start, SavedFriends.EntrySize);
            if (SavedFriends.Id(friend) == 0)
                break;
            _arrived[SavedFriends.Id(friend)] = SavedFriends.Offline(friend);
        }
    }

    public void Save(ulong character, IReadOnlyCollection<ulong> order)
    {
        if (character == 0 || character != _character || order.Count == 0 || order.Count != _arrived.Count)
            return;

        var friends = new List<byte>(order.Count * SavedFriends.EntrySize);
        foreach (var id in order)
        {
            if (!_arrived.TryGetValue(id, out var friend))
                return;
            friends.AddRange(friend);
        }

        var file = SavedFriends.Write(gameVersion, character, [.. friends]);
        if (!SavedFriends.IsValid(friends.ToArray()) || (_saved is not null && file.AsSpan().SequenceEqual(_saved)))
            return;

        Directory.CreateDirectory(folder);
        var path = PathFor(character);
        File.WriteAllBytes(path + ".new", file);
        File.Move(path + ".new", path, true);
        _saved = file;
    }

    public byte[]? Load(ulong character)
    {
        var path = PathFor(character);
        try
        {
            if (character == 0 || !File.Exists(path) || new FileInfo(path).Length > MaxFileSize)
                return null;
            return SavedFriends.Read(File.ReadAllBytes(path), gameVersion, character);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public void Forget()
    {
        _saved = null;
        if (!Directory.Exists(folder))
            return;
        foreach (var file in Directory.GetFiles(folder, "*" + Extension + "*"))
            File.Delete(file);
    }

    private string PathFor(ulong character)
        => Path.Combine(folder, Convert.ToHexString(SHA256.HashData(BitConverter.GetBytes(character)))[..16] + Extension);
}
