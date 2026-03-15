using UnityEngine;

namespace ValheimEssentials
{
    /// <summary>
    /// Ponto único de entrada para todos os teleportes do mod.
    /// Nenhuma outra classe deve chamar Player.TeleportTo() diretamente.
    /// Sempre salva a posição anterior para o comando /back antes de teleportar.
    /// </summary>
    public static class TeleportHelper
    {
        public static void Teleport(Player player, Vector3 destination)
        {
            BackManager.SavePosition(player);
            player.TeleportTo(destination, player.transform.rotation, distantTeleport: true);
            Plugin.Log.LogInfo($"[TeleportHelper] {player.GetPlayerName()} teleportado para {destination}");
        }
    }
}
