using System.Collections.Generic;
using UnityEngine;
using WarlordRhapsody.Gameplay.Domain;

namespace WarlordRhapsody.Gameplay.Systems
{
    public class NodeData
    {
        public int Cost;
        public int Steps;
        public HexCoord CameFrom;
    }

    public class MovementMap
    {
        public Dictionary<HexCoord, NodeData> Nodes = new();

        public bool Has(HexCoord pos) => Nodes.ContainsKey(pos);

        public NodeData Get(HexCoord pos) => Nodes[pos];
    }
}
