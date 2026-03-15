using System;
using HarmonyLib;

namespace ValheimEssentials
{
    /// <summary>
    /// Ponto unico de interceptacao de comandos do chat.
    /// Nenhuma outra classe deve registrar um patch em Chat.InputText.
    /// </summary>
    [HarmonyPatch(typeof(Chat), nameof(Chat.InputText))]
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
            string[] args = parts.Length > 1 ? parts[1..] : Array.Empty<string>();

            Dispatch(cmd, args);
            return false; // suppress — do not send as chat message
        }

        private static void Dispatch(string cmd, string[] args)
        {
            switch (cmd)
            {
                // Phase 2 commands will be added here as cases:
                // case "home": ...
                // case "sethome": ...
                // case "delhome": ...
                // case "homes": ...
                // case "back": ...

                default:
                    FeedbackHelper.Send($"Comando desconhecido: <color=yellow>/{cmd}</color>. Use /ajuda para ver os comandos.");
                    break;
            }
        }
    }

    /// <summary>
    /// Carrega os dados de homes quando o mundo inicia.
    /// </summary>
    [HarmonyPatch(typeof(ZNet), nameof(ZNet.Start))]
    public static class ZNet_Start_Patch
    {
        private static void Postfix()
        {
            HomeManager.Load();
            Plugin.Log.LogInfo("[ValheimEssentials] Dados de homes carregados.");
        }
    }
}
