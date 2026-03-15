using System.Collections.Generic;
using UnityEngine;

namespace ValheimEssentials
{
    /// <summary>
    /// Salva a última posição do jogador antes de cada teleporte ou morte
    /// para permitir o comando /back.
    /// </summary>
    public static class BackManager
    {
        public enum PositionType { Teleport, Death }

        private static readonly Dictionary<string, Vector3> LastPositions = new();
        private static readonly Dictionary<string, PositionType> LastTypes = new();

        public static void SavePosition(Player player, PositionType type = PositionType.Teleport)
        {
            string id = player.GetPlayerID().ToString();
            LastPositions[id] = player.transform.position;
            LastTypes[id] = type;
        }

        public static Vector3? GetLastPosition(Player player)
        {
            return GetLastPosition(player, out _);
        }

        public static Vector3? GetLastPosition(Player player, out PositionType type)
        {
            type = PositionType.Teleport;
            string id = player.GetPlayerID().ToString();
            if (LastPositions.TryGetValue(id, out Vector3 pos))
            {
                LastTypes.TryGetValue(id, out type);
                return pos;
            }
            return null;
        }

        public static void Clear()
        {
            LastPositions.Clear();
            LastTypes.Clear();
        }
    }
}
