using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace ValheimEssentials
{
    /// <summary>
    /// Ponto unico de interceptacao de comandos do chat.
    /// Nenhuma outra classe deve registrar um patch em Chat.InputText.
    /// </summary>
    [HarmonyPatch(typeof(Chat), "InputText")]
    public static class CommandRouter
    {
        private static bool Prefix(Chat __instance)
        {
            string text = __instance.m_input.text;
            if (string.IsNullOrEmpty(text))
                return true;

            string prefix = Plugin.CommandPrefix.Value;
            if (!text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return true; // not a command — pass through to vanilla chat

            // Strip the prefix and parse command + args
            string stripped = text.Substring(prefix.Length);
            if (string.IsNullOrEmpty(stripped))
                return true; // just the prefix character alone — pass through

            string[] parts = stripped.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string cmd = parts[0].ToLowerInvariant();
            string[] args;
            if (parts.Length > 1)
            {
                args = new string[parts.Length - 1];
                Array.Copy(parts, 1, args, 0, parts.Length - 1);
            }
            else
            {
                args = Array.Empty<string>();
            }

            Dispatch(cmd, args);
            return false; // suppress — do not send as chat message
        }

        private static void Dispatch(string cmd, string[] args)
        {
            switch (cmd)
            {
                case "sethome":
                {
                    Player player = Player.m_localPlayer;
                    if (player == null) return;
                    if (args.Length == 0)
                    {
                        FeedbackHelper.SendError("Você precisa dar um nome! Ex: /sethome base");
                        return;
                    }
                    bool saved = HomeManager.SetHome(player, args[0], player.transform.position);
                    if (saved)
                        FeedbackHelper.Send($"Home '<color=yellow>{args[0]}</color>' salvo!");
                    else
                    {
                        int max = Plugin.MaxHomes.Value;
                        FeedbackHelper.SendError($"Limite de homes atingido! ({max}/{max}). Delete um com /delhome <nome>");
                    }
                    break;
                }

                case "home":
                {
                    Player player = Player.m_localPlayer;
                    if (player == null) return;
                    if (args.Length == 0)
                    {
                        FeedbackHelper.SendError("Você precisa dar um nome! Ex: /home base");
                        return;
                    }
                    Vector3? pos = HomeManager.GetHome(player, args[0]);
                    if (pos == null)
                    {
                        FeedbackHelper.SendError($"Home '<color=yellow>{args[0]}</color>' não encontrado. Use /homes pra ver seus homes.");
                        return;
                    }
                    TeleportHelper.Teleport(player, pos.Value);
                    FeedbackHelper.Send($"Teleportado para '<color=yellow>{args[0]}</color>'!");
                    break;
                }

                case "delhome":
                {
                    Player player = Player.m_localPlayer;
                    if (player == null) return;
                    if (args.Length == 0)
                    {
                        FeedbackHelper.SendError("Você precisa dar um nome! Ex: /delhome base");
                        return;
                    }
                    bool removed = HomeManager.RemoveHome(player, args[0]);
                    if (removed)
                        FeedbackHelper.Send($"Home '<color=yellow>{args[0]}</color>' deletado!");
                    else
                        FeedbackHelper.SendError($"Home '<color=yellow>{args[0]}</color>' não encontrado. Use /homes pra ver seus homes.");
                    break;
                }

                case "homes":
                {
                    Player player = Player.m_localPlayer;
                    if (player == null) return;
                    List<string> names = HomeManager.GetHomeNames(player);
                    int max = Plugin.MaxHomes.Value;
                    if (names.Count == 0)
                    {
                        FeedbackHelper.Send("Você não tem homes salvos. Use /sethome <nome> pra criar um!");
                        return;
                    }
                    names.Sort(StringComparer.OrdinalIgnoreCase);
                    string list = string.Join(", ", names);
                    FeedbackHelper.Send($"Homes ({names.Count}/{max}): {list}");
                    break;
                }

                case "back":
                {
                    Player player = Player.m_localPlayer;
                    if (player == null) return;
                    Vector3? pos = BackManager.GetLastPosition(player, out BackManager.PositionType posType);
                    if (pos == null)
                    {
                        FeedbackHelper.SendError("Nenhuma posição anterior salva. Use um teleporte primeiro!");
                        return;
                    }
                    TeleportHelper.Teleport(player, pos.Value);
                    if (posType == BackManager.PositionType.Death)
                        FeedbackHelper.Send("Teleportado para o local da sua morte!");
                    else
                        FeedbackHelper.Send("Teleportado para a posicao anterior!");
                    break;
                }

                case "tpa":
                {
                    Player player = Player.m_localPlayer;
                    if (player == null) return;
                    if (args.Length == 0)
                    {
                        FeedbackHelper.SendError("Uso: /tpa <jogador>");
                        return;
                    }
                    string targetQuery = string.Join(" ", args);
                    // Client-side self-TPA fast-fail
                    if (targetQuery.Equals(player.GetPlayerName(), StringComparison.OrdinalIgnoreCase))
                    {
                        FeedbackHelper.SendError("Voce nao pode se teleportar para si mesmo!");
                        return;
                    }
                    RpcChannels.SendTpaRequest(player, targetQuery);
                    break;
                }

                case "tpaccept":
                {
                    Player player = Player.m_localPlayer;
                    if (player == null) return;
                    RpcChannels.SendTpaAccept();
                    break;
                }

                case "rtp":
                {
                    Player player = Player.m_localPlayer;
                    if (player == null) return;

                    float minR = Plugin.RtpMinRange.Value;
                    float maxR = Plugin.RtpMaxRange.Value;
                    Vector3? safePos = RtpManager.FindSafePosition(minR, maxR);

                    if (safePos == null)
                    {
                        FeedbackHelper.SendError("Nao foi possivel encontrar uma posicao segura. Tente novamente!");
                        return;
                    }

                    TeleportHelper.Teleport(player, safePos.Value);
                    FeedbackHelper.Send("Teleportado para uma posicao aleatoria!");
                    break;
                }

                default:
                    FeedbackHelper.Send($"Comando desconhecido: <color=yellow>/{cmd}</color>. Use /ajuda para ver os comandos.");
                    break;
            }
        }
    }

    /// <summary>
    /// Carrega os dados de homes quando o mundo inicia.
    /// </summary>
    [HarmonyPatch(typeof(ZNet), "Awake")]
    public static class ZNet_Start_Patch
    {
        private static void Postfix()
        {
            // HomeManager.Load() removido daqui — usa lazy loading (EnsureLoaded)
            // porque o nome do mundo nao esta disponivel no ZNet.Awake
            RpcChannels.Register();
            Plugin.Log.LogInfo("[ValheimEssentials] RPCs registrados. Homes serao carregados no primeiro uso.");
        }
    }

    /// <summary>
    /// Salva a posição de morte do jogador local para permitir /back após a morte.
    /// Só dispara para o jogador local — ignora monstros, NPCs e outros jogadores.
    /// </summary>
    [HarmonyPatch(typeof(Character), "OnDeath")]
    public static class Character_OnDeath_Patch
    {
        private static void Postfix(Character __instance)
        {
            Player player = __instance as Player;
            if (player == null || player != Player.m_localPlayer) return;

            BackManager.SavePosition(player, BackManager.PositionType.Death);
            FeedbackHelper.Send("Posicao de morte salva. Use /back para voltar!");
        }
    }
}
