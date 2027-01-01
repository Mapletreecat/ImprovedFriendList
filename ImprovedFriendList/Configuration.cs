using System;
using Dalamud.Configuration;

namespace ImprovedFriendList;

[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;

    public bool KeepVisible { get; set; } = true;

    public bool Remember { get; set; } = true;

    public bool SearchBar { get; set; } = true;

    public float? SizeOverride { get; set; }
}
