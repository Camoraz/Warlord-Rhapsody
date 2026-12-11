using System.Collections.Generic;
using System;

namespace WarlordRhapsody.Gameplay.Domain
{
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
}
