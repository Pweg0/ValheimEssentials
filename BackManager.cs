using System.Collections.Generic;
using UnityEngine;

namespace ValheimEssentials
{
    /// <summary>
    /// Salva a última posição do jogador antes de cada teleporte
    /// para permitir o comando /back.
    /// </summary>
    public static class BackManager
    {
        private static readonly Dictionary<string, Vector3> LastPositions = new();

        public static void SavePosition(Player player)
        {
            string id = player.GetPlayerID().ToString();
            LastPositions[id] = player.transform.position;
        }

        public static Vector3? GetLastPosition(Player player)
        {
            string id = player.GetPlayerID().ToString();
            if (LastPositions.TryGetValue(id, out Vector3 pos))
                return pos;
            return null;
        }

        public static void Clear()
        {
            LastPositions.Clear();
        }
    }
}
