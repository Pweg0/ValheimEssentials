using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace ValheimEssentials
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.jojo.valheimessentials";
        public const string PluginName = "ValheimEssentials";
        public const string PluginVersion = "1.0.0";

        internal static ManualLogSource Log;
        internal static Plugin Instance;
        private Harmony _harmony;

        // Configs
        public static ConfigEntry<int> RtpMinRange;
        public static ConfigEntry<int> RtpMaxRange;
        public static ConfigEntry<int> RtpCooldownSeconds;
        public static ConfigEntry<int> HomeCooldownSeconds;
        public static ConfigEntry<int> BackCooldownSeconds;
        public static ConfigEntry<int> MaxHomes;
        public static ConfigEntry<string> CommandPrefix;

        private void Awake()
        {
            Instance = this;
            Log = Logger;

            // Configurações
            CommandPrefix = Config.Bind("General", "CommandPrefix", "/",
                "Prefixo dos comandos no chat");

            // NOTA: BepInEx grava os defaults apenas na primeira execução.
            // Jogadores com config existente precisam deletar o arquivo .cfg ou editar ManRange/MaxRange manualmente para 1000/5000.
            RtpMinRange = Config.Bind("RTP", "MinRange", 5000,
                "Distância mínima do teleporte aleatório");
            RtpMaxRange = Config.Bind("RTP", "MaxRange", 15000,
                "Distância máxima do teleporte aleatório");
            RtpCooldownSeconds = Config.Bind("RTP", "CooldownSeconds", 0,
                "Cooldown do /rtp em segundos (0 = desativado)");

            HomeCooldownSeconds = Config.Bind("Home", "CooldownSeconds", 0,
                "Cooldown do /home em segundos (0 = desativado)");
            MaxHomes = Config.Bind("Home", "MaxHomes", 5,
                "Número máximo de homes por jogador");

            BackCooldownSeconds = Config.Bind("Back", "CooldownSeconds", 0,
                "Cooldown do /back em segundos (0 = desativado)");

            _harmony = Harmony.CreateAndPatchAll(Assembly.GetExecutingAssembly(), PluginGuid);

            // Method-existence guard
            if (typeof(Chat).GetMethod("InputText", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) == null)
                Log.LogError("[ValheimEssentials] ERRO CRITICO: Chat.InputText nao encontrado! O mod pode nao funcionar apos uma atualizacao do Valheim.");

            Log.LogInfo($"{PluginName} v{PluginVersion} carregado!");
        }

        private void OnDestroy()
        {
            _harmony?.UnpatchSelf();
        }
    }
}
