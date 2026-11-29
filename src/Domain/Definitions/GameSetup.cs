using System;
using System.Collections.Generic;

[Serializable]
public class PlayerConfig
{
    public int Id;
    public string Name;
    public int TeamId;
}

[Serializable]
public class GameSetup
{
    public MapDefinition Map;
    public List<PlayerConfig> Players = new();
}